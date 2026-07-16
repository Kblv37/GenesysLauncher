using System.Diagnostics;
using Avalonia.Threading;
using GenesysLauncher.Avalonia.Models;

namespace GenesysLauncher.Avalonia.Services;

public sealed class LauncherService : IDisposable
{
    private readonly LauncherSessionState _session = new();
    private LauncherSettings _settings;
    private GenesysPaths _paths;
    private RmServerClient _serverClient;
    private CancellationTokenSource? _disposeCts;
    private CancellationTokenSource? _serverPollCts;
    private bool _serverPollRunning;

    private DispatcherTimer? _refreshTimer;
    private DispatcherTimer? _heartbeatTimer;
    private DispatcherTimer? _xmlDebounceTimer;
    private FileSystemWatcher? _xmlWatcher;
    private Process? _genesysProcess;
    private string? _lastKnownRm;
    private bool _isOperating;

    public LauncherSessionState Session => _session;
    public LauncherSettings Settings => _settings;
    public GenesysPaths Paths => _paths;
    public bool IsOperating => _isOperating;

    public event Action<string>? LogMessage;
    public event Action? StatusChanged;
    public event Action<string, string>? ShowError;
    public event Action<string, string>? ShowWarning;

    public LauncherService(LauncherSettings? settings = null)
    {
        _settings = settings ?? LauncherSettingsService.Load();
        _paths = GenesysPathResolver.Resolve(_settings.CustomGenesysFolder);
        _serverClient = new RmServerClient(_settings.ServerAddress);
        _disposeCts = new CancellationTokenSource();
    }

    public void Initialize()
    {
        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _refreshTimer.Tick += RefreshTimer_Tick;
        _refreshTimer.Start();

        Log("Genesys Launcher запущен.");
        _ = InitAsync();
    }

    public string GetUserFullName() => _settings.UserFullName;

    public void SetUserFullName(string name)
    {
        _settings.UserFullName = name;
        LauncherSettingsService.Save(_settings);
    }

    public void SaveSettings(LauncherSettings settings)
    {
        _settings = settings;
        _paths = GenesysPathResolver.Resolve(_settings.CustomGenesysFolder);
        StopServerPolling();
        _serverClient?.Dispose();
        _serverClient = new RmServerClient(_settings.ServerAddress);
        LauncherSettingsService.Save(_settings);
    }

