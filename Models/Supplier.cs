using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace InventoryManager.Models;

[Table("supplier")]
public class Supplier
{
    [Key, Column("supplier_id")] public int SupplierId { get; set; }

    [Column("name"), Required(ErrorMessage = "Enter the supplier's name."), StringLength(120)]
    public string Name { get; set; } = "";

    [Column("email"), Required(ErrorMessage = "Enter an email."), EmailAddress(ErrorMessage = "Enter a valid email.")]
    public string Email { get; set; } = "";

    [Column("phone")] public string Phone { get; set; } = "";

    [Column("country"), Required(ErrorMessage = "Enter a country.")]
    public string Country { get; set; } = "";

    [Column("address")] public string Address { get; set; } = "";

    [Column("lead_time"), Range(0, 365, ErrorMessage = "Lead time must be between 0 and 365 days.")]
    public int LeadTime { get; set; }   // Unit in days
}
