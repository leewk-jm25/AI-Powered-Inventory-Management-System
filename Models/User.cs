using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace InventoryManager.Models;

[Table("user")]
public class User
{
    [Key, Column("user_id")] public int UserId { get; set; }
    [Column("name")] public string Name { get; set; } = "";
    [Column("email")] public string Email { get; set; } = "";
    [Column("password")] public string Password { get; set; } = "";   // stores password in hashed format
    [Column("api_key")] public string? ApiKey { get; set; }
    [Column("role")] public string Role { get; set; } = "User";
}
