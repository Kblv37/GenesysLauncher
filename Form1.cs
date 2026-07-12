using System.Diagnostics;

namespace GenesysLauncher;

public partial class Form1 : Form
{
    private readonly Color _bgColor = ColorTranslator.FromHtml("#F5F7FB");
    private readonly Color _textColor = ColorTranslator.FromHtml("#172033");
    private readonly Color _secondaryText = ColorTranslator.FromHtml("#667085");
    private readonly Color _accent = ColorTranslator.FromHtml("#4F6EF7");
    private readonly Color _success = ColorTranslator.FromHtml("#16A34A");
    private readonly Color _warning = ColorTranslator.FromHtml("#D97706");
    private readonly Color _error = ColorTranslator.FromHtml("#DC2626");

    private CardPanel _statusCard = null!;
    private Label _lblServerValue = null!;
    private Label _lblAssignedRmValue = null!;
    private Label _lblCurrentRmValue = null!;
    private Label _lblGenesysValue = null!;
    private Label _lblPathValue = null!;
    private Button _launchButton = null!;
    private Button _settingsButton = null!;
    private Button _stopButton = null!;
    private Button _restartButton = null!;
    private ListBox _logBox = null!;
    private CardPanel _logCard = null!;
    private TextBox _operatorNameBox = null!;

    private readonly LauncherSessionState _session = new();
    private LauncherSettings _settings = new();
    private GenesysPaths _paths = null!;
    private RmServerClient _serverClient = null!;
    private System.Windows.Forms.Timer _refreshTimer = null!;
    private System.Windows.Forms.Timer? _heartbeatTimer;
    private Process? _genesysProcess;
    private bool _isOperating;

    private FileSystemWatcher? _xmlWatcher;
    private System.Windows.Forms.Timer? _xmlDebounceTimer;
    private string? _lastKnownRm;
    private CancellationTokenSource? _disposeCts;
    private CancellationTokenSource? _serverPollCts;
    private bool _serverPollRunning;

    public Form1(LauncherSettings? settings = null)
    {
        InitializeComponent();
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath)!;
        BuildUI();

        _settings = settings ?? LauncherSettingsService.Load();
        _paths = GenesysPathResolver.Resolve(_settings.CustomGenesysFolder);
        _serverClient = new RmServerClient(_settings.ServerAddress);
        _disposeCts = new CancellationTokenSource();

        _operatorNameBox.Text = _settings.UserFullName;

        _refreshTimer = new System.Windows.Forms.Timer { Interval = 2000 };
        _refreshTimer.Tick += RefreshTimer_Tick;
        _refreshTimer.Start();

