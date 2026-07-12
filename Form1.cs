namespace GenesysLauncher;

public partial class Form1 : Form
{
    private readonly Color _bgColor = ColorTranslator.FromHtml("#F5F7FB");
    private readonly Color _textColor = ColorTranslator.FromHtml("#172033");
    private readonly Color _secondaryText = ColorTranslator.FromHtml("#667085");
    private readonly Color _accent = ColorTranslator.FromHtml("#4F6EF7");
    private readonly Color _success = ColorTranslator.FromHtml("#16A34A");
    private readonly Color _error = ColorTranslator.FromHtml("#DC2626");

    private CardPanel _statusCard = null!;
    private Label _lblStatusValue = null!;
    private Label _lblGenesysValue = null!;
    private Label _lblRmValue = null!;
    private Label _lblPathValue = null!;
    private Button _launchButton = null!;
    private Button _stopButton = null!;
    private Button _restartButton = null!;
    private Button _settingsButton = null!;
    private ListBox _logBox = null!;
    private CardPanel _logCard = null!;

    private LauncherSettings _settings = new();
    private GenesysPaths _paths = null!;
    private System.Windows.Forms.Timer _refreshTimer = null!;
    private string? _pendingRm;

    public Form1()
    {
        InitializeComponent();
        BuildUI();

        _settings = LauncherSettingsService.Load();
        _paths = GenesysPathResolver.Resolve(_settings.CustomGenesysFolder);

        _refreshTimer = new System.Windows.Forms.Timer { Interval = 1500 };
        _refreshTimer.Tick += RefreshTimer_Tick;
        _refreshTimer.Start();

        Log("Genesys Launcher запущен.");

        _ = StartupAsync();
    }

    private async Task StartupAsync()
    {
        if (_paths.ConfigExists)
        {
            string? clearError;
            bool cleared = GenesysConfigService.ClearRm(_paths.ConfigPath, out clearError);
            if (cleared)
                Log("RM очищен в конфигурации.");
            else
                Log($"Не удалось очистить RM: {clearError}");
        }

        Log("Получение свободного RM с сервера...");
        string? rm = await ServerApi.GetFreeRmAsync(_settings.ServerAddress);

        if (rm != null)
        {
            _pendingRm = rm;
            _lblRmValue.Text = $"{rm} (свободен)";
            _lblRmValue.ForeColor = _success;
            Log($"Свободный RM: {rm}.");
        }
        else
        {
            _pendingRm = null;
            _lblRmValue.Text = "Сервер недоступен";
            _lblRmValue.ForeColor = _error;
            Log("Не удалось получить RM с сервера.");
        }

        RefreshStatus();
    }

    private static Button MakeAccentButton(string text, int x, int y, int w, int h)
    {
        var btn = new Button
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(w, h),
            FlatStyle = FlatStyle.Flat,
            BackColor = ColorTranslator.FromHtml("#4F6EF7"),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btn.FlatAppearance.BorderSize = 0;
        btn.MouseEnter += (_, _) => btn.BackColor = ColorTranslator.FromHtml("#405BD8");
        btn.MouseLeave += (_, _) => btn.BackColor = ColorTranslator.FromHtml("#4F6EF7");
        return btn;
    }

