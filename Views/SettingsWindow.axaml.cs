using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using GenesysLauncher.Avalonia.Models;
using GenesysLauncher.Avalonia.Services;

namespace GenesysLauncher.Avalonia.Views;

public partial class SettingsWindow : Window
{
    public LauncherSettings Result { get; private set; }

    public SettingsWindow()
    {
        InitializeComponent();
        Result = null!;
    }

    public SettingsWindow(LauncherSettings current) : this()
    {

        Result = current;

        ServerAddressBox.Text = current.ServerAddress;
        CustomFolderBox.Text = current.CustomGenesysFolder ?? string.Empty;

        SaveButton.Click += OnSaveClick;
        CancelButton.Click += OnCancelClick;
        BrowseButton.Click += OnBrowseClick;
    }

    private async void OnBrowseClick(object? sender, RoutedEventArgs e)
    {
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel == null) return;

        var folders = await topLevel.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Выберите папку Genesys SIP Phone",
            AllowMultiple = false
        });

        if (folders.Count > 0)
        {
            var path = folders[0].TryGetLocalPath();
            if (path != null)
            {
                CustomFolderBox.Text = path;
            }
        }
    }

    private void OnSaveClick(object? sender, RoutedEventArgs e)
    {
        string server = ServerAddressBox.Text?.Trim() ?? "";
        string folder = CustomFolderBox.Text?.Trim() ?? "";

        if (string.IsNullOrWhiteSpace(server))
        {
            var dialog = new Window
            {
                Title = "Ошибка",
                Width = 360,
                Height = 160,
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
                            Text = "Адрес сервера не может быть пустым.",
                            Foreground = new SolidColorBrush(Color.Parse("#1A1D23")),
                            FontSize = 13
                        },
                        new Button
                        {
                            Content = "OK",
                            Classes = { "accent" },
                            HorizontalAlignment = HorizontalAlignment.Right,
                            Width = 80,
                            Height = 32
                        }
                    }
                }
            };

            var okButton = (Button)((StackPanel)dialog.Content!).Children[1];
            okButton.Click += (_, _) => dialog.Close();
            _ = dialog.ShowDialog(this);
            return;
        }

        Result.ServerAddress = server;
        Result.CustomGenesysFolder = string.IsNullOrWhiteSpace(folder) ? null : folder;

        LauncherSettingsService.Save(Result);
        Close(true);
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e)
    {
        Close(false);
    }
}
