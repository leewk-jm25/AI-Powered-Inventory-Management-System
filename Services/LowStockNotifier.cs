using System.Net;
using System.Net.Mail;
using InventoryManager.Models;

namespace InventoryManager.Services;

// Sends low-stock emails through the SMTP
public class LowStockNotifier
{
    private readonly IConfiguration _config;
    private readonly SettingsService _settings;
    private readonly ILogger<LowStockNotifier> _log;

    public LowStockNotifier(IConfiguration config, SettingsService settings, ILogger<LowStockNotifier> log)
    {
        _config = config;
        _settings = settings;
        _log = log;
    }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_config["Smtp:Host"]) && !string.IsNullOrWhiteSpace(_config["Smtp:From"]);

    public async Task<string?> SendAsync(string to, string subject, string body)
    {
        if (!IsConfigured) return "SMTP isn't set up yet. Fill in the Smtp section of appsettings.json.";
        try
        {
            var port = int.TryParse(_config["Smtp:Port"], out var p) ? p : 587;
            using var message = new MailMessage(_config["Smtp:From"]!, to, subject, body);
            using var client = new SmtpClient(_config["Smtp:Host"], port) { EnableSsl = true };
            var user = _config["Smtp:User"];
            if (!string.IsNullOrWhiteSpace(user))
                client.Credentials = new NetworkCredential(user, _config["Smtp:Password"]);
            await client.SendMailAsync(message);
            return null;
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Could not send email to {To}", to);
            return ex.Message;
        }
    }

    public void NotifyIfWorse(InventoryItem item, StockLevel before, string? to)
    {
        var s = _settings.Get();
        if (!s.EmailNotifications || string.IsNullOrWhiteSpace(to) || !IsConfigured) return;

        var after = StockStatus.Of(item, s.LowStockMultiplier);
        if (after == StockLevel.InStock || after <= before) return;

        var label = after == StockLevel.Critical ? "Critical" : "Low";
        var subject = $"{label} stock: {item.Name}";
        var body = $"{item.Name} ({item.Sku}) is now at {item.Quantity} units. The minimum is {item.MinQuantity} units.\n\n" +
                   "Consider restocking this item.";
        _ = SendAsync(to!, subject, body);
    }
}
