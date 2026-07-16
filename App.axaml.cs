using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using GenesysLauncher.Avalonia.Services;
using GenesysLauncher.Avalonia.Views;

namespace GenesysLauncher.Avalonia;

public partial class App : Application
{
    private MainWindow? _mainWindow;
    private LauncherService? _service;
    private IClassicDesktopStyleApplicationLifetime? _desktop;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _desktop = desktop;
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            var env = EnvLoader.Load();
            var settings = LauncherSettingsService.Load();
            ApplyEnvOverrides(settings, env);

            _service = new LauncherService(settings);
            _mainWindow = new MainWindow(_service);
            desktop.MainWindow = _mainWindow;

            SetupTrayIcon();
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void SetupTrayIcon()
    {
        var icon = new WindowIcon(new Bitmap("Assets/launcher.ico"));

        var openMenuItem = new NativeMenuItem("Open Launcher");
        openMenuItem.Click += (_, _) => ShowMainWindow();

        var restartMenuItem = new NativeMenuItem("Restart Genesys");
        restartMenuItem.Click += async (_, _) =>
        {
            if (_service != null)
                await _service.RestartAsync();
        };

        var exitMenuItem = new NativeMenuItem("Exit");
        exitMenuItem.Click += (_, _) => ExitApplication();

        var menu = new NativeMenu();
        menu.Add(openMenuItem);
        menu.Add(new NativeMenuItemSeparator());
        menu.Add(restartMenuItem);
        menu.Add(new NativeMenuItemSeparator());
        menu.Add(exitMenuItem);

        var trayIcon = new TrayIcon
        {
            Icon = icon,
            ToolTipText = "Genesys Launcher",
            IsVisible = true,
            Menu = menu
        };

        trayIcon.Clicked += (_, _) => ShowMainWindow();

        var trayIcons = new TrayIcons { trayIcon };
        SetValue(TrayIcon.IconsProperty, trayIcons);
    }

    private void ShowMainWindow()
    {
        if (_mainWindow == null) return;

        _mainWindow.Show();
        _mainWindow.WindowState = WindowState.Normal;
        _mainWindow.Activate();
    }

    private void ExitApplication()
    {
        _service?.Cleanup();
        _desktop?.Shutdown();
    }

    private static void ApplyEnvOverrides(Models.LauncherSettings settings, Dictionary<string, string> env)
    {
        bool hasHost = env.TryGetValue("SERVER_HOST", out string? host);
        bool hasPort = env.TryGetValue("SERVER_PORT", out string? port);

        if (hasHost && hasPort &&
            !string.IsNullOrWhiteSpace(host) &&
            !string.IsNullOrWhiteSpace(port))
        {
            settings.ServerAddress = $"http://{host.Trim()}:{port.Trim()}";
        }
        else if (hasHost && !string.IsNullOrWhiteSpace(host))
        {
            settings.ServerAddress = $"http://{host.Trim()}:8080";
        }

        if (env.TryGetValue("GENESYS_FOLDER", out string? folder) &&
            !string.IsNullOrWhiteSpace(folder))
        {
            string resolved = Path.GetFullPath(
                Path.Combine(AppContext.BaseDirectory, folder.Trim()));
            settings.CustomGenesysFolder = resolved;
        }
    }
}