    public async Task RefreshServerStatusAsync()
    {
        Log("Проверка сервера...");

        try
        {
            var ct = _disposeCts?.Token ?? CancellationToken.None;
            bool ok = await _serverClient.CheckHealthAsync(ct);

            if (ok)
            {
                _session.ServerAvailable = true;
                _session.ServerStatusText = "ONLINE";
                Log("Сервер доступен.");

                var status = await _serverClient.GetStatusAsync(ct);
                if (status != null)
                {
                    _session.FreeRmCount = status.Statistics?.Free ?? 0;
                    _session.TotalRmCount = status.Statistics?.Total ?? 0;
                    Log($"RM на сервере: всего {_session.TotalRmCount}, свободно {_session.FreeRmCount}.");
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
                Log("Сервер недоступен.");

                if (_session.GenesysIsRunning)
                    StartServerPolling();
            }
        }
        catch
        {
            _session.ServerAvailable = false;
            _session.ServerStatusText = "OFFLINE";

            if (_session.GenesysIsRunning)
                StartServerPolling();
        }

        StatusChanged?.Invoke();
    }

    #region Init

    private async Task InitAsync()
    {
        _session.ServerStatusText = "CHECKING";
        StatusChanged?.Invoke();

        bool healthy = await _serverClient.CheckHealthAsync(_disposeCts!.Token);

        if (healthy)
        {
            _session.ServerAvailable = true;
            _session.ServerStatusText = "ONLINE";
            Log("Сервер доступен.");

            var status = await _serverClient.GetStatusAsync(_disposeCts.Token);
            if (status != null)
            {
                _session.TotalRmCount = status.Statistics?.Total ?? 0;
                _session.FreeRmCount = status.Statistics?.Free ?? 0;
                Log($"RM на сервере: всего {_session.TotalRmCount}, свободно {_session.FreeRmCount}.");

                var freeRm = RmServerClient.FindFreeRm(status);
                if (freeRm != null)
                    Log($"Доступный RM: {freeRm.Number}.");
            }
        }
        else
        {
            _session.ServerAvailable = false;
            _session.ServerStatusText = "OFFLINE";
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

        StatusChanged?.Invoke();
    }

    private void ReadCurrentRmFromXml()
    {
        if (!_paths.ConfigExists) return;

        string? error;
        string? rm = GenesysConfigService.ReadRm(_paths.ConfigPath, out error);
        _session.CurrentRm = rm;
        _lastKnownRm = rm;
    }

    private void SaveLastAssignedRm(string? rm)
    {
        _settings.LastAssignedRm = rm;
        LauncherSettingsService.Save(_settings);
    }

    #endregion

    #region Launch

    public async Task LaunchAsync()
    {
        if (_isOperating || _session.GenesysIsRunning)
            return;

        _isOperating = true;
        StatusChanged?.Invoke();

        try
        {
            await LaunchGenesysAsync();
        }
        finally
        {
            _isOperating = false;
            StatusChanged?.Invoke();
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
            Log("Genesys уже запущен (процесс обнаружен).");
            _session.GenesysIsRunning = true;
            StartXmlWatcher();
            StatusChanged?.Invoke();
            return;
        }

        string userFullName = _settings.UserFullName;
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

            string? lastRm = _settings.LastAssignedRm;

            if (!string.IsNullOrEmpty(lastRm) && !_session.RmDisabled)
            {
                Log($"Попытка вернуть RM {lastRm}...");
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
                        Log($"Reclaim: предыдущий RM недоступен ({reason}).");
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
        }

        if (_session.ServerAvailable && rmToUse == null)
        {
            Log("Сервер доступен, но RM не получен.");
            ShowWarning?.Invoke("RM не получен",
                "Сервер доступен, но не удалось получить RM.\nОбратитесь к администратору.");
            return;
        }

        if (!_session.ServerAvailable)
            Log("Сервер RM недоступен. Genesys запустится с текущим RM из XML.");

        if (rmToUse != null)
        {
            Log($"Запись RM {rmToUse} в конфиг...");
            if (_paths.ConfigExists)
            {
                string? writeError;
                bool written = GenesysConfigService.WriteRm(_paths.ConfigPath, rmToUse, out writeError);
                if (!written)
                {
                    Log($"Ошибка записи RM в XML: {writeError}");
                    ShowError?.Invoke("Ошибка", $"Не удалось записать RM в конфиг:\n{writeError}");
                    return;
                }

                string? verifyError;
                string? verifyRm = GenesysConfigService.ReadRm(_paths.ConfigPath, out verifyError);
                if (verifyRm != rmToUse)
                {
                    Log($"Проверка не пройдена: ожидался {rmToUse}, получен {verifyRm ?? "(пусто)"}.");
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
            ShowError?.Invoke("Ошибка",
                "RM не задан в конфиге и сервер недоступен.\nЗадайте RM вручную или настройте сервер.");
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
                Log("Genesys не запущен — попытка освободить назначение на сервере...");
                await ReleaseRmAsync(rmToUse!);
            }
            ShowError?.Invoke("Ошибка", startError ?? "Не удалось запустить Genesys.");
        }
    }

    #endregion

    #region Stop / Restart

    public void Stop()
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

    public async Task RestartAsync()
    {
        if (_isOperating)
            return;

        if (!GenesysProcessService.IsRunning())
        {
            Log("Genesys не запущен. Выполняется обычный запуск...");
            await LaunchAsync();
            return;
        }

        _isOperating = true;
        StatusChanged?.Invoke();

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

            string userFullName = _settings.UserFullName;

            _session.GenesysIsRunning = false;
            _session.GenesysWasLaunchedByUs = false;
            _genesysProcess = null;

            if (!string.IsNullOrEmpty(actualRm) && _session.ServerAvailable && _session.HasServerAssignment)
            {
                if (!_session.RmDisabled)
                {
                    Log($"Отправка RM {actualRm} в PENDING (перезапуск)...");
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
                    Log("PENDING RM для данного компьютера не найден.");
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
                ShowWarning?.Invoke("RM не получен",
                    "Сервер доступен, но не удалось получить RM.\nОбратитесь к администратору.");
                return;
            }

            if (!_session.ServerAvailable)
                Log("Сервер RM недоступен. Genesys запустится с текущим RM из XML.");

            if (rmToUse != null)
            {
                Log($"Запись RM {rmToUse} в конфиг...");
                if (_paths.ConfigExists)
                {
                    string? writeError;
                    bool written = GenesysConfigService.WriteRm(_paths.ConfigPath, rmToUse, out writeError);
                    if (!written)
                    {
                        Log($"Ошибка записи RM в XML: {writeError}");
                        ShowError?.Invoke("Ошибка", $"Не удалось записать RM в конфиг:\n{writeError}");
                        return;
                    }

                    string? verifyError;
                    string? verifyRm = GenesysConfigService.ReadRm(_paths.ConfigPath, out verifyError);
                    if (verifyRm != rmToUse)
                    {
                        Log($"Проверка не пройдена: ожидался {rmToUse}, получен {verifyRm ?? "(пусто)"}.");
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
                    Log("Genesys не запущен — попытка освободить назначение на сервере...");
                    await ReleaseRmAsync(rmToUse!);
                }
                ShowError?.Invoke("Ошибка", startError ?? "Не удалось запустить Genesys.");
            }
        }
        finally
        {
            _isOperating = false;
            StatusChanged?.Invoke();
        }
    }

    #endregion

    #region Heartbeat

    private void StartHeartbeat()
    {
        StopHeartbeat();

        if (!_session.ServerAvailable || !_session.HasServerAssignment || string.IsNullOrEmpty(_session.AssignedRm))
            return;

        _heartbeatTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _heartbeatTimer.Tick += HeartbeatTimer_Tick;
        _heartbeatTimer.Start();
        Log("Heartbeat запущен (30 сек).");
    }

    private void StopHeartbeat()
    {
        if (_heartbeatTimer != null)
        {
            _heartbeatTimer.Stop();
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
                _session.ComputerName, _settings.UserFullName, _session.AssignedRm, ct);

            if (response == null)
            {
                _session.ServerAvailable = false;
                _session.ServerStatusText = "OFFLINE";
                StopHeartbeat();
                Log("Сервер недоступен. Переход в режим мониторинга...");
                StartServerPolling();
                StatusChanged?.Invoke();
                return;
            }

            if (response.DisablePending && !_session.RmDisabled)
            {
                _session.RmDisabled = true;
                Log($"Heartbeat: RM {_session.AssignedRm} отключён администратором.");
            }
            else if (!response.DisablePending && _session.RmDisabled)
            {
                _session.RmDisabled = false;
                Log($"Heartbeat: RM {_session.AssignedRm} снова включён.");
            }
        }
        catch
        {
            _session.ServerAvailable = false;
            _session.ServerStatusText = "OFFLINE";
            StopHeartbeat();
            Log("Сервер недоступен. Переход в режим мониторинга...");
            StartServerPolling();
            StatusChanged?.Invoke();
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

            ReadCurrentRmFromXml();
            string? currentRm = _session.CurrentRm;

            if (string.IsNullOrEmpty(currentRm))
            {
                Log("Сервер восстановлен, но RM не задан в конфиге.");
                StatusChanged?.Invoke();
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
                    _session.ComputerName, _settings.UserFullName, "", currentRm, ct);

                if (!registered)
                {
                    Log("Не удалось зарегистрировать RM на сервере. Genesys работает локально.");
                    _session.HasServerAssignment = false;
                    StatusChanged?.Invoke();
                    return;
                }
            }

            _session.AssignedRm = currentRm;
            _session.HasServerAssignment = true;
            _session.RmDisabled = false;
            SaveLastAssignedRm(currentRm);

            StartHeartbeat();

            StatusChanged?.Invoke();
            Log($"Соединение с сервером восстановлено. RM синхронизирован: {currentRm}.");
        }
        catch (Exception ex)
        {
            Log($"Ошибка синхронизации с сервером: {ex.Message}");
            _session.ServerAvailable = false;
            _session.ServerStatusText = "OFFLINE";
            StatusChanged?.Invoke();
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
            bool ok = await _serverClient.ReleaseAsync(_session.ComputerName, _settings.UserFullName, rm, ct);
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
                _session.ComputerName, _settings.UserFullName, rm, reason, ct);
            if (ok)
            {
                Log($"Pending: RM {rm} отправлен в PENDING ({reason}).");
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
            Log("Не удалось подписаться на событие завершения процесса. Мониторинг через таймер.");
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
        }
    }

    private void Process_Exited(object? sender, EventArgs e)
    {
        Dispatcher.UIThread.Post(() => HandleGenesysExited());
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
        StatusChanged?.Invoke();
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

            _xmlDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
            _xmlDebounceTimer.Tick += XmlDebounceTimer_Tick;

            _xmlWatcher.Changed += XmlWatcher_Changed;
            _xmlWatcher.EnableRaisingEvents = true;

            string? error;
            _lastKnownRm = GenesysConfigService.ReadRm(_paths.ConfigPath, out error);

            Log("XML watcher запущен.");
        }
        catch (Exception ex)
        {
            Log($"Не удалось запустить XML watcher: {ex.Message}");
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
            _xmlDebounceTimer = null;
        }
    }

    private void XmlWatcher_Changed(object sender, FileSystemEventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            _xmlDebounceTimer?.Stop();
            _xmlDebounceTimer?.Start();
        });
    }

    private async void XmlDebounceTimer_Tick(object? sender, EventArgs e)
    {
        _xmlDebounceTimer?.Stop();

        string? error;
        string? newRm = GenesysConfigService.ReadRm(_paths.ConfigPath, out error);

        if (newRm == _lastKnownRm)
            return;

        string oldRm = _lastKnownRm ?? "(empty)";
        _lastKnownRm = newRm;
        _session.CurrentRm = newRm;

        if (newRm != null)
        {
            Log($"RM изменён вручную: {oldRm} -> {newRm}");

            if (_session.ServerAvailable && _session.HasServerAssignment)
            {
                try
                {
                    var ct = _disposeCts?.Token ?? CancellationToken.None;
                    bool ok = await _serverClient.ManualChangeAsync(
                        _session.ComputerName, _settings.UserFullName, oldRm, newRm, ct);
                    if (ok)
                    {
                        Log("Сервер уведомлён об изменении RM. Старый RM -> PENDING.");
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

        StatusChanged?.Invoke();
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
            Log("Genesys detected.");
            StartXmlWatcher();
            AttachProcessMonitorExisting();
            StatusChanged?.Invoke();

            if (!_session.ServerAvailable)
                StartServerPolling();
        }
    }

    #endregion

    #region Cleanup

    public void Cleanup()
    {
        _refreshTimer?.Stop();
        _refreshTimer = null;
        StopHeartbeat();
        StopServerPolling();
        StopXmlWatcher();
        _disposeCts?.Cancel();
        _disposeCts?.Dispose();
        _serverClient?.Dispose();
    }

    public void Dispose()
    {
        Cleanup();
    }

    #endregion

    #region Logging

    private void Log(string message)
    {
        string timestamp = DateTime.Now.ToString("HH:mm:ss");
        LogMessage?.Invoke($"[{timestamp}] {message}");
    }

    #endregion
}
