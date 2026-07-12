namespace GenesysLauncher;

public sealed class SettingsForm : Form
{
    private readonly TextBox _serverAddressBox = new();
    private readonly TextBox _customFolderBox = new();

    private readonly Color _bgColor = ColorTranslator.FromHtml("#F5F7FB");
    private readonly Color _textColor = ColorTranslator.FromHtml("#172033");
    private readonly Color _secondaryText = ColorTranslator.FromHtml("#667085");

    public LauncherSettings Result { get; private set; }

    public SettingsForm(LauncherSettings current)
    {
        Result = current;
        BuildUI(current);
    }

    private void BuildUI(LauncherSettings current)
    {
        Text = "Настройки";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ClientSize = new Size(480, 240);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = _bgColor;
        Font = new Font("Segoe UI", 9F);
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.Dpi;

        var lblTitle = new Label
        {
            Text = "Настройки",
            Font = new Font("Segoe UI", 13F, FontStyle.Bold),
            ForeColor = _textColor,
            Location = new Point(24, 16),
            AutoSize = true
        };

        var lblServer = new Label
        {
            Text = "Адрес сервера",
            Font = new Font("Segoe UI", 9F),
            ForeColor = _secondaryText,
            Location = new Point(24, 60),
            AutoSize = true
        };

        _serverAddressBox.Text = current.ServerAddress;
        _serverAddressBox.Location = new Point(24, 80);
        _serverAddressBox.Size = new Size(430, 26);
        _serverAddressBox.Font = new Font("Segoe UI", 9.5F);

        var lblFolder = new Label
        {
            Text = "Папка Genesys",
            Font = new Font("Segoe UI", 9F),
            ForeColor = _secondaryText,
            Location = new Point(24, 114),
            AutoSize = true
        };

        _customFolderBox.Text = current.CustomGenesysFolder ?? string.Empty;
        _customFolderBox.Location = new Point(24, 134);
        _customFolderBox.Size = new Size(340, 26);
        _customFolderBox.Font = new Font("Segoe UI", 9.5F);
        _customFolderBox.PlaceholderText = "Оставьте пустым для папки по умолчанию";

        var browseButton = new Button
        {
            Text = "Обзор",
            Location = new Point(370, 133),
            Size = new Size(84, 28),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.White,
            ForeColor = _textColor,
            Font = new Font("Segoe UI", 9F),
            Cursor = Cursors.Hand
        };
        browseButton.FlatAppearance.BorderColor = ColorTranslator.FromHtml("#D0D5DD");
        browseButton.FlatAppearance.BorderSize = 1;
        browseButton.Click += BrowseButton_Click;

        var saveButton = new Button
        {
            Text = "Сохранить",
            Location = new Point(230, 182),
            Size = new Size(110, 36),
            FlatStyle = FlatStyle.Flat,
            BackColor = ColorTranslator.FromHtml("#4F6EF7"),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        saveButton.FlatAppearance.BorderSize = 0;
        saveButton.Click += SaveButton_Click;

        var cancelButton = new Button
        {
            Text = "Отмена",
            Location = new Point(350, 182),
            Size = new Size(110, 36),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.White,
            ForeColor = _textColor,
            Font = new Font("Segoe UI", 9.5F),
            Cursor = Cursors.Hand
        };
        cancelButton.FlatAppearance.BorderColor = ColorTranslator.FromHtml("#D0D5DD");
        cancelButton.FlatAppearance.BorderSize = 1;
        cancelButton.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };

        Controls.AddRange(new Control[]
        {
            lblTitle, lblServer, _serverAddressBox,
            lblFolder, _customFolderBox, browseButton,
            saveButton, cancelButton
        });

        AcceptButton = saveButton;
        CancelButton = cancelButton;
    }

    private void BrowseButton_Click(object? sender, EventArgs e)
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "Выберите папку Genesys SIP Phone",
            ShowNewFolderButton = false
        };

        if (!string.IsNullOrWhiteSpace(_customFolderBox.Text))
            dialog.SelectedPath = _customFolderBox.Text;

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _customFolderBox.Text = dialog.SelectedPath;
        }
    }

    private void SaveButton_Click(object? sender, EventArgs e)
    {
        string server = _serverAddressBox.Text.Trim();
        string folder = _customFolderBox.Text.Trim();

        if (string.IsNullOrWhiteSpace(server))
        {
            MessageBox.Show(this, "Адрес сервера не может быть пустым.", "Ошибка",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        Result = new LauncherSettings
        {
            ServerAddress = server,
            CustomGenesysFolder = string.IsNullOrWhiteSpace(folder) ? null : folder
        };

        LauncherSettingsService.Save(Result);
        DialogResult = DialogResult.OK;
        Close();
    }
}
