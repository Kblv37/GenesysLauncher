using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using GenesysLauncher.Avalonia.Models;
using GenesysLauncher.Avalonia.Services;

namespace GenesysLauncher.Avalonia.Views;

public partial class MainWindow : Window
{
    private readonly LauncherService _service;
    private ScrollViewer? _logScrollViewer;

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

        ComputerNameValue.Text = $"Компьютер: {_service.Session.ComputerName}";

        UpdateUI();
        _service.Initialize();
    }

    private void OnLogMessage(string message)
    {
        Dispatcher.UIThread.Post(() =>
        {
            var entry = LogEntry.Parse(message);
            bool shouldScroll = IsScrolledToBottom();

            LogBox.Items.Add(entry);
            if (LogBox.Items.Count > 500)
                LogBox.Items.RemoveAt(0);

            if (shouldScroll)
                LogBox.ScrollIntoView(LogBox.Items.Count - 1);
        });
    }

    private bool IsScrolledToBottom()
    {
        if (_logScrollViewer == null)
            _logScrollViewer = LogBox.FindDescendantOfType<ScrollViewer>();

        if (_logScrollViewer == null) return true;

        const double tolerance = 20;
        return _logScrollViewer.Offset.Y + _logScrollViewer.Viewport.Height >=
               _logScrollViewer.Extent.Height - tolerance;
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
                Background = new SolidColorBrush(Color.Parse("#F8F9FA")),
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
                            Foreground = new SolidColorBrush(Color.Parse("#1A1D23")),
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
                Background = new SolidColorBrush(Color.Parse("#F8F9FA")),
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
                            Foreground = new SolidColorBrush(Color.Parse("#1A1D23")),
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
                ServerValue.Foreground = new SolidColorBrush(Color.Parse("#16A34A"));
                ServerDot.Background = new SolidColorBrush(Color.Parse("#16A34A"));
                break;
            case "OFFLINE":
                ServerValue.Foreground = new SolidColorBrush(Color.Parse("#D97706"));
                ServerDot.Background = new SolidColorBrush(Color.Parse("#D97706"));
                break;
            default:
                ServerValue.Foreground = new SolidColorBrush(Color.Parse("#D97706"));
                ServerDot.Background = new SolidColorBrush(Color.Parse("#D97706"));
                break;
        }

        AssignedRmValue.Text = session.AssignedRm ?? "--";
        AssignedRmValue.Foreground = session.AssignedRm != null
            ? new SolidColorBrush(Color.Parse("#2563EB"))
            : new SolidColorBrush(Color.Parse("#6B7280"));

        CurrentRmValue.Text = session.CurrentRm ?? "--";
        CurrentRmValue.Foreground = session.CurrentRm != null
            ? new SolidColorBrush(Color.Parse("#1A1D23"))
            : new SolidColorBrush(Color.Parse("#6B7280"));

        if (session.GenesysIsRunning)
        {
            GenesysValue.Text = "РАБОТАЕТ";
            GenesysValue.Foreground = new SolidColorBrush(Color.Parse("#2563EB"));
            GenesysDot.Background = new SolidColorBrush(Color.Parse("#2563EB"));
            LaunchButton.IsEnabled = false;
            LaunchButton.Content = "Genesys запущен";
            StopButton.IsEnabled = true;
            RestartButton.IsEnabled = !_service.IsOperating;
        }
        else
        {
            bool canLaunch = paths.IsValid;
            GenesysValue.Text = "НЕ ЗАПУЩЕН";
            GenesysValue.Foreground = paths.IsValid
                ? new SolidColorBrush(Color.Parse("#16A34A"))
                : new SolidColorBrush(Color.Parse("#DC2626"));
            GenesysDot.Background = paths.IsValid
                ? new SolidColorBrush(Color.Parse("#16A34A"))
                : new SolidColorBrush(Color.Parse("#DC2626"));
            LaunchButton.IsEnabled = canLaunch && !_service.IsOperating;
            LaunchButton.Content = _service.IsOperating ? "Подготовка..." : "Запустить Genesys";
            StopButton.IsEnabled = false;
            RestartButton.IsEnabled = false;
        }

        if (paths.IsValid)
        {
            PathValue.Text = paths.ExecutablePath;
            PathValue.Foreground = new SolidColorBrush(Color.Parse("#1A1D23"));
        }
        else
        {
            PathValue.Text = "Не найден";
            PathValue.Foreground = new SolidColorBrush(Color.Parse("#DC2626"));
        }

        OperatorNameBox.Text = _service.GetUserFullName();
        OperatorInfoValue.Text = string.IsNullOrEmpty(_service.GetUserFullName())
            ? ""
            : $"Оператор: {_service.GetUserFullName()}";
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
            : $"Оператор: {OperatorNameBox.Text?.Trim()}";
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        e.Cancel = true;
        Hide();
    }
}
