using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Globe;

/// <summary>
/// A globe (WPF 3D) lit for day and night as of now, with a marker per location and the local time of each location
/// in a list below. It turns slowly on its own; a click stops or starts that, a drag spins it, a flick makes it
/// coast, and the slow turn picks up again afterwards. Built in code rather than XAML: XAML in a plugin assembly
/// cannot be loaded through a pack URI from CCUI's plugin load context.
/// </summary>
public sealed class GlobeView : StackPanel
{
    private const double SpinSeconds = 80;

    private readonly IReadOnlyList<Location> _locations;
    private readonly TimeProvider _time;
    private bool _autoSpin;
    private Point _pressed;
    private readonly List<(Location Location, TimeZoneInfo? Zone, TextBlock Time, TextBlock Day)> _clocks = [];
    private readonly DispatcherTimer _timer;
    private readonly EarthTexture _earth;
    private readonly AxisAngleRotation3D _spin = new(new Vector3D(0, 1, 0), 0);
    private long _paintedMinute = -1;
    private bool _dragging;
    private Point _last;
    private DateTime _lastMoveAt;
    private double _velocity;

    public GlobeView(IReadOnlyList<Location> locations, TimeProvider time, bool spin, string dayTexture, string nightTexture)
    {
        _locations = locations;
        _time = time;
        _autoSpin = spin;
        _earth = new EarthTexture(dayTexture, nightTexture);
        Children.Add(BuildGlobe());
        Children.Add(BuildClocks());

        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Tick();
        Loaded += (_, _) =>
        {
            Tick();
            _timer.Start();
            ResumeSpin();
        };
        Unloaded += (_, _) => _timer.Stop();
    }

    private void Tick()
    {
        UpdateClocks();
        var now = _time.GetUtcNow();
        var minute = now.ToUnixTimeSeconds() / 60;
        if (minute != _paintedMinute)
        {
            _paintedMinute = minute;
            _ = _earth.UpdateAsync(now);
        }
    }

