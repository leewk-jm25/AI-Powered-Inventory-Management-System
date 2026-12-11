using System.Security.Claims;
using InventoryManager.Data;
using InventoryManager.Models;
using InventoryManager.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InventoryManager.Controllers;

[Authorize]
public class SettingsController : Controller
{
    private static readonly string[] Sections = { "profile", "inventory", "categories", "location", "notifications", "staff", "security" };
    private static readonly string[] Currencies = { "USD", "EUR", "GBP", "MYR", "SGD", "JPY", "CNY", "AUD", "CAD", "INR" };
    private static readonly double[] Multipliers = { 1.0, 1.25, 1.5, 2.0 };

    private readonly AppDbContext _db;
    private readonly SettingsService _settings;
    private readonly IPasswordHasher<User> _hasher;
    private readonly LowStockNotifier _notifier;

    public SettingsController(AppDbContext db, SettingsService settings, IPasswordHasher<User> hasher, LowStockNotifier notifier)
    {
        _db = db;
        _settings = settings;
        _hasher = hasher;
        _notifier = notifier;
    }

    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<IActionResult> Index(string? section)
    {
        section = Sections.Contains(section ?? "") ? section! : "profile";
        ViewBag.Currencies = Currencies;
        ViewBag.Multipliers = Multipliers;
        return View(new SettingsVm
        {
            Section = section,
            S = _settings.Get(),
            Profile = (await _db.Users.FindAsync(UserId))!,
            SmtpConfigured = _notifier.IsConfigured,
            Staff = await _db.Users.Where(u => u.Role == RoleAccessFilter.WarehouseRole).OrderBy(u => u.Name).ToListAsync(),
            Categories = await LoadCategoryRows()
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveProfile(string? name, string? email)
    {
        name = name?.Trim() ?? "";
        email = email?.Trim().ToLowerInvariant() ?? "";
        if (name.Length == 0 || !email.Contains('@') || email.Length < 3)
            return Back("profile", error: "Enter your name and a valid email.");

        var user = (await _db.Users.FindAsync(UserId))!;
        if (await _db.Users.AnyAsync(u => u.Email == email && u.UserId != user.UserId))
            return Back("profile", error: "Another account already uses that email.");

        user.Name = name;
        user.Email = email;
        await _db.SaveChangesAsync();

        // Refresh the sign-in cookie after updating profile.
        var auth = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new(ClaimTypes.Name, user.Name),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role)
        };
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)),
            auth.Properties ?? new AuthenticationProperties());
        return Back("profile", "Profile saved.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult SaveInventory(string? currency, string? lowStockMultiplier, bool autoSku)
    {
        double.TryParse(lowStockMultiplier, System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var multiplier);
        if (!Currencies.Contains(currency ?? "") || !Multipliers.Contains(multiplier))
            return Back("inventory", error: "Choose a currency and threshold from the lists.");
        var s = _settings.Get();
        s.Currency = currency!;
        s.LowStockMultiplier = multiplier;
        s.AutoSku = autoSku;
        _settings.Save(s);
        return Back("inventory", "Inventory settings saved.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult SaveLocation(string? sourceAddress, string? city, string? country)
    {
        var s = _settings.Get();
        s.SourceAddress = sourceAddress?.Trim() ?? "";
        s.City = city?.Trim() ?? "";
        s.Country = country?.Trim() ?? "";
        _settings.Save(s);
        return Back("location", "Location saved.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult SaveNotifications(bool emailNotifications)
    {
        var s = _settings.Get();
        s.EmailNotifications = emailNotifications;
        _settings.Save(s);
        return Back("notifications", emailNotifications ? "Low stock emails are on." : "Low stock emails are off.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> TestEmail()
    {
        var to = User.FindFirstValue(ClaimTypes.Email)!;
        var error = await _notifier.SendAsync(to, "Inventory Manager test email", "Low stock emails are working.");
        return error == null
            ? Back("notifications", $"Test email sent to {to}.")
            : Back("notifications", error: $"Could not send the test email: {error}");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddCategory(string? name)
    {
        name = name?.Trim() ?? "";
        var problem = await CheckCategoryName(name, null);
        if (problem != null) return Back("categories", error: problem);

        _db.Categories.Add(new Category { Name = name });
        await _db.SaveChangesAsync();
        return Back("categories", $"Category \"{name}\" added.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RenameCategory(int id, string? name)
    {
        var category = await _db.Categories.FindAsync(id);
        if (category == null) return Back("categories", error: "That category no longer exists.");
        if (IsDefaultCategory(category)) return Back("categories", error: $"{Category.DefaultName} is the default category and can't be renamed.");

        name = name?.Trim() ?? "";
        var problem = await CheckCategoryName(name, id);
        if (problem != null) return Back("categories", error: problem);

        var old = category.Name;
        category.Name = name;
        await _db.SaveChangesAsync();
        return Back("categories", $"\"{old}\" renamed to \"{name}\".");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteCategory(int id)
    {
        var category = await _db.Categories.FindAsync(id);
        if (category == null) return Back("categories", error: "That category no longer exists.");
        if (IsDefaultCategory(category)) return Back("categories", error: $"{Category.DefaultName} is the default category and can't be deleted.");

        var fallback = await EnsureDefaultCategory();

        // Items in the deleted category fall into Uncategorized.
        var items = await _db.Inventory.Where(i => i.CategoryId == id).ToListAsync();
        foreach (var item in items) item.CategoryId = fallback.CategoryId;
        _db.Categories.Remove(category);
        await _db.SaveChangesAsync();

        return Back("categories", items.Count == 0
            ? $"\"{category.Name}\" deleted."
            : $"\"{category.Name}\" deleted. {items.Count} {(items.Count == 1 ? "item was" : "items were")} moved to {Category.DefaultName}.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddStaff(string? name, string? email, string? password)
    {
        name = name?.Trim() ?? "";
        email = email?.Trim().ToLowerInvariant() ?? "";
        if (name.Length == 0) return Back("staff", error: "Enter the staff member's name.");
        if (!email.Contains('@') || email.Length < 3) return Back("staff", error: "Enter a valid email address.");
        if ((password ?? "").Length < 6) return Back("staff", error: "Use at least 6 characters for the password.");
        if (await _db.Users.AnyAsync(u => u.Email == email)) return Back("staff", error: "An account with that email already exists.");

        var user = new User { Name = name, Email = email, Role = RoleAccessFilter.WarehouseRole };
        user.Password = _hasher.HashPassword(user, password!);
        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        return Back("staff", $"{name} can now sign in as warehouse staff.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetStaffPassword(int id, string? newPassword)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.UserId == id && u.Role == RoleAccessFilter.WarehouseRole);
        if (user == null) return Back("staff", error: "That staff account no longer exists.");
        if ((newPassword ?? "").Length < 6) return Back("staff", error: "Use at least 6 characters for the new password.");

        user.Password = _hasher.HashPassword(user, newPassword!);
        await _db.SaveChangesAsync();
        return Back("staff", $"Password updated for {user.Name}.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteStaff(int id)
    {
        // Only warehouse staff accounts can be removed.
        var user = await _db.Users.FirstOrDefaultAsync(u => u.UserId == id && u.Role == RoleAccessFilter.WarehouseRole);
        if (user == null) return Back("staff", error: "That staff account no longer exists.");

        _db.Users.Remove(user);
        await _db.SaveChangesAsync();
        return Back("staff", $"{user.Name} was deleted.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(string? current, string? newPassword, string? confirm)
    {
        var user = (await _db.Users.FindAsync(UserId))!;
        if (_hasher.VerifyHashedPassword(user, user.Password, current ?? "") == PasswordVerificationResult.Failed)
            return Back("security", error: "Your current password is incorrect.");
        if ((newPassword ?? "").Length < 6)
            return Back("security", error: "Use at least 6 characters for the new password.");
        if (newPassword != confirm)
            return Back("security", error: "The new passwords don't match.");

        user.Password = _hasher.HashPassword(user, newPassword!);
        await _db.SaveChangesAsync();
        return Back("security", "Password changed.");
    }

    private IActionResult Back(string section, string? message = null, string? error = null)
    {
        if (message != null) TempData["Message"] = message;
        if (error != null) TempData["Error"] = error;
        return RedirectToAction(nameof(Index), new { section });
    }

    private static bool IsDefaultCategory(Category c) =>
        string.Equals(c.Name, Category.DefaultName, StringComparison.OrdinalIgnoreCase);

    private async Task<string?> CheckCategoryName(string name, int? exceptId)
    {
        if (name.Length == 0) return "Enter a category name.";
        if (name.Length > 60) return "Keep the category name to 60 characters or fewer.";
        var lower = name.ToLower();
        var taken = await _db.Categories.AnyAsync(c => c.CategoryId != (exceptId ?? 0) && c.Name.ToLower() == lower);
        return taken ? $"A category named \"{name}\" already exists." : null;
    }

    private async Task<Category> EnsureDefaultCategory()
    {
        var found = await _db.Categories.FirstOrDefaultAsync(c => c.Name.ToLower() == Category.DefaultName.ToLower());
        if (found != null) return found;
        found = new Category { Name = Category.DefaultName };
        _db.Categories.Add(found);
        await _db.SaveChangesAsync();
        return found;
    }

    private async Task<List<CategoryRow>> LoadCategoryRows()
    {
        var categories = await _db.Categories.ToListAsync();
        var counts = await _db.Inventory.GroupBy(i => i.CategoryId)
            .Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        return categories
            .Select(c => new CategoryRow
            {
                Category = c,
                IsDefault = IsDefaultCategory(c),
                ItemCount = counts.TryGetValue(c.CategoryId, out var n) ? n : 0
            })
            .OrderBy(r => r.IsDefault)
            .ThenBy(r => r.Category.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