        Log("Genesys Launcher запущен.");
        _ = InitAsync();
    }

    private async Task InitAsync()
    {
        UpdateServerLabel("ПРОВЕРКА", _warning);
        _launchButton.Enabled = false;

        bool healthy = await _serverClient.CheckHealthAsync(_disposeCts!.Token);

        if (healthy)
        {
            _session.ServerAvailable = true;
            _session.ServerStatusText = "ONLINE";
            UpdateServerLabel("ONLINE", _success);
            Log("Сервер доступен.");

            var status = await _serverClient.GetStatusAsync(_disposeCts.Token);
            if (status != null)
            {
                _session.TotalRmCount = status.Statistics?.Total ?? 0;
                _session.FreeRmCount = status.Statistics?.Free ?? 0;
                Log($"RM на сервере: всего {_session.TotalRmCount}, свободных {_session.FreeRmCount}.");

                var freeRm = RmServerClient.FindFreeRm(status);
                if (freeRm != null)
                    Log($"Доступен RM: {freeRm.Number}.");
            }
        }
        else
        {
            _session.ServerAvailable = false;
            _session.ServerStatusText = "OFFLINE";
            UpdateServerLabel("OFFLINE", _warning);
            Log("Сервер недоступен.");
        }

        ReadCurrentRmFromXml();

        if (GenesysProcessService.IsRunning())
        {
            _session.GenesysIsRunning = true;
            Log("Genesys уже запущен.");
            StartXmlWatcher();
            AttachProcessMonitorExisting();

            if (!_session.ServerAvailable)
                StartServerPolling();
        }

        RefreshStatus();
    }

    private void ReadCurrentRmFromXml()
    {
        if (!_paths.ConfigExists) return;

        string? error;
        string? rm = GenesysConfigService.ReadRm(_paths.ConfigPath, out error);
        _session.CurrentRm = rm;
        _lastKnownRm = rm;
    }

    private void UpdateServerLabel(string text, Color color)
    {
        _lblServerValue.Text = text;
        _lblServerValue.ForeColor = color;
    }

    private string GetUserFullName() => _operatorNameBox.Text?.Trim() ?? "";

    private void SaveLastAssignedRm(string? rm)
    {
        _settings.LastAssignedRm = rm;
        LauncherSettingsService.Save(_settings);
    }

    #region UI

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
        ClientSize = new Size(520, 550);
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

        _statusCard = new CardPanel
        {
            Location = new Point(20, 74),
            Size = new Size(480, 170)
        };

        int lx = 120;

        _statusCard.Controls.Add(MakeFieldLabel("Сервер:", 0, 28));
        _lblServerValue = MakeFieldValue("ПРОВЕРКА", lx, 28, _warning);
        _statusCard.Controls.Add(_lblServerValue);

        _statusCard.Controls.Add(MakeFieldLabel("Назначен:", 0, 50));
        _lblAssignedRmValue = MakeFieldValue("—", lx, 50, _secondaryText);
        _statusCard.Controls.Add(_lblAssignedRmValue);

        _statusCard.Controls.Add(MakeFieldLabel("Текущий RM:", 0, 72));
        _lblCurrentRmValue = MakeFieldValue("—", lx, 72, _secondaryText);
        _statusCard.Controls.Add(_lblCurrentRmValue);

        _statusCard.Controls.Add(MakeFieldLabel("Genesys:", 0, 94));
        _lblGenesysValue = MakeFieldValue("—", lx, 94, _secondaryText);
        _statusCard.Controls.Add(_lblGenesysValue);

        _statusCard.Controls.Add(MakeFieldLabel("Путь:", 0, 116));
        _lblPathValue = MakeFieldValue("—", lx, 116, _secondaryText);
        _lblPathValue.MaximumSize = new Size(350, 0);
        _statusCard.Controls.Add(_lblPathValue);

        var lblOperator = new Label
        {
            Text = "ФИО оператора",
            Font = new Font("Segoe UI", 9F),
            ForeColor = _secondaryText,
            Location = new Point(24, 252),
            AutoSize = true
        };

        _operatorNameBox = new TextBox
        {
            Location = new Point(24, 272),
            Size = new Size(476, 26),
            Font = new Font("Segoe UI", 9.5F),
            PlaceholderText = "Введите ФИО оператора (необязательно)"
        };
        _operatorNameBox.Leave += OperatorNameBox_Leave;

        _launchButton = MakeAccentButton("Запустить Genesys", 20, 310, 300, 40);
        _launchButton.Click += LaunchButton_Click;

        _settingsButton = MakeSecondaryButton("Настройки", 340, 310, 160, 40);
        _settingsButton.Click += SettingsButton_Click;

        _stopButton = MakeDangerButton("Выключить Genesys", 20, 358, 235, 40);
        _stopButton.Enabled = false;
        _stopButton.Click += StopButton_Click;

        _restartButton = MakeSecondaryButton("Перезапустить Genesys", 265, 358, 235, 40);
        _restartButton.Enabled = false;
        _restartButton.Click += RestartButton_Click;

        _logCard = new CardPanel
        {
            Location = new Point(20, 406),
            Size = new Size(480, 128),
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
            lblOperator, _operatorNameBox,
            _launchButton, _settingsButton,
            _stopButton, _restartButton,
            _logCard
        });
    }

    private static Label MakeFieldLabel(string text, int x, int y)
    {
        return new Label
        {
            Text = text,
            Font = new Font("Segoe UI", 9F),
            ForeColor = ColorTranslator.FromHtml("#667085"),
            Location = new Point(x, y),
            AutoSize = true
        };
    }

    private static Label MakeFieldValue(string text, int x, int y, Color color)
    {
        return new Label
        {
            Text = text,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            ForeColor = color,
            Location = new Point(x, y),
            AutoSize = true
        };
    }

    #endregion

    #region Status

    private void RefreshStatus()
    {
        _paths = GenesysPathResolver.Resolve(_settings.CustomGenesysFolder);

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

        _lblAssignedRmValue.Text = _session.AssignedRm ?? "—";
        _lblAssignedRmValue.ForeColor = _session.AssignedRm != null ? _accent : _secondaryText;

        _lblCurrentRmValue.Text = _session.CurrentRm ?? "Не указан";
        _lblCurrentRmValue.ForeColor = _session.CurrentRm != null ? _textColor : _secondaryText;

        if (_session.GenesysIsRunning)
        {
            _lblGenesysValue.Text = "ЗАПУЩЕН";
            _lblGenesysValue.ForeColor = _accent;
            _launchButton.Enabled = false;
            _launchButton.Text = "Genesys запущен";
            _stopButton.Enabled = true;
            _restartButton.Enabled = !_isOperating;
        }
        else
        {
            bool canLaunch = _paths.IsValid;
            _lblGenesysValue.Text = "НЕ ЗАПУЩЕН";
            _lblGenesysValue.ForeColor = _paths.IsValid ? _success : _error;
            _launchButton.Enabled = canLaunch && !_isOperating;
            _launchButton.Text = _isOperating ? "Подготовка..." : "Запустить Genesys";
            _stopButton.Enabled = false;
            _restartButton.Enabled = false;
        }
    }

    #endregion

    #region Logging

    private void Log(string message)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => Log(message));
            return;
        }

        string timestamp = DateTime.Now.ToString("HH:mm:ss");
        _logBox.Items.Add($"[{timestamp}] {message}");

        if (_logBox.Items.Count > 500)
            _logBox.Items.RemoveAt(0);

        _logBox.TopIndex = _logBox.Items.Count - 1;
    }

    #endregion

    #region Operator Name

    private void OperatorNameBox_Leave(object? sender, EventArgs e)
    {
        _settings.UserFullName = GetUserFullName();
        LauncherSettingsService.Save(_settings);
    }

    #endregion

    #region Launch

    private async void LaunchButton_Click(object? sender, EventArgs e)
    {
        if (_isOperating || _session.GenesysIsRunning)
            return;

        _isOperating = true;
        RefreshStatus();

        try
        {
            await LaunchGenesysAsync();
        }
        finally
        {
            _isOperating = false;
            RefreshStatus();
        }
    }

    private async Task LaunchGenesysAsync()
    {
        if (!_paths.IsValid)
        {
            Log("Genesys не найден. Запуск невозможен.");
            return;
        }

        if (GenesysProcessService.IsRunning())
        {
            Log("Genesys уже запущен (обнаружен процесс).");
            _session.GenesysIsRunning = true;
            StartXmlWatcher();
            RefreshStatus();
            return;
        }

        string userFullName = GetUserFullName();
        string? rmToUse = null;
        bool serverClaimed = false;

        bool serverAvailable = false;
        Log("Проверка сервера...");
        try
        {
            var ct = _disposeCts?.Token ?? CancellationToken.None;
            serverAvailable = await _serverClient.CheckHealthAsync(ct);
        }
        catch
        {
            serverAvailable = false;
        }

        if (serverAvailable)
        {
            _session.ServerAvailable = true;
            _session.ServerStatusText = "ONLINE";
            UpdateServerLabel("ONLINE", _success);

            string? lastRm = _settings.LastAssignedRm;

            if (!string.IsNullOrEmpty(lastRm) && !_session.RmDisabled)
            {
                Log($"Попытка вернуть прежний RM {lastRm}...");
                try
                {
                    var ct = _disposeCts?.Token ?? CancellationToken.None;
                    var reclaimResult = await _serverClient.ReclaimAsync(
                        _session.ComputerName, userFullName, lastRm, ct);

                    if (reclaimResult != null && reclaimResult.Success && !string.IsNullOrEmpty(reclaimResult.AssignedRm))
                    {
                        rmToUse = reclaimResult.AssignedRm;
                        serverClaimed = true;
                        Log($"Reclaim: RM {rmToUse} возвращён.");
                    }
                    else
                    {
                        string reason = reclaimResult?.Message ?? "API не реализован";
                        Log($"Reclaim: прежний RM недоступен ({reason}).");
                    }
                }
                catch
                {
                    Log("Reclaim: ошибка запроса. Выполняется allocate.");
                }
            }
            else if (_session.RmDisabled)
            {
                Log("Текущий RM отключён. Требуется новый RM.");
            }

            if (rmToUse == null)
            {
                Log("Запрос allocate...");
                try
                {
                    var ct = _disposeCts?.Token ?? CancellationToken.None;
                    var allocateResult = await _serverClient.AllocateAsync(
                        _session.ComputerName, userFullName, ct);

                    if (allocateResult != null && allocateResult.Success && !string.IsNullOrEmpty(allocateResult.AssignedRm))
                    {
                        rmToUse = allocateResult.AssignedRm;
                        serverClaimed = true;
                        Log($"Allocate: назначен RM {rmToUse}.");
                    }
                    else
                    {
                        Log("Allocate: API не вернул результат.");
                    }
                }
                catch
                {
                    Log("Allocate: сервер не поддерживает allocate.");
                }
            }

            if (rmToUse != null)
                await CleanupOldRmsAsync(rmToUse);
        }
        else
        {
            _session.ServerAvailable = false;
            _session.ServerStatusText = "OFFLINE";
            UpdateServerLabel("OFFLINE", _warning);
        }

        if (_session.ServerAvailable && rmToUse == null)
        {
            Log("Сервер доступен, но RM не получен.");
            MessageBox.Show(this,
                "Сервер доступен, но не удалось получить RM.\nОбратитесь к администратору.",
                "RM не получен",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        if (!_session.ServerAvailable)
            Log("Сервер RM недоступен. Genesys будет запущен с текущим RM из конфигурации.");

        if (rmToUse != null)
        {
            Log($"Запись RM {rmToUse} в конфигурацию...");
            if (_paths.ConfigExists)
            {
                string? writeError;
                bool written = GenesysConfigService.WriteRm(_paths.ConfigPath, rmToUse, out writeError);
                if (!written)
                {
                    Log($"Ошибка записи RM в XML: {writeError}");
                    MessageBox.Show(this,
                        $"Не удалось записать RM в конфигурацию:\n{writeError}",
                        "Ошибка",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                    return;
                }

                string? verifyError;
                string? verifyRm = GenesysConfigService.ReadRm(_paths.ConfigPath, out verifyError);
                if (verifyRm != rmToUse)
                {
                    Log($"Верификация не пройдена: ожидалось {rmToUse}, получено {verifyRm ?? "(пусто)"}.");
                    return;
                }

                Log($"RM {rmToUse} записан и проверен.");
                _session.AssignedRm = rmToUse;

                if (serverClaimed)
                    SaveLastAssignedRm(rmToUse);
            }
        }

        ReadCurrentRmFromXml();

        string? currentRm = _session.CurrentRm;
        if (string.IsNullOrEmpty(currentRm) && rmToUse == null)
        {
            Log("RM не задан и сервер недоступен. Запуск невозможен.");
            MessageBox.Show(this,
                "RM не задан в конфигурации и сервер недоступен.\nУкажите RM вручную или настройте сервер.",
                "Ошибка",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return;
        }

        Log("Запуск Genesys...");
        string? startError;
        var process = GenesysProcessService.Start(_paths.ExecutablePath, out startError);

        if (process != null)
        {
            _genesysProcess = process;
            _session.GenesysIsRunning = true;
            _session.GenesysWasLaunchedByUs = true;
            _session.RmDisabled = false;
            if (serverClaimed)
                _session.HasServerAssignment = true;
            Log($"Genesys запущен (PID: {process.Id}). RM: {currentRm ?? rmToUse ?? "(текущий)"}.");
            StartXmlWatcher();
            AttachProcessMonitor(process);
            StartHeartbeat();

            if (_session.ServerAvailable)
            {
                var status = await _serverClient.GetStatusAsync(_disposeCts?.Token ?? CancellationToken.None);
                if (status != null)
                {
                    _session.TotalRmCount = status.Statistics?.Total ?? 0;
                    _session.FreeRmCount = status.Statistics?.Free ?? 0;
                }
            }
            else
            {
                StartServerPolling();
            }
        }
        else
        {
            Log($"Ошибка запуска: {startError}");
            if (serverClaimed)
            {
                Log("Genesys не запущен — попытка освободить серверное назначение...");
                await ReleaseRmAsync(rmToUse!);
            }
            MessageBox.Show(this,
                startError ?? "Не удалось запустить Genesys.",
                "Ошибка",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    #endregion

    #region Stop / Restart

    private void StopButton_Click(object? sender, EventArgs e)
    {
        if (!GenesysProcessService.IsRunning())
        {
            Log("Genesys не запущен.");
            return;
        }

        Log("Остановка Genesys...");
        bool killed = GenesysProcessService.Stop();

        if (killed)
            Log("Genesys остановлен.");
        else
            Log("Не удалось остановить Genesys.");

        HandleGenesysExited();
    }

    private async void RestartButton_Click(object? sender, EventArgs e)
    {
        if (_isOperating)
            return;

        if (!GenesysProcessService.IsRunning())
        {
            Log("Genesys не запущен. Выполняется обычный запуск...");
            _isOperating = true;
            RefreshStatus();
            try
            {
                await LaunchGenesysAsync();
            }
            finally
            {
                _isOperating = false;
                RefreshStatus();
            }
            return;
        }

        _isOperating = true;
        RefreshStatus();

        try
        {
            Log("Перезапуск Genesys...");

            StopHeartbeat();
            StopXmlWatcher();
            StopServerPolling();

            ReadCurrentRmFromXml();
            string? actualRm = _session.CurrentRm;

            Log("Остановка Genesys...");
            bool killed = GenesysProcessService.Stop();
            if (!killed)
            {
                Log("Не удалось остановить Genesys. Перезапуск отменён.");
                return;
            }

            for (int i = 0; i < 50; i++)
            {
                if (!GenesysProcessService.IsRunning()) break;
                await Task.Delay(100);
            }

            if (GenesysProcessService.IsRunning())
            {
                Log("Genesys не завершился вовремя. Перезапуск отменён.");
                return;
            }

            string userFullName = GetUserFullName();

            _session.GenesysIsRunning = false;
            _session.GenesysWasLaunchedByUs = false;
            _genesysProcess = null;

            if (!string.IsNullOrEmpty(actualRm) && _session.ServerAvailable && _session.HasServerAssignment)
            {
                if (!_session.RmDisabled)
                {
                    Log($"Перевод RM {actualRm} в PENDING (restart)...");
                    await PendingRmAsync(actualRm, "restart");
                }
                else
                {
                    Log($"RM {actualRm} отключён. PENDING не отправляется.");
                }
            }

            _session.AssignedRm = null;
            _session.HasServerAssignment = false;
            _session.CurrentRm = null;
            _lastKnownRm = null;

            string? rmToUse = null;
            bool serverClaimed = false;

            if (_session.ServerAvailable)
            {
                string? pendingRm = await FindMyPendingRmAsync();

                if (!string.IsNullOrEmpty(pendingRm) && !_session.RmDisabled)
                {
                    Log($"Найден PENDING RM {pendingRm} для {_session.ComputerName}. Попытка reclaim...");
                    try
                    {
                        var ct = _disposeCts?.Token ?? CancellationToken.None;
                        var reclaimResult = await _serverClient.ReclaimAsync(
                            _session.ComputerName, userFullName, pendingRm, ct);

                        if (reclaimResult != null && reclaimResult.Success && !string.IsNullOrEmpty(reclaimResult.AssignedRm))
                        {
                            rmToUse = reclaimResult.AssignedRm;
                            serverClaimed = true;
                            Log($"Reclaim: RM {rmToUse} возвращён.");
                        }
                        else
                        {
                            string reason = reclaimResult?.Message ?? "API не реализован";
                            Log($"Reclaim: PENDING RM недоступен ({reason}).");
                        }
                    }
                    catch
                    {
                        Log("Reclaim: ошибка запроса.");
                    }
                }
                else if (_session.RmDisabled)
                {
                    Log("RM отключён. Требуется новый RM.");
                }
                else
                {
                    Log("PENDING RM для этого компьютера не найден.");
                }

                if (rmToUse == null)
                {
                    Log("Запрос allocate...");
                    try
                    {
                        var ct = _disposeCts?.Token ?? CancellationToken.None;
                        var allocateResult = await _serverClient.AllocateAsync(
                            _session.ComputerName, userFullName, ct);

                        if (allocateResult != null && allocateResult.Success && !string.IsNullOrEmpty(allocateResult.AssignedRm))
                        {
                            rmToUse = allocateResult.AssignedRm;
                            serverClaimed = true;
                            Log($"Allocate: назначен RM {rmToUse}.");
                        }
                        else
                        {
                            Log("Allocate: API не вернул результат.");
                        }
                    }
                    catch
                    {
                        Log("Allocate: сервер не поддерживает allocate.");
                    }
                }

                if (rmToUse != null)
                    await CleanupOldRmsAsync(rmToUse);
            }

            if (_session.ServerAvailable && rmToUse == null)
            {
                Log("Сервер доступен, но RM не получен.");
                MessageBox.Show(this,
                    "Сервер доступен, но не удалось получить RM.\nОбратитесь к администратору.",
                    "RM не получен",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            if (!_session.ServerAvailable)
                Log("Сервер RM недоступен. Genesys будет запущен с текущим RM из конфигурации.");

            if (rmToUse != null)
            {
                Log($"Запись RM {rmToUse} в конфигурацию...");
                if (_paths.ConfigExists)
                {
                    string? writeError;
                    bool written = GenesysConfigService.WriteRm(_paths.ConfigPath, rmToUse, out writeError);
                    if (!written)
                    {
                        Log($"Ошибка записи RM в XML: {writeError}");
                        MessageBox.Show(this,
                            $"Не удалось записать RM в конфигурацию:\n{writeError}",
                            "Ошибка",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Error);
                        return;
                    }

                    string? verifyError;
                    string? verifyRm = GenesysConfigService.ReadRm(_paths.ConfigPath, out verifyError);
                    if (verifyRm != rmToUse)
                    {
                        Log($"Верификация не пройдена: ожидалось {rmToUse}, получено {verifyRm ?? "(пусто)"}.");
                        return;
                    }

                    Log($"RM {rmToUse} записан и проверен.");
                    _session.AssignedRm = rmToUse;

                    if (serverClaimed)
                        SaveLastAssignedRm(rmToUse);
                }
            }

            ReadCurrentRmFromXml();

            Log("Запуск Genesys...");
            string? startError;
            var process = GenesysProcessService.Start(_paths.ExecutablePath, out startError);

            if (process != null)
            {
                _genesysProcess = process;
                _session.GenesysIsRunning = true;
                _session.GenesysWasLaunchedByUs = true;
                _session.RmDisabled = false;
                if (serverClaimed)
                    _session.HasServerAssignment = true;
                Log($"Genesys перезапущен (PID: {process.Id}). RM: {_session.CurrentRm ?? rmToUse ?? "(текущий)"}.");
                StartXmlWatcher();
                AttachProcessMonitor(process);
                StartHeartbeat();

                if (_session.ServerAvailable)
                {
                    var status = await _serverClient.GetStatusAsync(_disposeCts?.Token ?? CancellationToken.None);
                    if (status != null)
                    {
                        _session.TotalRmCount = status.Statistics?.Total ?? 0;
                        _session.FreeRmCount = status.Statistics?.Free ?? 0;
                    }
                }
                else
                {
                    StartServerPolling();
                }
            }
            else
            {
                Log($"Ошибка запуска: {startError}");
                if (serverClaimed)
                {
                    Log("Genesys не запущен — попытка освободить серверное назначение...");
                    await ReleaseRmAsync(rmToUse!);
                }
                MessageBox.Show(this,
                    startError ?? "Не удалось запустить Genesys.",
                    "Ошибка",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }
        finally
        {
            _isOperating = false;
            RefreshStatus();
        }
    }

    #endregion

    #region Heartbeat

    private void StartHeartbeat()
    {
        StopHeartbeat();

        if (!_session.ServerAvailable || !_session.HasServerAssignment || string.IsNullOrEmpty(_session.AssignedRm))
            return;

        _heartbeatTimer = new System.Windows.Forms.Timer { Interval = 30_000 };
        _heartbeatTimer.Tick += HeartbeatTimer_Tick;
        _heartbeatTimer.Start();
        Log("Heartbeat запущен (30 сек).");
    }

    private void StopHeartbeat()
    {
        if (_heartbeatTimer != null)
        {
            _heartbeatTimer.Stop();
            _heartbeatTimer.Dispose();
            _heartbeatTimer = null;
        }
    }

    private async void HeartbeatTimer_Tick(object? sender, EventArgs e)
    {
        if (!_session.GenesysIsRunning || !_session.HasServerAssignment || string.IsNullOrEmpty(_session.AssignedRm))
        {
            StopHeartbeat();
            return;
        }

        if (!GenesysProcessService.IsRunning())
        {
            StopHeartbeat();
            return;
        }

        try
        {
            var ct = _disposeCts?.Token ?? CancellationToken.None;
            var response = await _serverClient.HeartbeatAsync(
                _session.ComputerName, GetUserFullName(), _session.AssignedRm, ct);

            if (response == null)
            {
                _session.ServerAvailable = false;
                _session.ServerStatusText = "OFFLINE";
                StopHeartbeat();
                BeginInvoke(() => UpdateServerLabel("OFFLINE", _warning));
                Log("Сервер недоступен. Переключение в режим мониторинга...");
                StartServerPolling();
                return;
            }

            if (response.DisablePending && !_session.RmDisabled)
            {
                _session.RmDisabled = true;
                Log($"Heartbeat: RM {_session.AssignedRm} отключается администратором.");
            }
            else if (!response.DisablePending && _session.RmDisabled)
            {
                _session.RmDisabled = false;
                Log($"Heartbeat: RM {_session.AssignedRm} снова доступен.");
            }
        }
        catch
        {
            _session.ServerAvailable = false;
            _session.ServerStatusText = "OFFLINE";
            StopHeartbeat();
            BeginInvoke(() => UpdateServerLabel("OFFLINE", _warning));
            Log("Сервер недоступен. Переключение в режим мониторинга...");
            StartServerPolling();
        }
    }

    #endregion

    #region Server Polling (reconnect)

    private void StartServerPolling()
    {
        if (_serverPollRunning) return;
        if (!_session.GenesysIsRunning) return;

        StopServerPolling();
        var cts = new CancellationTokenSource();
        _serverPollCts = cts;
        _serverPollRunning = true;
        _ = ServerPollLoopAsync(cts.Token);
    }

    private void StopServerPolling()
    {
        _serverPollRunning = false;
        _serverPollCts?.Cancel();
        _serverPollCts?.Dispose();
        _serverPollCts = null;
    }

    private async Task ServerPollLoopAsync(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested && _session.GenesysIsRunning && !_session.ServerAvailable)
            {
                await Task.Delay(10_000, ct);

                if (ct.IsCancellationRequested) break;
                if (!_session.GenesysIsRunning) break;
                if (_session.ServerAvailable) break;

                bool healthy = false;
                try
                {
                    healthy = await _serverClient.CheckHealthAsync(ct);
                }
                catch
                {
                }

                if (!healthy) continue;

                await SyncRmToServerAsync();
                break;
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            _serverPollRunning = false;
        }
    }

    private async Task SyncRmToServerAsync()
    {
        try
        {
            var ct = _disposeCts?.Token ?? CancellationToken.None;

            _session.ServerAvailable = true;
            _session.ServerStatusText = "ONLINE";
            BeginInvoke(() => UpdateServerLabel("ONLINE", _success));

            ReadCurrentRmFromXml();
            string? currentRm = _session.CurrentRm;

            if (string.IsNullOrEmpty(currentRm))
            {
                Log("Сервер восстановлен, но RM не задан в конфигурации.");
                BeginInvoke(() => RefreshStatus());
                return;
            }

            var status = await _serverClient.GetStatusAsync(ct);
            if (status != null)
            {
                _session.TotalRmCount = status.Statistics?.Total ?? 0;
                _session.FreeRmCount = status.Statistics?.Free ?? 0;
            }

            bool rmExistsForUs = status?.Rms?.Any(r =>
                string.Equals(r.Number, currentRm, StringComparison.Ordinal) &&
                string.Equals(r.ComputerName, _session.ComputerName, StringComparison.OrdinalIgnoreCase)) ?? false;

            if (!rmExistsForUs)
            {
                Log($"RM {currentRm} не найден на сервере. Регистрация...");
                bool registered = await _serverClient.ManualChangeAsync(
                    _session.ComputerName, GetUserFullName(), "", currentRm, ct);

                if (!registered)
                {
                    Log("Не удалось зарегистрировать RM на сервере. Genesys работает локально.");
                    _session.HasServerAssignment = false;
                    BeginInvoke(() => RefreshStatus());
                    return;
                }
            }

            _session.AssignedRm = currentRm;
            _session.HasServerAssignment = true;
            _session.RmDisabled = false;
            SaveLastAssignedRm(currentRm);

            StartHeartbeat();

            BeginInvoke(() => RefreshStatus());
            Log($"Связь с сервером восстановлена. RM синхронизирован: {currentRm}.");
        }
        catch (Exception ex)
        {
            Log($"Ошибка синхронизации с сервером: {ex.Message}");
            _session.ServerAvailable = false;
            _session.ServerStatusText = "OFFLINE";
            BeginInvoke(() =>
            {
                UpdateServerLabel("OFFLINE", _warning);
                RefreshStatus();
            });
            if (_session.GenesysIsRunning)
                StartServerPolling();
        }
    }

    private async Task<string?> FindMyPendingRmAsync()
    {
        try
        {
            var ct = _disposeCts?.Token ?? CancellationToken.None;
            var status = await _serverClient.GetStatusAsync(ct);
            if (status?.Rms == null) return null;

            return status.Rms
                .Where(r => !string.IsNullOrEmpty(r.Number) &&
                            string.Equals(r.Status, "PENDING", StringComparison.OrdinalIgnoreCase) &&
                            string.Equals(r.ComputerName, _session.ComputerName, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(r => r.LastHeartbeat ?? "")
                .FirstOrDefault()?.Number;
        }
        catch
        {
            return null;
        }
    }

    private async Task CleanupOldRmsAsync(string keepRm)
    {
        try
        {
            var ct = _disposeCts?.Token ?? CancellationToken.None;
            var status = await _serverClient.GetStatusAsync(ct);
            if (status?.Rms == null) return;

            var oldRms = status.Rms
                .Where(r => !string.IsNullOrEmpty(r.Number) &&
                            !string.Equals(r.Number, keepRm, StringComparison.Ordinal) &&
                            string.Equals(r.ComputerName, _session.ComputerName, StringComparison.OrdinalIgnoreCase) &&
                            r.Status != "FREE")
                .ToList();

            foreach (var old in oldRms)
            {
                Log($"Освобождение старого RM {old.Number} ({old.Status})...");
                await ReleaseRmAsync(old.Number!);
            }
        }
        catch
        {
        }
    }

    #endregion

    #region Release / Pending

    private async Task<bool> ReleaseRmAsync(string rm)
    {
        try
        {
            var ct = _disposeCts?.Token ?? CancellationToken.None;
            bool ok = await _serverClient.ReleaseAsync(_session.ComputerName, GetUserFullName(), rm, ct);
            if (ok)
            {
                Log($"Release: RM {rm} освобождён.");
                return true;
            }

            Log($"Release: API не реализован или ошибка (RM {rm}).");
            return false;
        }
        catch
        {
            Log($"Release: ошибка запроса (RM {rm}).");
            return false;
        }
    }

    private async Task<bool> PendingRmAsync(string rm, string reason)
    {
        try
        {
            var ct = _disposeCts?.Token ?? CancellationToken.None;
            bool ok = await _serverClient.PendingAsync(
                _session.ComputerName, GetUserFullName(), rm, reason, ct);
            if (ok)
            {
                Log($"Pending: RM {rm} переведён в PENDING ({reason}).");
                return true;
            }

            Log($"Pending: API не реализован или ошибка (RM {rm}).");
            return false;
        }
        catch
        {
            Log($"Pending: ошибка запроса (RM {rm}).");
            return false;
        }
    }

    #endregion

    #region Settings

    private void SettingsButton_Click(object? sender, EventArgs e)
    {
        using var form = new SettingsForm(_settings);
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            _settings = form.Result;
            _operatorNameBox.Text = _settings.UserFullName;

            StopServerPolling();
            _serverClient?.Dispose();
            _serverClient = new RmServerClient(_settings.ServerAddress);

            Log("Настройки сохранены.");
            _ = RefreshServerStatusAsync();
        }
    }

    private async Task RefreshServerStatusAsync()
    {
        UpdateServerLabel("ПРОВЕРКА", _warning);

        try
        {
            var ct = _disposeCts?.Token ?? CancellationToken.None;
            bool ok = await _serverClient.CheckHealthAsync(ct);

            if (ok)
            {
                _session.ServerAvailable = true;
                _session.ServerStatusText = "ONLINE";
                UpdateServerLabel("ONLINE", _success);
                Log("Сервер доступен.");

                var status = await _serverClient.GetStatusAsync(ct);
                if (status != null)
                {
                    _session.FreeRmCount = status.Statistics?.Free ?? 0;
                    _session.TotalRmCount = status.Statistics?.Total ?? 0;
                    Log($"RM на сервере: всего {_session.TotalRmCount}, свободных {_session.FreeRmCount}.");
                }

                if (_session.GenesysIsRunning)
                {
                    StopServerPolling();
                    await SyncRmToServerAsync();
                }
            }
            else
            {
                _session.ServerAvailable = false;
                _session.ServerStatusText = "OFFLINE";
                UpdateServerLabel("OFFLINE", _warning);
                Log("Сервер недоступен.");

                if (_session.GenesysIsRunning)
                    StartServerPolling();
            }
        }
        catch
        {
            _session.ServerAvailable = false;
            _session.ServerStatusText = "OFFLINE";
            UpdateServerLabel("OFFLINE", _warning);

            if (_session.GenesysIsRunning)
                StartServerPolling();
        }

        RefreshStatus();
    }

    #endregion

    #region Process Monitoring

    private void AttachProcessMonitor(Process process)
    {
        try
        {
            process.EnableRaisingEvents = true;
            process.Exited += Process_Exited;
        }
        catch
        {
            Log("Не удалось подписаться на событие выхода процесса. Мониторинг через таймер.");
        }
    }

    private void AttachProcessMonitorExisting()
    {
        try
        {
            var processes = Process.GetProcessesByName("GenesysSIPPhone");
            if (processes.Length > 0)
            {
                _genesysProcess = processes[0];
                AttachProcessMonitor(_genesysProcess);
            }
        }
        catch
        {
            // fallback to timer
        }
    }

    private void Process_Exited(object? sender, EventArgs e)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => Process_Exited(sender, e));
            return;
        }

        HandleGenesysExited();
    }

    private async void HandleGenesysExited()
    {
        _session.GenesysIsRunning = false;
        _session.GenesysWasLaunchedByUs = false;
        _genesysProcess = null;

        StopHeartbeat();
        StopXmlWatcher();
        StopServerPolling();

        Log("Genesys закрыт.");

        ReadCurrentRmFromXml();
        string? actualRm = _session.CurrentRm;

        if (_session.HasServerAssignment && !string.IsNullOrEmpty(actualRm) && _session.ServerAvailable)
        {
            if (!_session.RmDisabled)
            {
                await PendingRmAsync(actualRm, "exit");
            }
            else
            {
                Log($"RM {actualRm} отключён. PENDING не отправляется.");
            }
        }

        _session.HasServerAssignment = false;
        _session.AssignedRm = null;
        RefreshStatus();
    }

    #endregion

    #region XML Watcher

    private void StartXmlWatcher()
    {
        if (_xmlWatcher != null) return;
        if (!_paths.ConfigExists) return;

        string? dir = Path.GetDirectoryName(_paths.ConfigPath);
        string? file = Path.GetFileName(_paths.ConfigPath);
        if (dir == null || file == null) return;

        try
        {
            _xmlWatcher = new FileSystemWatcher(dir, file)
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size
            };

            _xmlDebounceTimer = new System.Windows.Forms.Timer { Interval = 600 };
            _xmlDebounceTimer.Tick += XmlDebounceTimer_Tick;

            _xmlWatcher.Changed += XmlWatcher_Changed;
            _xmlWatcher.EnableRaisingEvents = true;

            string? error;
            _lastKnownRm = GenesysConfigService.ReadRm(_paths.ConfigPath, out error);

            Log("Наблюдение за XML запущено.");
        }
        catch (Exception ex)
        {
            Log($"Не удалось запустить наблюдение за XML: {ex.Message}");
        }
    }

    private void StopXmlWatcher()
    {
        if (_xmlWatcher != null)
        {
            _xmlWatcher.EnableRaisingEvents = false;
            _xmlWatcher.Changed -= XmlWatcher_Changed;
            _xmlWatcher.Dispose();
            _xmlWatcher = null;
        }

        if (_xmlDebounceTimer != null)
        {
            _xmlDebounceTimer.Stop();
            _xmlDebounceTimer.Dispose();
            _xmlDebounceTimer = null;
        }
    }

    private void XmlWatcher_Changed(object sender, FileSystemEventArgs e)
    {
        if (_xmlDebounceTimer == null) return;

        if (InvokeRequired)
        {
            BeginInvoke(() =>
            {
                _xmlDebounceTimer.Stop();
                _xmlDebounceTimer.Start();
            });
        }
        else
        {
            _xmlDebounceTimer.Stop();
            _xmlDebounceTimer.Start();
        }
    }

    private async void XmlDebounceTimer_Tick(object? sender, EventArgs e)
    {
        _xmlDebounceTimer?.Stop();

        string? error;
        string? newRm = GenesysConfigService.ReadRm(_paths.ConfigPath, out error);

        if (newRm == _lastKnownRm)
            return;

        string oldRm = _lastKnownRm ?? "(пусто)";
        _lastKnownRm = newRm;
        _session.CurrentRm = newRm;

        if (newRm != null)
        {
            Log($"RM изменён вручную: {oldRm} → {newRm}");

            if (_session.ServerAvailable && _session.HasServerAssignment)
            {
                try
                {
                    var ct = _disposeCts?.Token ?? CancellationToken.None;
                    bool ok = await _serverClient.ManualChangeAsync(
                        _session.ComputerName, GetUserFullName(), oldRm, newRm, ct);
                    if (ok)
                    {
                        Log("Сервер уведомлён об изменении RM. Старый RM → PENDING.");
                        _session.CurrentRm = newRm;
                        _session.AssignedRm = newRm;
                        SaveLastAssignedRm(newRm);
                        StartHeartbeat();
                    }
                    else
                    {
                        Log("Уведомление сервера: API manual/change не реализован.");
                    }
                }
                catch
                {
                    Log("Уведомление сервера: ошибка запроса.");
                }
            }
            else if (_session.ServerAvailable && !string.IsNullOrEmpty(newRm))
            {
                _session.CurrentRm = newRm;
                _session.AssignedRm = newRm;
                SaveLastAssignedRm(newRm);
            }
        }

        BeginInvoke(() => RefreshStatus());
    }

    #endregion

    #region Timer

    private void RefreshTimer_Tick(object? sender, EventArgs e)
    {
        bool running = GenesysProcessService.IsRunning();

        if (_session.GenesysIsRunning && !running)
        {
            HandleGenesysExited();
        }
        else if (!_session.GenesysIsRunning && running)
        {
            _session.GenesysIsRunning = true;
            Log("Genesys обнаружен.");
            StartXmlWatcher();
            AttachProcessMonitorExisting();
            RefreshStatus();

            if (!_session.ServerAvailable)
                StartServerPolling();
        }
    }

    #endregion

    #region Close / Cleanup

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (_session.GenesysIsRunning)
        {
            var result = MessageBox.Show(
                this,
                "Genesys всё ещё работает.\n\nЕсли закрыть Launcher, отслеживание RM и heartbeat прекратятся.\n\nЗакрыть Launcher?",
                "Подтверждение",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);

            if (result == DialogResult.No)
            {
                e.Cancel = true;
                return;
            }
        }

        _settings.UserFullName = GetUserFullName();
        LauncherSettingsService.Save(_settings);

        Cleanup();
        base.OnFormClosing(e);
    }

    private void Cleanup()
    {
        _refreshTimer?.Stop();
        _refreshTimer?.Dispose();
        StopHeartbeat();
        StopServerPolling();
        StopXmlWatcher();
        _disposeCts?.Cancel();
        _disposeCts?.Dispose();
        _serverClient?.Dispose();
    }

    #endregion
}
