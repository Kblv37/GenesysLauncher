using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using GenesysLauncher.Avalonia.Services;
using GenesysLauncher.Avalonia.Views;

namespace GenesysLauncher.Avalonia;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var env = EnvLoader.Load();
            var settings = LauncherSettingsService.Load();
            ApplyEnvOverrides(settings, env);

            var service = new LauncherService(settings);
            var mainWindow = new MainWindow(service);
            desktop.MainWindow = mainWindow;
            desktop.ShutdownRequested += (_, _) => service.Cleanup();
        }

        base.OnFrameworkInitializationCompleted();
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
