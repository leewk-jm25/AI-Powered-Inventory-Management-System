using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace InventoryManager.Models;

[Table("category")]
public class Category
{
    // Default category
    public const string DefaultName = "Uncategorized";

    [Key, Column("category_id")] public int CategoryId { get; set; }
    [Column("name")] public string Name { get; set; } = "";
}
