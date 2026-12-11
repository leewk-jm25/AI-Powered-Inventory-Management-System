using System.Text.Json;

namespace InventoryManager.Services;

public class AppSettings
{
    public string SourceAddress { get; set; } = "";
    public string City { get; set; } = "";
    public string Country { get; set; } = "";
    public string Currency { get; set; } = "MYR";
    public bool EmailNotifications { get; set; } = false;
    public double LowStockMultiplier { get; set; } = 1.0;
    public bool AutoSku { get; set; } = true;
}

public class SettingsService
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private readonly string _path;
    private readonly object _lock = new();

    public SettingsService(IWebHostEnvironment env)
    {
        _path = Path.Combine(env.ContentRootPath, "settings.json");
        if (!File.Exists(_path)) Save(new AppSettings());
    }

    public AppSettings Get()
    {
        lock (_lock)
        {
            try
            {
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_path)) ?? new AppSettings();
            }
            catch
            {
                return new AppSettings();
            }
        }
    }

    public void Save(AppSettings settings)
    {
        lock (_lock)
        {
            File.WriteAllText(_path, JsonSerializer.Serialize(settings, Json));
        }
    }
}
