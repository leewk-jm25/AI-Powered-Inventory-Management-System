using InventoryManager.Services;

namespace InventoryManager.Models;

public class LineInput
{
    public int ItemId { get; set; }
    public int Quantity { get; set; } = 1;
}

public class DistributionIndexVm
{
    public List<Movement> Items { get; set; } = new();
    public string? Status { get; set; }
    public int Total { get; set; }
    public int Pending { get; set; }
    public int Completed { get; set; }
    public int Cancelled { get; set; }
    public int Returned { get; set; }
    public string SourceAddress { get; set; } = "";
}

public class ImportExportVm
{
    public string Mode { get; set; } = "import";
    public string? Code { get; set; }
    public List<Movement> Recent { get; set; } = new();
    public int RecordedCount { get; set; }
    public List<string> SampleBarcodes { get; set; } = new();
}

public class SuppliersIndexVm
{
    public List<Supplier> Items { get; set; } = new();
    public string? Q { get; set; }
    public string? Country { get; set; }
    public List<string> Countries { get; set; } = new();
    public int Total { get; set; }
    public int CountryCount { get; set; }
    public double AvgLeadTime { get; set; }
    public Dictionary<int, int> ItemCounts { get; set; } = new();
}

public class PoRow
{
    public int ItemId { get; set; }
    public string Sku { get; set; } = "";
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public int Stock { get; set; }
    public decimal UnitPrice { get; set; }
    public bool Selected { get; set; }
    public int Quantity { get; set; } = 1;
    public bool BelowMin { get; set; }
    public bool Orphan { get; set; }
}

public class PurchaseOrderVm
{
    public List<Supplier> Suppliers { get; set; } = new();
    public Supplier? Supplier { get; set; }
    public List<PoRow> Rows { get; set; } = new();
    public string PoNumber { get; set; } = "";
    public DateTime Expected { get; set; }
    public string Currency { get; set; } = "MYR";
    public PurchaseOrder? Editing { get; set; }
    public bool IsEditing => Editing != null;
    public List<PurchaseOrder> History { get; set; } = new();
}

public class AlertsVm
{
    public List<InventoryItem> Critical { get; set; } = new();
    public List<InventoryItem> Low { get; set; } = new();
}

public class AnalyticsVm
{
    public int HealthPercent { get; set; }
    public int AttentionCount { get; set; }
    public int PendingMoves { get; set; }
    public string Summary { get; set; } = "";
    public string RestockText { get; set; } = "";
    public string CapitalText { get; set; } = "";
    public string ActionText { get; set; } = "";
    public string Currency { get; set; } = "MYR";
    public decimal TotalValue { get; set; }
    public int TotalUnits { get; set; }
    public int UniqueProducts { get; set; }

    public List<ChartPoint> UnitsByCategory { get; set; } = new();
    public List<ChartPoint> ValueByCategory { get; set; } = new();
    public List<ChartPoint> TopByValue { get; set; } = new();
    public int InStockCount { get; set; }
    public int LowCount { get; set; }
    public int CriticalCount { get; set; }
    public List<string> DayLabels { get; set; } = new();
    public List<double> DaysIn { get; set; } = new();
    public List<double> DaysOut { get; set; } = new();

    public bool AiAvailable { get; set; }
    public AiReport? Ai { get; set; }
    public bool AiFresh { get; set; }
}

public class SettingsVm
{
    public string Section { get; set; } = "profile";
    public AppSettings S { get; set; } = new();
    public User Profile { get; set; } = new();
    public bool SmtpConfigured { get; set; }
    public List<User> Staff { get; set; } = new();
    public List<CategoryRow> Categories { get; set; } = new();
}

public class CategoryRow
{
    public Category Category { get; set; } = new();
    public int ItemCount { get; set; }
    public bool IsDefault { get; set; }
}
