using System.Diagnostics;
using System.Runtime.InteropServices;

namespace GenesysLauncher.Avalonia.Services;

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
            error = "Genesys is already running.";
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
                var hideThread = new Thread(() => HideGenesysWindow(process));
                hideThread.IsBackground = true;
                hideThread.Start();
            }

            return process;
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            error = $"Failed to start Genesys: {ex.Message}";
            return null;
        }
        catch (System.InvalidOperationException ex)
        {
            error = $"Start error: {ex.Message}";
            return null;
        }
        catch (Exception ex)
        {
            error = $"Unexpected error: {ex.Message}";
            return null;
        }
    }

    private static void HideGenesysWindow(Process process)
    {
        try
        {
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
