namespace GenesysLauncher.Avalonia.Services;

public static class EnvLoader
{
    private static readonly string EnvPath =
        Path.Combine(AppContext.BaseDirectory, ".env");

    public static Dictionary<string, string> Load()
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            if (!File.Exists(EnvPath))
                return result;

            foreach (string rawLine in File.ReadLines(EnvPath))
            {
                string line = rawLine.Trim();

                if (string.IsNullOrEmpty(line))
                    continue;

                if (line.StartsWith('#'))
                    continue;

                int eq = line.IndexOf('=');
                if (eq <= 0)
                    continue;

                string key = line[..eq].Trim();
                string value = line[(eq + 1)..].Trim();

                if (key.Length == 0)
                    continue;

                if (value.Length >= 2 &&
                    value.StartsWith('"') && value.EndsWith('"'))
                    value = value[1..^1];

                result[key] = value;
            }
        }
        catch
        {
        }

        return result;
    }
}
