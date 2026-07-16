using System.Xml.Linq;

namespace GenesysLauncher.Avalonia.Services;

public static class GenesysConfigService
{
    public static string? ReadRm(string configPath, out string? error)
    {
        error = null;

        try
        {
            if (!File.Exists(configPath))
            {
                error = "Config file not found.";
                return null;
            }

            var doc = XDocument.Load(configPath);
            var user = doc.Root?
                .Element("sip-endpoint")
                ?.Element("user");

            if (user == null)
            {
                error = "Element user not found in config.";
                return null;
            }

            var name = user.Attribute("name")?.Value;

            if (string.IsNullOrWhiteSpace(name))
            {
                error = "Attribute name is missing or empty.";
                return null;
            }

            return name;
        }
        catch (System.IO.FileNotFoundException)
        {
            error = "Config file not found.";
            return null;
        }
        catch (System.IO.IOException ex)
        {
            error = $"Read error: {ex.Message}";
            return null;
        }
        catch (System.UnauthorizedAccessException)
        {
            error = "No permission to read config file.";
            return null;
        }
        catch (System.Xml.XmlException ex)
        {
            error = $"XML corrupted: {ex.Message}";
            return null;
        }
        catch (Exception ex)
        {
            error = $"Unexpected error: {ex.Message}";
            return null;
        }
    }

    public static bool ClearRm(string configPath, out string? error)
    {
        error = null;

        try
        {
            if (!File.Exists(configPath))
            {
                error = "Config file not found.";
                return false;
            }

            string backupPath = configPath + ".backup";
            if (!File.Exists(backupPath))
            {
                File.Copy(configPath, backupPath, false);
            }

            var doc = XDocument.Load(configPath);
            var user = doc.Root?
                .Element("sip-endpoint")
                ?.Element("user");

            if (user == null)
            {
                error = "Element user not found in config.";
                return false;
            }

            var nameAttr = user.Attribute("name");
            if (nameAttr == null)
            {
                nameAttr = new XAttribute("name", "");
                user.Add(nameAttr);
            }
            else
            {
                nameAttr.Value = "";
            }

            doc.Save(configPath);
            return true;
        }
        catch (Exception ex)
        {
            error = $"Clear error: {ex.Message}";
            return false;
        }
    }

    public static bool WriteRm(string configPath, string rmNumber, out string? error)
    {
        error = null;

        if (string.IsNullOrWhiteSpace(rmNumber))
        {
            error = "RM cannot be empty.";
            return false;
        }

        if (rmNumber.Length > 30)
        {
            error = "RM cannot be longer than 30 characters.";
            return false;
        }

        foreach (char c in rmNumber)
        {
            if (!char.IsDigit(c))
            {
                error = "RM must contain only digits.";
                return false;
            }
        }

        try
        {
            if (!File.Exists(configPath))
            {
                error = "Config file not found.";
                return false;
            }

            string backupPath = configPath + ".backup";
            if (!File.Exists(backupPath))
            {
                File.Copy(configPath, backupPath, false);
            }

            var doc = XDocument.Load(configPath);
            var user = doc.Root?
                .Element("sip-endpoint")
                ?.Element("user");

            if (user == null)
            {
                error = "Element user not found in config.";
                return false;
            }

            var nameAttr = user.Attribute("name");
            if (nameAttr == null)
            {
                nameAttr = new XAttribute("name", rmNumber);
                user.Add(nameAttr);
            }
            else
            {
                nameAttr.Value = rmNumber;
            }

            doc.Save(configPath);

            string? verifyError;
            string? verifyRm = ReadRm(configPath, out verifyError);

            if (verifyRm != rmNumber)
            {
                error = $"Verification failed. Expected {rmNumber}, got {verifyRm ?? "(empty)"}. {verifyError}";
                return false;
            }

            return true;
        }
        catch (System.IO.IOException ex)
        {
            error = $"Write error: {ex.Message}";
            return false;
        }
        catch (System.UnauthorizedAccessException)
        {
            error = "No permission to write config file.";
            return false;
        }
        catch (System.Xml.XmlException ex)
        {
            error = $"XML corrupted: {ex.Message}";
            return false;
        }
        catch (Exception ex)
        {
            error = $"Unexpected error: {ex.Message}";
            return false;
        }
    }
}
