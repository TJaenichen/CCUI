using System.Globalization;
using System.IO;
using System.Windows;
using CCUI.Plugins;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Globe;

/// <summary>A spinning globe with the local time of a few places, below the session list.</summary>
public sealed class GlobePlugin : ICcuiPlugin
{
    private static readonly Location[] Defaults =
    [
        new("Montreal", "America/Toronto", 45.50, -73.57),
        new("Oberbettingen", "Europe/Berlin", 50.29, 6.63),
        new("Dubai", "Asia/Dubai", 25.20, 55.27),
        new("Johannesburg", "Africa/Johannesburg", -26.20, 28.04),
        new("Sydney", "Australia/Sydney", -33.87, 151.21),
    ];

    public string Name => "Globe";

    public void Initialize(IPluginHost host)
    {
        var configured = ReadLocations(host.Settings.GetSection("Locations"));
        IReadOnlyList<Location> locations = configured.Count > 0 ? configured : Defaults;
        var spin = !bool.TryParse(host.Settings["Spin"], out var wanted) || wanted;
        var animations = Application.Current?.TryFindResource("AnimationsEnabled") is not false;
        var assets = Path.Combine(Path.GetDirectoryName(typeof(GlobePlugin).Assembly.Location) ?? string.Empty, "Assets");

        host.AddSidebarPanel(new SidebarPanel
        {
            Content = new GlobeView(locations, host.Time, spin && animations, Path.Combine(assets, "earth.jpg"), Path.Combine(assets, "night.jpg")),
            Slot = SidebarSlot.Top,
        });
        host.Logger.LogInformation("Globe shows {Count} locations", locations.Count);
    }

    private static List<Location> ReadLocations(IConfigurationSection section) =>
    [
        .. section.GetChildren()
            .Select(c => new Location(c["Name"] ?? string.Empty, c["TimeZone"] ?? "UTC", Number(c["Latitude"]), Number(c["Longitude"])))
            .Where(l => l.Name.Length > 0),
    ];

    private static double Number(string? text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0;
}

public sealed record Location(string Name, string TimeZone, double Latitude, double Longitude);
