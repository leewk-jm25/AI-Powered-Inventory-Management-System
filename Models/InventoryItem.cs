using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace InventoryManager.Models;

[Table("inventory")]
public class InventoryItem
{
    [Key, Column("items_id")] public int ItemsId { get; set; }

    [Column("sku")] public string? Sku { get; set; }

    [Column("name"), Required(ErrorMessage = "Enter a name."), StringLength(120)]
    public string Name { get; set; } = "";

    [Column("category_id"), Range(1, int.MaxValue, ErrorMessage = "Choose a category.")]
    public int CategoryId { get; set; }

    [Column("quantity"), Range(0, int.MaxValue, ErrorMessage = "Quantity can't be negative.")]
    public int Quantity { get; set; }

    [Column("min_quantity"), Range(0, int.MaxValue, ErrorMessage = "Minimum can't be negative.")]
    public int MinQuantity { get; set; }

    [Column("price"), Range(0, 100000000, ErrorMessage = "Price can't be negative.")]
    public decimal Price { get; set; }

    [Column("barcode")] public string? Barcode { get; set; }

    [Column("supplier_id"), Range(1, int.MaxValue, ErrorMessage = "Choose a supplier.")]
    public int SupplierId { get; set; }

    public Category? Category { get; set; }
    public Supplier? Supplier { get; set; }
    public List<InventoryMovement> Movements { get; set; } = new();
}
