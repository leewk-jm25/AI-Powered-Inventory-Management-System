using System.ComponentModel.DataAnnotations;

namespace InventoryManager.Models;

public class LoginViewModel
{
    [Required(ErrorMessage = "Enter your email."), EmailAddress(ErrorMessage = "Enter a valid email.")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Enter your password.")]
    public string Password { get; set; } = "";

    public bool RememberMe { get; set; }
}

public class RegisterViewModel
{
    [Required(ErrorMessage = "Enter your name."), StringLength(80)]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Enter your email."), EmailAddress(ErrorMessage = "Enter a valid email.")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Choose a password."), MinLength(6, ErrorMessage = "Use at least 6 characters.")]
    public string Password { get; set; } = "";

    [Required(ErrorMessage = "Confirm your password."), Compare(nameof(Password), ErrorMessage = "Passwords don't match.")]
    public string ConfirmPassword { get; set; } = "";
}

public class InventoryIndexViewModel
{
    public List<InventoryItem> Items { get; set; } = new();
    public List<Category> Categories { get; set; } = new();
    public string? Q { get; set; }
    public int? CategoryId { get; set; }
    public string Currency { get; set; } = "MYR";
    public double Multiplier { get; set; } = 1.0;

    public int TotalItems { get; set; }
    public decimal TotalValue { get; set; }
    public int LowCount { get; set; }
    public int CriticalCount { get; set; }

    public Dictionary<int, int> MovementCounts { get; set; } = new();

    public bool Ai { get; set; }
    public bool AiAvailable { get; set; }
    public string? AiSql { get; set; }
    public string? AiExplanation { get; set; }
    public string? AiError { get; set; }
}
