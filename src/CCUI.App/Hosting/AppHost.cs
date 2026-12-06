using System.IO;
using CCUI.App.Plugins;
using CCUI.App.Services;
using CCUI.App.Views;
using CCUI.Core.Claude;
using CCUI.Core.Demo;
using CCUI.Core.Folders;
using CCUI.Core.Sessions;
using CCUI.Core.Settings;
using CCUI.Core.Threading;
using CCUI.Core.Updates;
using CCUI.Core.ViewModels;
using CCUI.Core.Workspace;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace CCUI.App.Hosting;

/// <summary>The composition root: configuration (appsettings.json, appsettings.{Environment}.json, the user file,
/// environment variables, command line) and every service registration.</summary>
public static class AppHost
{
    public static string DataDirectory { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CCUI");

    /// <summary>Personal overrides, written by the settings page and read after the shipped files.</summary>
    public static string UserSettingsPath { get; } = Path.Combine(DataDirectory, "appsettings.user.json");

    /// <summary>Each subfolder holds one plugin; see docs/plugins.md.</summary>
    public static string PluginsDirectory { get; } = Path.Combine(DataDirectory, "plugins");

    /// <summary>The plugins that ship with the app, next to the exe; a same-named folder in <see cref="PluginsDirectory"/> wins.</summary>
    public static string BundledPluginsDirectory { get; } = Path.Combine(AppContext.BaseDirectory, "plugins");

    public static IHost Build(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            Args = args,
            ContentRootPath = AppContext.BaseDirectory,
        });

        // Reloaded when the file changes, so the settings page (and a hand edit) applies while the app runs.
        Directory.CreateDirectory(DataDirectory);
        builder.Configuration.AddJsonFile(UserSettingsPath, optional: true, reloadOnChange: true);
        builder.Configuration.AddEnvironmentVariables("CCUI_");
        builder.Configuration.AddCommandLine(args);

        var services = builder.Services;
        services.Configure<ClaudeOptions>(builder.Configuration.GetSection(ClaudeOptions.Section));
        services.Configure<SessionListOptions>(builder.Configuration.GetSection(SessionListOptions.Section));
        services.Configure<TerminalOptions>(builder.Configuration.GetSection(TerminalOptions.Section));
        services.Configure<AppearanceOptions>(builder.Configuration.GetSection(AppearanceOptions.Section));
        services.Configure<KeyBindingOptions>(builder.Configuration.GetSection(KeyBindingOptions.Section));
        services.Configure<WorkspaceOptions>(builder.Configuration.GetSection(WorkspaceOptions.Section));
        services.Configure<DemoOptions>(builder.Configuration.GetSection(DemoOptions.Section));
        services.Configure<UpdateOptions>(builder.Configuration.GetSection(UpdateOptions.Section));
        services.Configure<PluginOptions>(builder.Configuration.GetSection(PluginOptions.Section));

        var demo = builder.Configuration.GetValue<bool>($"{DemoOptions.Section}:{nameof(DemoOptions.Enabled)}");

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IUiDispatcher>(new WpfDispatcher(System.Windows.Application.Current.Dispatcher));
        services.AddSingleton(sp => new ClaudePaths(sp.GetRequiredService<IOptions<ClaudeOptions>>().Value.ConfigDirectory));
        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<IClipboardService, ClipboardService>();
        services.AddSingleton<IWorkspaceStore>(sp => new WorkspaceStore(
            sp.GetRequiredService<IOptions<WorkspaceOptions>>().Value.Path is { Length: > 0 } path
                ? Environment.ExpandEnvironmentVariables(path)
                : Path.Combine(DataDirectory, "workspace.json")));

        if (demo)
        {
            services.AddSingleton<IFolderStore>(new MemoryFolderStore { Tree = DemoFolders.Create() });
            services.AddSingleton<ISessionCatalog, DemoSessionCatalog>();
            services.AddSingleton<ISessionLauncher, DemoSessionLauncher>();
            services.AddSingleton<IClaudeProcessProbe, NoClaudeProcesses>();
            services.AddSingleton<IAppUpdater>(new NoAppUpdater(VelopackUpdater.AssemblyVersion));
        }
        else
        {
            services.AddSingleton<IAppUpdater, VelopackUpdater>();
            services.AddSingleton<IFolderStore>(new FolderStore(Path.Combine(DataDirectory, "folders.json")));
            services.AddSingleton(_ => new HookEnvironment(Path.Combine(DataDirectory, "hooks"), Environment.ProcessPath!));
            services.AddSingleton<ISessionCatalog, SessionCatalog>();
            services.AddSingleton<ISessionLauncher, ClaudeSessionLauncher>();
            services.AddSingleton<IClaudeProcessProbe, WmiClaudeProcessProbe>();
        }

        services.AddSingleton<TerminalAppearance>();
        services.AddSingleton<LiveSettings>();
        services.AddSingleton<ISettingsSource, SettingsSource>();
        services.AddTransient<SettingsViewModel>();
        services.AddTransient<SettingsWindow>();
        services.AddSingleton<Func<SettingsWindow>>(sp => sp.GetRequiredService<SettingsWindow>);
        services.AddSingleton<ShellServices>();
        services.AddSingleton<ShellViewModel>();
        services.AddSingleton<PluginHub>();
        services.AddSingleton<PluginLoader>();
        services.AddSingleton<IPluginCatalog>(sp => sp.GetRequiredService<PluginLoader>());
        services.AddSingleton<MainWindow>();
        return builder.Build();
    }
}