    private static Button MakeSecondaryButton(string text, int x, int y, int w, int h)
    {
        var btn = new Button
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(w, h),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.White,
            ForeColor = ColorTranslator.FromHtml("#172033"),
            Font = new Font("Segoe UI", 9.5F),
            Cursor = Cursors.Hand
        };
        btn.FlatAppearance.BorderColor = ColorTranslator.FromHtml("#D0D5DD");
        btn.FlatAppearance.BorderSize = 1;
        btn.MouseEnter += (_, _) => btn.BackColor = ColorTranslator.FromHtml("#F0F2F5");
        btn.MouseLeave += (_, _) => btn.BackColor = Color.White;
        return btn;
    }

    private static Button MakeDangerButton(string text, int x, int y, int w, int h)
    {
        var btn = new Button
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(w, h),
            FlatStyle = FlatStyle.Flat,
            BackColor = ColorTranslator.FromHtml("#DC2626"),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btn.FlatAppearance.BorderSize = 0;
        btn.MouseEnter += (_, _) => btn.BackColor = ColorTranslator.FromHtml("#B91C1C");
        btn.MouseLeave += (_, _) => btn.BackColor = ColorTranslator.FromHtml("#DC2626");
        return btn;
    }

    private void BuildUI()
    {
        Text = "Genesys Launcher";
        ClientSize = new Size(520, 520);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = true;
        SizeGripStyle = SizeGripStyle.Hide;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = _bgColor;
        Font = new Font("Segoe UI", 9F);
        AutoScaleMode = AutoScaleMode.Dpi;
        DoubleBuffered = true;

        var lblTitle = new Label
        {
            Text = "Genesys Launcher",
            Font = new Font("Segoe UI", 15F, FontStyle.Bold),
            ForeColor = _textColor,
            Location = new Point(24, 16),
            AutoSize = true
        };

        var lblSubtitle = new Label
        {
            Text = "Автоматический запуск Genesys SIP Phone",
            Font = new Font("Segoe UI", 9F),
            ForeColor = _secondaryText,
            Location = new Point(26, 46),
            AutoSize = true
        };

        // --- Status Card ---
        _statusCard = new CardPanel
        {
            Location = new Point(20, 74),
            Size = new Size(480, 158)
        };

        var lblStatusTitle = new Label
        {
            Text = "Состояние",
            Font = new Font("Segoe UI", 10F, FontStyle.Bold),
            ForeColor = _textColor,
            Location = new Point(0, 0),
            AutoSize = true
        };

        var lblStatus = new Label
        {
            Text = "Статус:",
            Font = new Font("Segoe UI", 9F),
            ForeColor = _secondaryText,
            Location = new Point(0, 32),
            AutoSize = true
        };

        _lblStatusValue = new Label
        {
            Text = "—",
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            ForeColor = _success,
            Location = new Point(110, 32),
            AutoSize = true
        };

        var lblGenesys = new Label
        {
            Text = "Genesys:",
            Font = new Font("Segoe UI", 9F),
            ForeColor = _secondaryText,
            Location = new Point(0, 56),
            AutoSize = true
        };

        _lblGenesysValue = new Label
        {
            Text = "—",
            Font = new Font("Segoe UI", 9F),
            ForeColor = _textColor,
            Location = new Point(110, 56),
            AutoSize = true
        };

        var lblRm = new Label
        {
            Text = "RM:",
            Font = new Font("Segoe UI", 9F),
            ForeColor = _secondaryText,
            Location = new Point(0, 80),
            AutoSize = true
        };

        _lblRmValue = new Label
        {
            Text = "—",
            Font = new Font("Segoe UI", 9F),
            ForeColor = _textColor,
            Location = new Point(110, 80),
            AutoSize = true,
            MaximumSize = new Size(360, 0)
        };

        var lblPath = new Label
        {
            Text = "Путь:",
            Font = new Font("Segoe UI", 9F),
            ForeColor = _secondaryText,
            Location = new Point(0, 104),
            AutoSize = true
        };

        _lblPathValue = new Label
        {
            Text = "—",
            Font = new Font("Segoe UI", 9F),
            ForeColor = _textColor,
            Location = new Point(110, 104),
            AutoSize = true,
            MaximumSize = new Size(360, 0)
        };

        _statusCard.Controls.AddRange(new Control[]
        {
            lblStatusTitle, lblStatus, _lblStatusValue,
            lblGenesys, _lblGenesysValue,
            lblRm, _lblRmValue,
            lblPath, _lblPathValue
        });

        // --- Buttons row 1 ---
        _launchButton = MakeAccentButton("Запустить Genesys", 20, 246, 300, 40);
        _launchButton.Click += LaunchButton_Click;

        _settingsButton = MakeSecondaryButton("Настройки", 340, 246, 160, 40);
        _settingsButton.Click += SettingsButton_Click;

        // --- Buttons row 2 ---
        _stopButton = MakeDangerButton("Выключить Genesys", 20, 296, 235, 40);
        _stopButton.Enabled = false;
        _stopButton.Click += StopButton_Click;

        _restartButton = MakeSecondaryButton("Перезапуск Genesys", 265, 296, 235, 40);
        _restartButton.Enabled = false;
        _restartButton.Click += RestartButton_Click;

        // --- Log Card ---
        _logCard = new CardPanel
        {
            Location = new Point(20, 352),
            Size = new Size(480, 150),
            Padding = new Padding(10)
        };

        var lblLogTitle = new Label
        {
            Text = "Журнал",
            Font = new Font("Segoe UI", 10F, FontStyle.Bold),
            ForeColor = _textColor,
            Dock = DockStyle.Top,
            Height = 22,
            AutoSize = true
        };

        _logBox = new ListBox
        {
            Dock = DockStyle.Fill,
            Font = new Font("Consolas", 8.5F),
            BackColor = Color.White,
            BorderStyle = BorderStyle.None,
            ForeColor = _secondaryText
        };

        _logCard.Controls.Add(_logBox);
        _logCard.Controls.Add(lblLogTitle);

        Controls.AddRange(new Control[]
        {
            lblTitle, lblSubtitle,
            _statusCard,
            _launchButton, _settingsButton,
            _stopButton, _restartButton,
            _logCard
        });
    }

    private void RefreshStatus()
    {
        _paths = GenesysPathResolver.Resolve(_settings.CustomGenesysFolder);

        _lblGenesysValue.Text = _paths.IsValid ? "Найден" : "Не найден";
        _lblGenesysValue.ForeColor = _paths.IsValid ? _success : _error;

        if (_paths.IsValid)
        {
            _lblPathValue.Text = _paths.ExecutablePath;
            _lblPathValue.ForeColor = _textColor;
        }
        else
        {
            _lblPathValue.Text = "Не найден";
            _lblPathValue.ForeColor = _error;
        }

        bool running = GenesysProcessService.IsRunning();

        if (running)
        {
            _lblStatusValue.Text = "Genesys запущен";
            _lblStatusValue.ForeColor = _accent;
            _launchButton.Enabled = false;
            _launchButton.Text = "Genesys запущен";
            _stopButton.Enabled = true;
            _restartButton.Enabled = true;
        }
        else
        {
            _lblStatusValue.Text = _paths.IsValid ? "Готов к запуску" : "Genesys не найден";
            _lblStatusValue.ForeColor = _paths.IsValid ? _success : _error;
            _launchButton.Enabled = _paths.IsValid && _pendingRm != null;
            _launchButton.Text = _pendingRm != null ? "Запустить Genesys" : "Нет свободного RM";
            _stopButton.Enabled = false;
            _restartButton.Enabled = false;
        }
    }

    private void Log(string message)
    {
        string timestamp = DateTime.Now.ToString("HH:mm:ss");
        _logBox.Items.Add($"[{timestamp}] {message}");

        if (_logBox.Items.Count > 200)
            _logBox.Items.RemoveAt(0);

        _logBox.TopIndex = _logBox.Items.Count - 1;
    }

    private async void LaunchButton_Click(object? sender, EventArgs e)
    {
        if (GenesysProcessService.IsRunning())
        {
            Log("Genesys уже запущен.");
            return;
        }

        if (!_paths.IsValid)
        {
            Log("Genesys не найден. Запуск невозможен.");
            return;
        }

        _launchButton.Enabled = false;
        _launchButton.Text = "Проверка сервера...";

        string? rmToUse = _pendingRm;

        if (rmToUse != null)
        {
            Log($"Проверка RM {rmToUse} на сервере...");
            bool available = await ServerApi.IsRmAvailableAsync(_settings.ServerAddress, rmToUse);

            if (!available)
            {
                Log($"RM {rmToUse} больше не свободен. Получение нового...");
                rmToUse = await ServerApi.GetFreeRmAsync(_settings.ServerAddress);

                if (rmToUse == null)
                {
                    Log("Не удалось получить новый RM с сервера.");
                    _launchButton.Enabled = true;
                    _launchButton.Text = "Запустить Genesys";
                    MessageBox.Show(this, "Сервер недоступен. Не удалось получить RM.", "Ошибка",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                Log($"Новый свободный RM: {rmToUse}.");
            }
        }
        else
        {
            Log("Получение RM с сервера...");
            rmToUse = await ServerApi.GetFreeRmAsync(_settings.ServerAddress);

            if (rmToUse == null)
            {
                Log("Сервер недоступен.");
                _launchButton.Enabled = true;
                _launchButton.Text = "Запустить Genesys";
                MessageBox.Show(this, "Сервер недоступен. Не удалось получить RM.", "Ошибка",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            Log($"Свободный RM: {rmToUse}.");
        }

        Log($"Регистрация RM {rmToUse} на сервере...");
        bool claimed = await ServerApi.ClaimRmAsync(_settings.ServerAddress, rmToUse);

        if (!claimed)
        {
            Log($"Не удалось зарегистрировать RM {rmToUse}.");
            _launchButton.Enabled = true;
            _launchButton.Text = "Запустить Genesys";
            MessageBox.Show(this, "Не удалось зарегистрировать RM на сервере.", "Ошибка",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        Log($"RM {rmToUse} зарегистрирован.");

        if (_paths.ConfigExists)
        {
            string? writeError;
            bool written = GenesysConfigService.WriteRm(_paths.ConfigPath, rmToUse, out writeError);

            if (!written)
            {
                Log($"Ошибка записи RM в XML: {writeError}");
                _launchButton.Enabled = true;
                _launchButton.Text = "Запустить Genesys";
                return;
            }

            Log($"RM {rmToUse} записан в конфигурацию.");
        }

        _pendingRm = rmToUse;
        _lblRmValue.Text = $"{rmToUse} (занят)";
        _lblRmValue.ForeColor = _accent;

        string? startError;
        var process = GenesysProcessService.Start(_paths.ExecutablePath, out startError);

        if (process != null)
        {
            Log($"Genesys запущен (PID: {process.Id}). RM: {rmToUse}.");
            RefreshStatus();
        }
        else
        {
            Log($"Ошибка запуска: {startError}");
            _launchButton.Enabled = true;
            _launchButton.Text = "Запустить Genesys";
            MessageBox.Show(this, startError ?? "Не удалось запустить Genesys.", "Ошибка",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void StopButton_Click(object? sender, EventArgs e)
    {
        if (!GenesysProcessService.IsRunning())
        {
            Log("Genesys не запущен.");
            return;
        }

        bool killed = GenesysProcessService.Stop();

        if (killed)
        {
            Log("Genesys остановлен.");

            if (_pendingRm != null)
            {
                Log($"Освобождение RM {_pendingRm} на сервере...");
                await ServerApi.ReleaseRmAsync(_settings.ServerAddress, _pendingRm);
                Log($"RM {_pendingRm} освобождён.");
            }
        }
        else
        {
            Log("Не удалось остановить Genesys.");
        }

        _pendingRm = null;
        _lblRmValue.Text = "—";
        _lblRmValue.ForeColor = _secondaryText;

        RefreshStatus();

        Log("Получение нового свободного RM...");
        string? rm = await ServerApi.GetFreeRmAsync(_settings.ServerAddress);
        if (rm != null)
        {
            _pendingRm = rm;
            _lblRmValue.Text = $"{rm} (свободен)";
            _lblRmValue.ForeColor = _success;
            Log($"Свободный RM: {rm}.");
        }
        else
        {
            Log("Не удалось получить RM с сервера.");
        }
    }

    private async void RestartButton_Click(object? sender, EventArgs e)
    {
        Log("Перезапуск Genesys...");

        if (GenesysProcessService.IsRunning())
        {
            GenesysProcessService.Stop();
            Thread.Sleep(300);

            if (_pendingRm != null)
            {
                Log($"Освобождение RM {_pendingRm}...");
                await ServerApi.ReleaseRmAsync(_settings.ServerAddress, _pendingRm);
            }
        }

        Log("Получение нового свободного RM...");
        string? rm = await ServerApi.GetFreeRmAsync(_settings.ServerAddress);

        if (rm == null)
        {
            Log("Не удалось получить RM с сервера.");
            RefreshStatus();
            return;
        }

        Log($"Регистрация RM {rm}...");
        await ServerApi.ClaimRmAsync(_settings.ServerAddress, rm);

        if (_paths.ConfigExists)
        {
            string? writeError;
            bool written = GenesysConfigService.WriteRm(_paths.ConfigPath, rm, out writeError);

            if (!written)
            {
                Log($"Ошибка записи RM в XML: {writeError}");
                RefreshStatus();
                return;
            }

            Log($"RM {rm} записан в конфигурацию.");
        }

        _pendingRm = rm;
        _lblRmValue.Text = $"{rm} (занят)";
        _lblRmValue.ForeColor = _accent;

        if (!_paths.IsValid)
        {
            Log("Genesys не найден. Запуск невозможен.");
            RefreshStatus();
            return;
        }

        string? startError;
        var process = GenesysProcessService.Start(_paths.ExecutablePath, out startError);

        if (process != null)
        {
            Log($"Genesys перезапущен (PID: {process.Id}). RM: {rm}.");
        }
        else
        {
            Log($"Ошибка перезапуска: {startError}");
        }

        RefreshStatus();
    }

    private void SettingsButton_Click(object? sender, EventArgs e)
    {
        using var form = new SettingsForm(_settings);
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            _settings = form.Result;
            RefreshStatus();
            Log("Настройки сохранены.");
        }
    }

    private void RefreshTimer_Tick(object? sender, EventArgs e)
    {
        bool wasRunning = _lblStatusValue.Text == "Genesys запущен";
        bool isRunning = GenesysProcessService.IsRunning();

        if (wasRunning && !isRunning)
        {
            Log("Genesys закрыт.");
            RefreshStatus();
        }
        else if (!wasRunning && isRunning)
        {
            Log("Genesys обнаружен.");
            RefreshStatus();
        }
    }
}
