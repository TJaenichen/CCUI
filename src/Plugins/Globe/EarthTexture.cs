using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Globe;

/// <summary>
/// The Earth as of now: NASA's Blue Marble on the day side, its city lights (Black Marble) on the night side, blended
/// along the real terminator with a twilight band. <see cref="UpdateAsync"/> recomposes the map off the UI thread;
/// once a minute is plenty.
/// </summary>
internal sealed class EarthTexture
{
    private const int Width = 2048;
    private const int Height = 1024;

    private readonly byte[] _day;
    private readonly byte[] _night;
    private readonly byte[] _pixels = new byte[Width * Height * 4];
    private readonly double[] _cosLongitude = new double[Width];
    private bool _busy;

    public EarthTexture(string dayPath, string nightPath)
    {
        _day = Load(dayPath) ?? Fill(0x12, 0x2E, 0x48);
        _night = Load(nightPath) ?? Fill(0, 0, 0);
    }

    public WriteableBitmap Bitmap { get; } = new(Width, Height, 96, 96, PixelFormats.Bgra32, null);

    /// <summary>Composes the map for this moment on a worker thread and pushes it into the bitmap.</summary>
    public async Task UpdateAsync(DateTimeOffset utc)
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        try
        {
            await Task.Run(() => Compose(utc)).ConfigureAwait(true);
            Bitmap.WritePixels(new Int32Rect(0, 0, Width, Height), _pixels, Width * 4, 0);
        }
        finally
        {
            _busy = false;
        }
    }

    private void Compose(DateTimeOffset utc)
    {
        var (declination, subsolarLongitude) = Sun(utc);
        var sinDeclination = Math.Sin(declination);
        var cosDeclination = Math.Cos(declination);
        for (var x = 0; x < Width; x++)
        {
            var longitude = ((x + 0.5) / Width * 360) - 180;
            _cosLongitude[x] = Math.Cos((longitude - subsolarLongitude) * Math.PI / 180);
        }

        var i = 0;
        for (var y = 0; y < Height; y++)
        {
            var latitude = (90 - ((y + 0.5) / Height * 180)) * Math.PI / 180;
            var a = Math.Sin(latitude) * sinDeclination;
            var b = Math.Cos(latitude) * cosDeclination;
            for (var x = 0; x < Width; x++, i += 4)
            {
                // Cosine of the sun's zenith angle: above 0 it is day. The band around 0 is twilight.
                var cosZenith = a + (b * _cosLongitude[x]);
                var t = Math.Clamp((cosZenith + 0.08) / 0.2, 0, 1);
                t = t * t * (3 - (2 * t));

                // The night side keeps a tenth of the daylight picture so the continents stay readable, plus the lights.
                var dayWeight = 0.1 + (0.9 * t);
                var nightWeight = 1.15 * (1 - t);
                _pixels[i] = Blend(_day[i], _night[i], dayWeight, nightWeight);
                _pixels[i + 1] = Blend(_day[i + 1], _night[i + 1], dayWeight, nightWeight);
                _pixels[i + 2] = Blend(_day[i + 2], _night[i + 2], dayWeight, nightWeight);
                _pixels[i + 3] = 255;
            }
        }
    }

    private static byte Blend(byte day, byte night, double dayWeight, double nightWeight) =>
        (byte)Math.Min(255, (day * dayWeight) + (night * nightWeight));

    /// <summary>The sun's declination (radians) and the longitude it is overhead at (degrees), from NOAA's
    /// approximations; good to a fraction of a degree, which is all a small globe can show.</summary>
    private static (double Declination, double SubsolarLongitude) Sun(DateTimeOffset utc)
    {
        var day = utc.DayOfYear - 1 + (utc.TimeOfDay.TotalHours / 24);
        var g = 2 * Math.PI / 365 * day;
        var declination = 0.006918 - (0.399912 * Math.Cos(g)) + (0.070257 * Math.Sin(g)) - (0.006758 * Math.Cos(2 * g))
            + (0.000907 * Math.Sin(2 * g)) - (0.002697 * Math.Cos(3 * g)) + (0.00148 * Math.Sin(3 * g));
        var equationOfTime = 229.18 * (0.000075 + (0.001868 * Math.Cos(g)) - (0.032077 * Math.Sin(g)) - (0.014615 * Math.Cos(2 * g)) - (0.040849 * Math.Sin(2 * g)));
        var solarMinutes = utc.TimeOfDay.TotalMinutes + equationOfTime;
        var longitude = (720 - solarMinutes) / 4;
        longitude = ((longitude + 540) % 360) - 180;
        return (declination, longitude);
    }

    /// <summary>An equirectangular image as BGRA pixels at the map size, or null without the file.</summary>
    private static byte[]? Load(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        var image = new BitmapImage();
        image.BeginInit();
        image.UriSource = new Uri(path);
        image.DecodePixelWidth = Width;
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.EndInit();
        BitmapSource source = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
        if (source.PixelWidth != Width || source.PixelHeight != Height)
        {
            source = new TransformedBitmap(source, new ScaleTransform((double)Width / source.PixelWidth, (double)Height / source.PixelHeight));
        }

        var data = new byte[Width * Height * 4];
        source.CopyPixels(data, Width * 4, 0);
        return data;
    }

    private static byte[] Fill(byte r, byte g, byte b)
    {
        var data = new byte[Width * Height * 4];
        for (var i = 0; i < data.Length; i += 4)
        {
            data[i] = b;
            data[i + 1] = g;
            data[i + 2] = r;
            data[i + 3] = 255;
        }

        return data;
    }
}
