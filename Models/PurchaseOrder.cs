using System.Text.Json.Serialization;

namespace InventoryManager.Models;

public class PurchaseOrderLine
{
    public int ItemsId { get; set; }
    public string Sku { get; set; } = "";
    public string Name { get; set; } = "";
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}

public class PurchaseOrder
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string PoNumber { get; set; } = "";
    public int SupplierId { get; set; }
    public string SupplierName { get; set; } = "";
    public string SupplierEmail { get; set; } = "";
    public string SupplierPhone { get; set; } = "";
    public string SupplierCountry { get; set; } = "";
    public string SupplierAddress { get; set; } = "";
    public DateTime? ExpectedDelivery { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
    public string Currency { get; set; } = "MYR";
    public string ShipToAddress { get; set; } = "";
    public string ShipToPlace { get; set; } = "";
    public List<PurchaseOrderLine> Lines { get; set; } = new();

    [JsonIgnore] public decimal Total => Lines.Sum(l => l.UnitPrice * l.Quantity);
    [JsonIgnore] public int Units => Lines.Sum(l => l.Quantity);
}
