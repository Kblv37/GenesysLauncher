using Avalonia.Media;

namespace GenesysLauncher.Avalonia.Models;

public sealed class LogEntry
{
    private static readonly IBrush InfoBrush = new SolidColorBrush(Color.Parse("#2563EB"));
    private static readonly IBrush SuccessBrush = new SolidColorBrush(Color.Parse("#16A34A"));
    private static readonly IBrush WarningBrush = new SolidColorBrush(Color.Parse("#D97706"));
    private static readonly IBrush ErrorBrush = new SolidColorBrush(Color.Parse("#DC2626"));
    private static readonly IBrush WhiteBrush = new SolidColorBrush(Colors.White);

    public string Time { get; set; } = "";
    public string Level { get; set; } = "INFO";
    public string Text { get; set; } = "";

    public IBrush LevelBrush => Level switch
    {
        "ERROR" => ErrorBrush,
        "WARNING" => WarningBrush,
        "SUCCESS" => SuccessBrush,
        _ => InfoBrush
    };

    public IBrush LevelForeground => WhiteBrush;

    public static LogEntry Parse(string message)
    {
        string time = "";
        string text = message;

        if (message.Length > 0 && message[0] == '[')
        {
            int close = message.IndexOf(']');
            if (close > 0)
            {
                time = message[1..close];
                text = message[(close + 1)..].TrimStart();
            }
        }

        return new LogEntry
        {
            Time = time,
            Level = DetectLevel(text),
            Text = text
        };
    }

    private static string DetectLevel(string text)
    {
        if (text.Contains("Error", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("failed", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("corrupted", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("cancelled", StringComparison.OrdinalIgnoreCase))
            return "ERROR";

        if (text.Contains("unavailable", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("not found", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("not obtained", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("not set", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("not implemented", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("not running", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("switching to monitoring", StringComparison.OrdinalIgnoreCase))
            return "WARNING";

        if (text.Contains("assigned", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("returned", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("released", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("restored", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("verified", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("synchronized", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("stopped", StringComparison.OrdinalIgnoreCase))
            return "SUCCESS";

        return "INFO";
    }
}
