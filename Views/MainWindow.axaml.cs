using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using GenesysLauncher.Avalonia.Services;

namespace GenesysLauncher.Avalonia.Views;

public partial class MainWindow : Window
{
    private readonly LauncherService _service;

    public MainWindow()
    {
        InitializeComponent();
        _service = null!;
    }

    public MainWindow(LauncherService service) : this()
    {

        _service = service;

        _service.LogMessage += OnLogMessage;
        _service.StatusChanged += OnStatusChanged;
        _service.ShowError += OnShowError;
        _service.ShowWarning += OnShowWarning;

        LaunchButton.Click += OnLaunchClick;
        StopButton.Click += OnStopClick;
        RestartButton.Click += OnRestartClick;
        SettingsButton.Click += OnSettingsClick;
        OperatorNameBox.LostFocus += OnOperatorNameLostFocus;

        ComputerNameValue.Text = $"Computer: {_service.Session.ComputerName}";

        UpdateUI();
        _service.Initialize();
    }

    private void OnLogMessage(string message)
    {
        Dispatcher.UIThread.Post(() =>
        {
            LogBox.Items.Add(message);
            if (LogBox.Items.Count > 500)
                LogBox.Items.RemoveAt(0);
            LogBox.ScrollIntoView(LogBox.Items.Count - 1);
        });
    }

    private void OnStatusChanged()
    {
        Dispatcher.UIThread.Post(UpdateUI);
    }