    private FrameworkElement BuildGlobe()
    {
        // A square: as wide as the session list, and as high as it is wide. Transparent so it gets the mouse.
        var square = new Grid { Margin = new Thickness(0, 0, 0, 10), Background = Brushes.Transparent, Cursor = Cursors.Hand };
        square.SetBinding(HeightProperty, new Binding(nameof(ActualWidth)) { Source = square });

        var accent = Application.Current?.TryFindResource("AccentColor") is Color colour ? colour : Color.FromRgb(0xD9, 0x77, 0x57);

        // A soft halo just outside the sphere's edge.
        var glow = new Ellipse
        {
            IsHitTestVisible = false,
            Fill = new RadialGradientBrush
            {
                GradientStops =
                {
                    new GradientStop(Color.FromArgb(0x00, accent.R, accent.G, accent.B), 0.88),
                    new GradientStop(Color.FromArgb(0x60, accent.R, accent.G, accent.B), 0.93),
                    new GradientStop(Color.FromArgb(0x00, accent.R, accent.G, accent.B), 1.0),
                },
            },
        };

        var viewport = new Viewport3D
        {
            IsHitTestVisible = false,
            Camera = new PerspectiveCamera(new Point3D(0, 0, 3.4), new Vector3D(0, 0, -1), new Vector3D(0, 1, 0), 36),
        };
        viewport.Children.Add(new ModelVisual3D
        {
            Content = new Model3DGroup
            {
                // Day and night are in the map itself; the light from the camera only rounds the limb off.
                Children =
                {
                    new AmbientLight(Color.FromRgb(0xB4, 0xB4, 0xB8)),
                    new DirectionalLight(Color.FromRgb(0x50, 0x50, 0x50), new Vector3D(0, 0, -1)),
                },
            },
        });

        var world = new Model3DGroup();
        world.Children.Add(new GeometryModel3D(Sphere(1, 64, 32), new DiffuseMaterial(new ImageBrush(_earth.Bitmap))));

        var markerBrush = new SolidColorBrush(accent);
        markerBrush.Freeze();
        var marker = new MaterialGroup { Children = { new DiffuseMaterial(markerBrush), new EmissiveMaterial(markerBrush) } };
        foreach (var location in _locations)
        {
            world.Children.Add(new GeometryModel3D(Sphere(0.025, 12, 6), marker)
            {
                Transform = new TranslateTransform3D((Vector3D)Position(location.Latitude, location.Longitude, 1.01)),
            });
        }

        // Turn about the planet's axis only, with that axis tilted like a desk globe's.
        world.Transform = new Transform3DGroup
        {
            Children =
            {
                new RotateTransform3D(_spin),
                new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 0, 1), -23.4)),
            },
        };
        viewport.Children.Add(new ModelVisual3D { Content = world });

        square.Children.Add(glow);
        square.Children.Add(viewport);
        square.MouseLeftButtonDown += OnDragStart;
        square.MouseMove += OnDrag;
        square.MouseLeftButtonUp += (_, _) => OnDragEnd();
        square.LostMouseCapture += (_, _) => OnDragEnd();
        return square;
    }

    private void OnDragStart(object sender, MouseButtonEventArgs e)
    {
        var square = (Grid)sender;
        _dragging = true;
        _last = e.GetPosition(square);
        _pressed = _last;
        _lastMoveAt = DateTime.UtcNow;
        _velocity = 0;
        HoldSpin();
        square.Cursor = Cursors.SizeWE;
        square.CaptureMouse();
    }

    private void OnDrag(object sender, MouseEventArgs e)
    {
        if (!_dragging)
        {
            return;
        }

        var square = (Grid)sender;
        var point = e.GetPosition(square);
        var degreesPerPixel = 180.0 / Math.Max(1, square.ActualWidth);
        var dx = (point.X - _last.X) * degreesPerPixel;
        _spin.Angle += dx;

        var now = DateTime.UtcNow;
        var seconds = (now - _lastMoveAt).TotalSeconds;
        if (seconds > 0.001)
        {
            _velocity = dx / seconds;
        }

        _lastMoveAt = now;
        _last = point;
    }

    private void OnDragEnd()
    {
        if (!_dragging)
        {
            return;
        }

        _dragging = false;
        if (Children[0] is Grid square)
        {
            square.ReleaseMouseCapture();
            square.Cursor = Cursors.Hand;
        }

        // A click without a drag starts or stops the slow turn.
        if (Math.Abs(_last.X - _pressed.X) < 4 && Math.Abs(_last.Y - _pressed.Y) < 4)
        {
            _autoSpin = !_autoSpin;
            if (_autoSpin)
            {
                ResumeSpin();
            }

            return;
        }

        // A flick keeps the globe turning for a moment, then the slow turn takes over again.
        if ((DateTime.UtcNow - _lastMoveAt).TotalSeconds > 0.15 || Math.Abs(_velocity) < 30)
        {
            ResumeSpin();
            return;
        }

        var coast = new DoubleAnimation(_spin.Angle + (_velocity * 0.5), TimeSpan.FromMilliseconds(900))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };
        coast.Completed += (_, _) =>
        {
            HoldSpin();
            ResumeSpin();
        };
        _spin.BeginAnimation(AxisAngleRotation3D.AngleProperty, coast);
    }

    /// <summary>Stops any animation but keeps the angle it reached.</summary>
    private void HoldSpin()
    {
        var angle = _spin.Angle;
        _spin.BeginAnimation(AxisAngleRotation3D.AngleProperty, null);
        _spin.Angle = angle;
    }

    private void ResumeSpin()
    {
        if (!_autoSpin || _dragging)
        {
            return;
        }

        var from = _spin.Angle % 360;
        _spin.Angle = from;
        _spin.BeginAnimation(AxisAngleRotation3D.AngleProperty, new DoubleAnimation(from, from + 360, TimeSpan.FromSeconds(SpinSeconds)) { RepeatBehavior = RepeatBehavior.Forever });
    }

    private FrameworkElement BuildClocks()
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var row = 0;
        foreach (var location in _locations)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var name = new TextBlock { Text = location.Name, Margin = new Thickness(0, 2, 8, 2), TextTrimming = TextTrimming.CharacterEllipsis };
            name.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");
            var day = new TextBlock { FontSize = 10.5, Margin = new Thickness(0, 2, 7, 2), VerticalAlignment = VerticalAlignment.Center };
            day.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
            var clock = new TextBlock { Margin = new Thickness(0, 2, 0, 2) };
            clock.SetResourceReference(TextBlock.FontFamilyProperty, "MonoFont");
            clock.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush");

            Grid.SetRow(name, row);
            Grid.SetRow(day, row);
            Grid.SetRow(clock, row);
            Grid.SetColumn(day, 1);
            Grid.SetColumn(clock, 2);
            grid.Children.Add(name);
            grid.Children.Add(day);
            grid.Children.Add(clock);

            TimeZoneInfo.TryFindSystemTimeZoneById(location.TimeZone, out var zone);
            _clocks.Add((location, zone, clock, day));
            row++;
        }

        return grid;
    }

    private void UpdateClocks()
    {
        var now = _time.GetUtcNow();
        var here = _time.GetLocalNow().Date;
        foreach (var (location, zone, clock, day) in _clocks)
        {
            if (zone is null)
            {
                clock.Text = "--:--";
                day.Text = location.TimeZone + "?";
                continue;
            }

            var there = TimeZoneInfo.ConvertTime(now, zone);
            clock.Text = there.ToString("HH:mm");
            var offset = (there.Date - here).Days;
            day.Text = offset == 0 ? there.ToString("ddd") : there.ToString("ddd") + (offset > 0 ? " +1" : " -1");
        }
    }

    /// <summary>A point on the globe; longitude 0 faces the camera before the globe turns.</summary>
    private static Point3D Position(double latitude, double longitude, double radius)
    {
        var lat = latitude * Math.PI / 180;
        var lon = longitude * Math.PI / 180;
        return new Point3D(radius * Math.Cos(lat) * Math.Sin(lon), radius * Math.Sin(lat), radius * Math.Cos(lat) * Math.Cos(lon));
    }

    /// <summary>A UV sphere whose texture coordinates fit an equirectangular map.</summary>
    private static MeshGeometry3D Sphere(double radius, int slices, int stacks)
    {
        var mesh = new MeshGeometry3D();
        for (var stack = 0; stack <= stacks; stack++)
        {
            var latitude = 90 - (180.0 * stack / stacks);
            for (var slice = 0; slice <= slices; slice++)
            {
                var longitude = (360.0 * slice / slices) - 180;
                mesh.Positions.Add(Position(latitude, longitude, radius));
                mesh.Normals.Add((Vector3D)Position(latitude, longitude, 1));
                mesh.TextureCoordinates.Add(new Point((double)slice / slices, (double)stack / stacks));
            }
        }

        for (var stack = 0; stack < stacks; stack++)
        {
            for (var slice = 0; slice < slices; slice++)
            {
                var a = (stack * (slices + 1)) + slice;
                var b = a + slices + 1;
                mesh.TriangleIndices.Add(a);
                mesh.TriangleIndices.Add(b);
                mesh.TriangleIndices.Add(a + 1);
                mesh.TriangleIndices.Add(a + 1);
                mesh.TriangleIndices.Add(b);
                mesh.TriangleIndices.Add(b + 1);
            }
        }

        mesh.Freeze();
        return mesh;
    }
}
