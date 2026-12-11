using InventoryManager.Models;

namespace InventoryManager.Services;

public enum StockLevel { InStock, Low, Critical }

public static class StockStatus
{
    public static StockLevel Of(InventoryItem i, double multiplier)
    {
        if (i.Quantity <= 0) return StockLevel.Critical;
        if (i.MinQuantity > 0 && i.Quantity <= i.MinQuantity * 0.25) return StockLevel.Critical;
        if (i.Quantity < i.MinQuantity * multiplier) return StockLevel.Low;
        return StockLevel.InStock;
    }

    public static int Percent(InventoryItem i) =>
        i.MinQuantity <= 0 ? 100 : Math.Min(100, (int)Math.Round(100.0 * i.Quantity / i.MinQuantity));

    public static int AlertCount(IEnumerable<InventoryItem> items, double multiplier) =>
        items.Count(i => Of(i, multiplier) != StockLevel.InStock);
}
