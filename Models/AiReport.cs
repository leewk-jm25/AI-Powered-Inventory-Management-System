namespace InventoryManager.Models;

public class AiNote
{
    public string Title { get; set; } = "";
    public string Detail { get; set; } = "";
}

public class AiRestock
{
    public string Sku { get; set; } = "";
    public string Item { get; set; } = "";
    public int SupplierId { get; set; }
    public string SupplierName { get; set; } = "";
    public int SuggestedQuantity { get; set; }
    public string Urgency { get; set; } = "soon";
    public string Reason { get; set; } = "";
    public decimal EstimatedCost { get; set; }
}

public class AiReport
{
    public string Headline { get; set; } = "";
    public string Summary { get; set; } = "";
    public List<AiNote> Insights { get; set; } = new();
    public List<AiNote> Risks { get; set; } = new();
    public List<AiRestock> Restock { get; set; } = new();
    public List<AiNote> Anomalies { get; set; } = new();
    public DateTime GeneratedAt { get; set; }
}
