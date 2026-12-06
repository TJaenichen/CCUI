using System.IO;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using AvalonDock.Controls;
using AvalonDock.Layout;
using AvalonDock.Layout.Serialization;
using CCUI.App.Hosting;
using CCUI.App.Plugins;
using CCUI.App.Services;
using CCUI.Core.Claude;
using CCUI.Core.Settings;
using CCUI.Core.ViewModels;
using CCUI.Core.Workspace;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Win32;

namespace CCUI.App.Views;

/// <summary>
/// The main window. View logic only: backdrop, window placement, and the docking layout (save, restore, tile).
/// </summary>
public partial class MainWindow : Window
{
    private readonly ShellViewModel _shell;
    private readonly IDialogService _dialogs;
    private readonly ILogger<MainWindow> _logger;
    private readonly WorkspaceState? _saved;
    private readonly Func<SettingsWindow> _settingsFactory;
    private SettingsWindow? _settings;
    private AppearanceOptions? _appearance;
    private bool _closeConfirmed;

    public MainWindow(
        ShellViewModel shell,
        IWorkspaceStore store,
        IDialogService dialogs,
        IOptions<WorkspaceOptions> workspace,
        IOptions<AppearanceOptions> appearance,
        Func<SettingsWindow> settingsFactory,
        PluginHub plugins,
        ILogger<MainWindow> logger)
    {
        InitializeComponent();
        _shell = shell;
        _dialogs = dialogs;
        _settingsFactory = settingsFactory;
        _logger = logger;
        DataContext = shell;
        TopPanels.ItemsSource = plugins.TopPanels;
        BottomPanels.ItemsSource = plugins.BottomPanels;
        ApplyAppearance(appearance.Value);
        _saved = workspace.Value.RestoreOnStartup && !shell.IsDemo ? store.Load() : null;
        ApplyPlacement(_saved?.Window);

        shell.LayoutProvider = SaveLayout;
        shell.LayoutRestorer = RestoreLayout;
        shell.WindowProvider = CapturePlacement;

        SourceInitialized += (_, _) =>
        {
            ApplyBackdrop(appearance.Value.Backdrop);
            if (_saved?.Window?.Maximized == true)
            {
                WindowState = WindowState.Maximized;
            }
        };
        Loaded += async (_, _) =>
        {
            await _shell.StartAsync(_saved);
            if (string.IsNullOrEmpty(_saved?.DockLayout))
            {
                Tile();
            }
        };
        Closing += OnClosing;
        shell.RestartRequested += (_, _) =>
        {
            // The user already confirmed; the update applies once the process has exited.
            _closeConfirmed = true;
            Close();
        };
        StateChanged += (_, _) => Root.Margin = WindowState == WindowState.Maximized ? MaximizedInset() : default;

        // The session can move between the console and Remote Desktop while CCUI runs: look again whenever focus
        // comes or goes, and when Windows says so.
        Activated += (_, _) => RefreshAnimations();
        Deactivated += (_, _) => RefreshAnimations();
        SystemEvents.SessionSwitch += OnSessionSwitch;
        Closed += (_, _) => SystemEvents.SessionSwitch -= OnSessionSwitch;
    }

    /// <summary>Arranges all docked sessions in a grid: columns of up to three panes, side by side.</summary>
    public void Tile() => DockLayout.Tile(Dock, maxRowsPerColumn: 3);

    public void FocusSessionList()
    {
        _shell.IsSessionListVisible = true;
        Dispatcher.BeginInvoke(SessionList.FocusList);
    }

    /// <summary>Opens the settings page, or brings the open one to the front.</summary>
    public void ShowSettings()
    {
        if (_settings is { IsLoaded: true })
        {
            _settings.Activate();
            return;
        }

        _settings = _settingsFactory();
        _settings.Owner = this;
        _settings.Closed += (_, _) => _settings = null;
        _settings.Show();
    }

    /// <summary>Applies the window-level appearance settings that do not need the window handle: the animated mesh
    /// and whether anything animates at all. Called at start and again when the settings change.</summary>
    public void ApplyAppearance(AppearanceOptions appearance)
    {
        _appearance = appearance;
        var mesh = appearance.Mesh;
        Mesh.Strength = mesh.Strength;
        Mesh.Speed = mesh.Speed;
        Mesh.Columns = mesh.Columns;
        Mesh.FrameRate = mesh.FrameRate;
        Mesh.PrimaryColor = ThemeResources.ParseColor(mesh.PrimaryColor, Color.FromRgb(0xFF, 0x3B, 0x5C));
        Mesh.SecondaryColor = ThemeResources.ParseColor(mesh.SecondaryColor, Color.FromRgb(0x3B, 0xB3, 0xFF));
        Mesh.Visibility = mesh.Enabled ? Visibility.Visible : Visibility.Collapsed;
        RefreshAnimations();
    }

