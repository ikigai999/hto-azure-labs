using System.Text.Json;
using System.Text.RegularExpressions;
namespace PhoneBookApp.Services;

public class StorageSettings
{
    public string ConnectionString { get; set; } = "";
    public string TableName { get; set; } = "PhoneBookContacts";
    public string ContainerName { get; set; } = "phonebook-photos";
    public static StorageSettings Load()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "appsettings.local.json");
        StorageSettings settings;
        try { settings = File.Exists(path) ? JsonSerializer.Deserialize<StorageSettings>(File.ReadAllText(path)) ?? new() : new(); }
        catch { throw new ArgumentException("Не вдалося прочитати appsettings.local.json. Перевірте формат JSON."); }
        settings.ConnectionString = Environment.GetEnvironmentVariable("AZURE_STORAGE_CONNECTION_STRING")?.Trim() is { Length: > 0 } value
            ? value : (settings.ConnectionString ?? "").Trim();
        if (settings.ConnectionString.Length == 0)
            throw new ArgumentException("Підключення Azure не налаштовано. Задайте AZURE_STORAGE_CONNECTION_STRING або ConnectionString у appsettings.local.json та натисніть «Оновити список».");
        if (!Regex.IsMatch(settings.TableName ?? "", "^[A-Za-z][A-Za-z0-9]{2,62}$")
            || !Regex.IsMatch(settings.ContainerName ?? "", "^[a-z0-9](?:[a-z0-9]|-(?!-)){1,61}[a-z0-9]$"))
            throw new ArgumentException("Перевірте назви таблиці та контейнера в конфігурації.");
        return settings;
    }
}
