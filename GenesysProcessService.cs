using System.Diagnostics;
using System.Runtime.InteropServices;

namespace GenesysLauncher;

public static class GenesysProcessService
{
    private const int SW_MINIMIZE = 6;

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    public static bool IsRunning()
    {
        try
        {
            var processes = Process.GetProcessesByName("GenesysSIPPhone");
            return processes.Length > 0;
        }
        catch
        {
            return false;
        }
    }

    public static bool Stop()
    {
        try
        {
            var processes = Process.GetProcessesByName("GenesysSIPPhone");
            foreach (var p in processes)
            {
                try
                {
                    p.Kill();
                    p.WaitForExit(2000);
                }
                catch { }
            }
            return processes.Length > 0;
        }
        catch
        {
            return false;
        }
    }

    public static Process? Start(string executablePath, out string? error)
    {
        error = null;

        if (IsRunning())
        {
            error = "Genesys уже запущен.";
            return null;
        }

        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = executablePath,
                Arguments = "-config genesys",
                WorkingDirectory = Path.GetDirectoryName(executablePath) ?? string.Empty,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            var process = Process.Start(startInfo);

            if (process != null)
            {
                // Ждём появления окна и сворачиваем его
                var hideThread = new Thread(() => HideGenesysWindow(process));
                hideThread.IsBackground = true;
                hideThread.Start();
            }

            return process;
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            error = $"Не удалось запустить Genesys: {ex.Message}";
            return null;
        }
        catch (System.InvalidOperationException ex)
        {
            error = $"Ошибка запуска: {ex.Message}";
            return null;
        }
        catch (Exception ex)
        {
            error = $"Неожиданная ошибка при запуске: {ex.Message}";
            return null;
        }
    }

    private static void HideGenesysWindow(Process process)
    {
        try
        {
            // Ждём пока процесс создаст окно (до 5 сек)
            for (int i = 0; i < 50; i++)
            {
                Thread.Sleep(100);

                try
                {
                    process.Refresh();
                    IntPtr handle = process.MainWindowHandle;

                    if (handle != IntPtr.Zero)
                    {
                        ShowWindow(handle, SW_MINIMIZE);
                        return;
                    }
                }
                catch
                {
                    return;
                }
            }
        }
        catch { }
    }
}