    private void OnShowError(string title, string message)
    {
        Dispatcher.UIThread.Post(async () =>
        {
            var dialog = new Window
            {
                Title = title,
                Width = 400,
                Height = 200,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Background = new SolidColorBrush(Color.Parse("#1E1E2E")),
                Content = new StackPanel
                {
                    Margin = new Thickness(20),
                    Spacing = 16,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = message,
                            TextWrapping = TextWrapping.Wrap,
                            Foreground = new SolidColorBrush(Color.Parse("#CDD6F4")),
                            FontSize = 13
                        },
                        new Button
                        {
                            Content = "OK",
                            HorizontalAlignment = HorizontalAlignment.Right,
                            Classes = { "accent" },
                            Width = 80,
                            Height = 32
                        }
                    }
                }
            };

            var okButton = (Button)((StackPanel)dialog.Content!).Children[1];
            okButton.Click += (_, _) => dialog.Close();

            await dialog.ShowDialog(this);
        });
    }

    private void OnShowWarning(string title, string message)
    {
        Dispatcher.UIThread.Post(async () =>
        {
            var dialog = new Window
            {
                Title = title,
                Width = 400,
                Height = 200,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Background = new SolidColorBrush(Color.Parse("#1E1E2E")),
                Content = new StackPanel
                {
                    Margin = new Thickness(20),
                    Spacing = 16,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = message,
                            TextWrapping = TextWrapping.Wrap,
                            Foreground = new SolidColorBrush(Color.Parse("#CDD6F4")),
                            FontSize = 13
                        },
                        new Button
                        {
                            Content = "OK",
                            HorizontalAlignment = HorizontalAlignment.Right,
                            Classes = { "secondary" },
                            Width = 80,
                            Height = 32
                        }
                    }
                }
            };

            var okButton = (Button)((StackPanel)dialog.Content!).Children[1];
            okButton.Click += (_, _) => dialog.Close();

            await dialog.ShowDialog(this);
        });
    }

    private void UpdateUI()
    {
        var session = _service.Session;
        var paths = _service.Paths;

        ServerValue.Text = session.ServerStatusText;
        switch (session.ServerStatusText)
        {
            case "ONLINE":
                ServerValue.Foreground = new SolidColorBrush(Color.Parse("#A6E3A1"));
                ServerDot.Background = new SolidColorBrush(Color.Parse("#A6E3A1"));
                break;
            case "OFFLINE":
                ServerValue.Foreground = new SolidColorBrush(Color.Parse("#F9E2AF"));
                ServerDot.Background = new SolidColorBrush(Color.Parse("#F9E2AF"));
                break;
            default:
                ServerValue.Foreground = new SolidColorBrush(Color.Parse("#F9E2AF"));
                ServerDot.Background = new SolidColorBrush(Color.Parse("#F9E2AF"));
                break;
        }

        AssignedRmValue.Text = session.AssignedRm ?? "--";
        AssignedRmValue.Foreground = session.AssignedRm != null
            ? new SolidColorBrush(Color.Parse("#89B4FA"))
            : new SolidColorBrush(Color.Parse("#6C7086"));

        CurrentRmValue.Text = session.CurrentRm ?? "--";
        CurrentRmValue.Foreground = session.CurrentRm != null
            ? new SolidColorBrush(Color.Parse("#CDD6F4"))
            : new SolidColorBrush(Color.Parse("#6C7086"));

        if (session.GenesysIsRunning)
        {
            GenesysValue.Text = "RUNNING";
            GenesysValue.Foreground = new SolidColorBrush(Color.Parse("#89B4FA"));
            GenesysDot.Background = new SolidColorBrush(Color.Parse("#89B4FA"));
            LaunchButton.IsEnabled = false;
            LaunchButton.Content = "Genesys is running";
            StopButton.IsEnabled = true;
            RestartButton.IsEnabled = !_service.IsOperating;
        }
        else
        {
            bool canLaunch = paths.IsValid;
            GenesysValue.Text = "NOT RUNNING";
            GenesysValue.Foreground = paths.IsValid
                ? new SolidColorBrush(Color.Parse("#A6E3A1"))
                : new SolidColorBrush(Color.Parse("#F38BA8"));
            GenesysDot.Background = paths.IsValid
                ? new SolidColorBrush(Color.Parse("#A6E3A1"))
                : new SolidColorBrush(Color.Parse("#F38BA8"));
            LaunchButton.IsEnabled = canLaunch && !_service.IsOperating;
            LaunchButton.Content = _service.IsOperating ? "Preparing..." : "Launch Genesys";
            StopButton.IsEnabled = false;
            RestartButton.IsEnabled = false;
        }

        if (paths.IsValid)
        {
            PathValue.Text = paths.ExecutablePath;
            PathValue.Foreground = new SolidColorBrush(Color.Parse("#CDD6F4"));
        }
        else
        {
            PathValue.Text = "Not found";
            PathValue.Foreground = new SolidColorBrush(Color.Parse("#F38BA8"));
        }

        OperatorNameBox.Text = _service.GetUserFullName();
        OperatorInfoValue.Text = string.IsNullOrEmpty(_service.GetUserFullName())
            ? ""
            : $"Operator: {_service.GetUserFullName()}";
    }

    private async void OnLaunchClick(object? sender, RoutedEventArgs e)
    {
        await _service.LaunchAsync();
    }

    private void OnStopClick(object? sender, RoutedEventArgs e)
    {
        _service.Stop();
    }

    private async void OnRestartClick(object? sender, RoutedEventArgs e)
    {
        await _service.RestartAsync();
    }

    private async void OnSettingsClick(object? sender, RoutedEventArgs e)
    {
        var settingsWindow = new SettingsWindow(_service.Settings);
        var result = await settingsWindow.ShowDialog<bool?>(this);

        if (result == true)
        {
            _service.SaveSettings(settingsWindow.Result);
            _ = _service.RefreshServerStatusAsync();
        }
    }

    private void OnOperatorNameLostFocus(object? sender, RoutedEventArgs e)
    {
        _service.SetUserFullName(OperatorNameBox.Text?.Trim() ?? "");
        OperatorInfoValue.Text = string.IsNullOrEmpty(OperatorNameBox.Text?.Trim())
            ? ""
            : $"Operator: {OperatorNameBox.Text?.Trim()}";
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (_service.Session.GenesysIsRunning)
        {
            e.Cancel = true;
            _ = ShowCloseConfirmation();
            return;
        }

        _service.Cleanup();
        base.OnClosing(e);
    }

    private async System.Threading.Tasks.Task ShowCloseConfirmation()
    {
        bool confirmed = false;

        var dialog = new Window
        {
            Title = "Confirm",
            Width = 420,
            Height = 200,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = new SolidColorBrush(Color.Parse("#1E1E2E")),
            Content = new StackPanel
            {
                Margin = new Thickness(20),
                Spacing = 16,
                Children =
                {
                    new TextBlock
                    {
                        Text = "Genesys is still running.\n\nIf you close the Launcher, RM tracking and heartbeat will stop.\n\nClose Launcher?",
                        TextWrapping = TextWrapping.Wrap,
                        Foreground = new SolidColorBrush(Color.Parse("#CDD6F4")),
                        FontSize = 13
                    },
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        HorizontalAlignment = HorizontalAlignment.Right,
                        Spacing = 8,
                        Children =
                        {
                            new Button
                            {
                                Content = "Yes",
                                Classes = { "danger" },
                                Width = 80,
                                Height = 32
                            },
                            new Button
                            {
                                Content = "No",
                                Classes = { "accent" },
                                Width = 80,
                                Height = 32
                            }
                        }
                    }
                }
            }
        };

        var buttons = (StackPanel)((StackPanel)dialog.Content!).Children[1];
        var yesButton = (Button)buttons.Children[0];
        var noButton = (Button)buttons.Children[1];

        yesButton.Click += (_, _) => { confirmed = true; dialog.Close(); };
        noButton.Click += (_, _) => { confirmed = false; dialog.Close(); };

        await dialog.ShowDialog(this);

        if (confirmed)
        {
            _service.Cleanup();
            Close();
        }
    }
}
