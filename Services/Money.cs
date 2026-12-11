using System.Globalization;

namespace InventoryManager.Services;

public static class Money
{
    private static readonly Dictionary<string, string> Symbols = new(StringComparer.OrdinalIgnoreCase)
    {
        ["USD"] = "$", ["EUR"] = "€", ["GBP"] = "£", ["MYR"] = "RM ", ["SGD"] = "S$",
        ["JPY"] = "¥", ["CNY"] = "CN¥", ["AUD"] = "A$", ["CAD"] = "C$", ["INR"] = "₹"
    };

    public static string Format(decimal amount, string currency)
    {
        var symbol = Symbols.TryGetValue(currency, out var s) ? s : currency + " ";
        return symbol + amount.ToString("N2", CultureInfo.InvariantCulture);
    }
}