    /// <summary>Re-evaluates the animation setting against the current session (console or Remote Desktop) and
    /// pushes the answer to the spinners and the mesh.</summary>
    private void RefreshAnimations()
    {
        if (_appearance is null)
        {
            return;
        }

        var enabled = AnimationPolicy.Enabled(_appearance);
        Mesh.IsAnimated = enabled;
        if (Application.Current is { } app && (app.Resources["AnimationsEnabled"] is not bool current || current != enabled))
        {
            app.Resources["AnimationsEnabled"] = enabled;
        }
    }

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e) => Dispatcher.BeginInvoke(RefreshAnimations);

    /// <summary>Applies the configured backdrop; called at start and again when the setting changes.</summary>
    public void ApplyBackdrop(string backdrop)
    {
        if (WindowBackdrop.TryApply(this, backdrop))
        {
            Resources.Remove("WindowTintBrush");
        }
        else
        {
            // No system backdrop (Windows 10, or turned off): make the tint opaque. The window background stays
            // transparent so the caption buttons remain visible.
            Resources["WindowTintBrush"] = new SolidColorBrush(Color.FromRgb(0x16, 0x16, 0x1A));
        }
    }

    private void OnTileClick(object sender, RoutedEventArgs e) => Tile();

    private void OnSettingsClick(object sender, RoutedEventArgs e) => ShowSettings();

    // Clicking a session's tab (even the active one) makes its terminal ready to type in.
    private void OnDockMouseUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        for (var node = e.OriginalSource as DependencyObject; node is not null and not AvalonDock.DockingManager; node = Parent(node))
        {
            if (node is ButtonBase)
            {
                return;
            }

            if (node is LayoutDocumentTabItem { Model.Content: SessionPaneViewModel pane })
            {
                pane.RequestFocus();
                return;
            }
        }

        static DependencyObject? Parent(DependencyObject node) =>
            node is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node);
    }

    private void OnSessionListResize(object sender, DragDeltaEventArgs e) =>
        _shell.SessionListWidth = Math.Clamp(_shell.SessionListWidth + e.HorizontalChange, 180, Math.Max(180, ActualWidth / 2));

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        // Demo sessions are scripted; there is nothing to lose by closing them.
        var working = _shell.IsDemo ? 0 : _shell.Panes.Count(p => p.Activity == SessionActivity.Working && !p.HasExited);
        if (!_closeConfirmed && working > 0
            && !_dialogs.Confirm("Close CCUI", $"{working} session(s) are still working. Close anyway? They will be reopened next time."))
        {
            e.Cancel = true;
            return;
        }

        _closeConfirmed = true;
        _shell.SaveWorkspace();
    }

    private string? SaveLayout()
    {
        try
        {
            using var writer = new StringWriter();
            new XmlLayoutSerializer(Dock).Serialize(writer);
            return writer.ToString();
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException)
        {
            _logger.LogWarning(ex, "Could not save the docking layout");
            return null;
        }
    }

    private void RestoreLayout(string layout)
    {
        try
        {
            var serializer = new XmlLayoutSerializer(Dock);
            serializer.LayoutSerializationCallback += (_, e) =>
            {
                if (e.Model.ContentId is { } id && _shell.Panes.FirstOrDefault(p => p.ContentId == id) is { } pane)
                {
                    e.Content = pane;
                }
                else
                {
                    e.Cancel = true;
                }
            };

            using var reader = new StringReader(layout);
            serializer.Deserialize(reader);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Xml.XmlException or IOException)
        {
            _logger.LogWarning(ex, "Could not restore the docking layout; tiling instead");
        }

        // Every open session must have a place; if the saved layout lost any, rebuild from the sessions and tile.
        var placed = Dock.Layout.Descendents().OfType<LayoutContent>().Select(c => c.Content).ToHashSet();
        if (_shell.Panes.Any(p => !placed.Contains(p)))
        {
            Dock.DocumentsSource = null;
            Dock.DocumentsSource = _shell.Panes;
            Tile();
        }
    }

    private void ApplyPlacement(WindowPlacement? placement)
    {
        var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        if (placement is null || !screen.IntersectsWith(new Rect(placement.Left, placement.Top, placement.Width, placement.Height)))
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            return;
        }

        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = placement.Left;
        Top = placement.Top;
        Width = Math.Max(MinWidth, placement.Width);
        Height = Math.Max(MinHeight, placement.Height);
    }

    /// <summary>
    /// A maximized WindowChrome window extends past the monitor by its resize border plus the padded border;
    /// inset the content by that much so nothing is cut off.
    /// </summary>
    private Thickness MaximizedInset()
    {
        var dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var padded = GetSystemMetrics(SmCxPaddedBorder) / dpi;
        var frame = SystemParameters.WindowResizeBorderThickness;
        return new Thickness(frame.Left + padded, frame.Top + padded, frame.Right + padded, frame.Bottom + padded);
    }

    private const int SmCxPaddedBorder = 92;

    [System.Runtime.InteropServices.LibraryImport("user32.dll")]
    private static partial int GetSystemMetrics(int index);

    private WindowPlacement CapturePlacement()
    {
        var bounds = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
        return new WindowPlacement(bounds.Left, bounds.Top, bounds.Width, bounds.Height, WindowState == WindowState.Maximized);
    }
}
