using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace InventoryManager.Models;

[Table("movement")]
public class Movement
{
    [Key, Column("movement_id")] public int MovementId { get; set; }
    [Column("date")] public DateTime Date { get; set; }
    [Column("destination")] public string? Destination { get; set; }
    [Column("type")] public string Type { get; set; } = "out";
    [Column("status")] public string Status { get; set; } = "Completed";

    public List<InventoryMovement> Lines { get; set; } = new();
}

[Table("inventory_movement")]
public class InventoryMovement
{
    [Column("items_id")] public int ItemsId { get; set; }
    [Column("movement_id")] public int MovementId { get; set; }
    [Column("quantity")] public int Quantity { get; set; }

    public InventoryItem? Item { get; set; }
    public Movement? Movement { get; set; }
}
