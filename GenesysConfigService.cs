using System.Xml.Linq;

namespace GenesysLauncher;

public static class GenesysConfigService
{
    public static string? ReadRm(string configPath, out string? error)
    {
        error = null;

        try
        {
            if (!File.Exists(configPath))
            {
                error = "Файл конфигурации не найден.";
                return null;
            }

            var doc = XDocument.Load(configPath);
            var user = doc.Root?
                .Element("sip-endpoint")
                ?.Element("user");

            if (user == null)
            {
                error = "Элемент user не найден в конфигурации.";
                return null;
            }

            var name = user.Attribute("name")?.Value;

            if (string.IsNullOrWhiteSpace(name))
            {
                error = "Атрибут name отсутствует или пуст.";
                return null;
            }

            return name;
        }
        catch (System.IO.FileNotFoundException)
        {
            error = "Файл конфигурации не найден.";
            return null;
        }
        catch (System.IO.IOException ex)
        {
            error = $"Ошибка чтения файла: {ex.Message}";
            return null;
        }
        catch (System.UnauthorizedAccessException)
        {
            error = "Нет прав на чтение файла конфигурации.";
            return null;
        }
        catch (System.Xml.XmlException ex)
        {
            error = $"XML повреждён: {ex.Message}";
            return null;
        }
        catch (Exception ex)
        {
            error = $"Неожиданная ошибка: {ex.Message}";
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
                error = "Файл конфигурации не найден.";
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
                error = "Элемент user не найден в конфигурации.";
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
            error = $"Ошибка очистки RM: {ex.Message}";
            return false;
        }
    }

    public static bool WriteRm(string configPath, string rmNumber, out string? error)
    {
        error = null;

        if (string.IsNullOrWhiteSpace(rmNumber))
        {
            error = "RM не может быть пустым.";
            return false;
        }

        if (rmNumber.Length > 30)
        {
            error = "RM не может быть длиннее 30 символов.";
            return false;
        }

        foreach (char c in rmNumber)
        {
            if (!char.IsDigit(c))
            {
                error = "RM должен содержать только цифры.";
                return false;
            }
        }

        try
        {
            if (!File.Exists(configPath))
            {
                error = "Файл конфигурации не найден.";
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
                error = "Элемент user не найден в конфигурации.";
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
                error = $"Верификация не пройдена. Ожидалось {rmNumber}, получено {verifyRm ?? "(пусто)"}. {verifyError}";
                return false;
            }

            return true;
        }
        catch (System.IO.IOException ex)
        {
            error = $"Ошибка записи файла: {ex.Message}";
            return false;
        }
        catch (System.UnauthorizedAccessException)
        {
            error = "Нет прав на запись файла конфигурации.";
            return false;
        }
        catch (System.Xml.XmlException ex)
        {
            error = $"XML повреждён: {ex.Message}";
            return false;
        }
        catch (Exception ex)
        {
            error = $"Неожиданная ошибка: {ex.Message}";
            return false;
        }
    }
}
