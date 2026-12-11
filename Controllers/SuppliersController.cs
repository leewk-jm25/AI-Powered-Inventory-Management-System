using InventoryManager.Data;
using InventoryManager.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InventoryManager.Controllers;

[Authorize]
public class SuppliersController : Controller
{
    private readonly AppDbContext _db;
    public SuppliersController(AppDbContext db) => _db = db;

    public async Task<IActionResult> Index(string? q, string? country)
    {
        var all = await _db.Suppliers.OrderBy(s => s.Name).ToListAsync();
        var counts = await _db.Inventory.GroupBy(i => i.SupplierId)
            .Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);

        var filtered = all.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var t = q.Trim();
            filtered = filtered.Where(s =>
                s.Name.Contains(t, StringComparison.OrdinalIgnoreCase) ||
                s.Email.Contains(t, StringComparison.OrdinalIgnoreCase) ||
                s.Phone.Contains(t, StringComparison.OrdinalIgnoreCase) ||
                s.Country.Contains(t, StringComparison.OrdinalIgnoreCase) ||
                s.Address.Contains(t, StringComparison.OrdinalIgnoreCase));
        }
        if (!string.IsNullOrWhiteSpace(country)) filtered = filtered.Where(s => s.Country == country);

        return View(new SuppliersIndexVm
        {
            Items = filtered.ToList(),
            Q = q,
            Country = country,
            Countries = all.Select(s => s.Country).Distinct().OrderBy(c => c).ToList(),
            Total = all.Count,
            CountryCount = all.Select(s => s.Country).Distinct().Count(),
            AvgLeadTime = all.Count == 0 ? 0 : all.Average(s => s.LeadTime),
            ItemCounts = counts
        });
    }

    [HttpGet]
    public IActionResult Create()
    {
        ViewData["Title"] = "Add supplier";
        ViewData["Action"] = nameof(Create);
        return View("Form", new Supplier { LeadTime = 7 });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("Name,Email,Phone,Country,Address,LeadTime")] Supplier supplier)
    {
        Normalize(supplier);
        if (!ModelState.IsValid)
        {
            ViewData["Title"] = "Add supplier";
            ViewData["Action"] = nameof(Create);
            return View("Form", supplier);
        }
        _db.Suppliers.Add(supplier);
        await _db.SaveChangesAsync();
        TempData["Message"] = $"{supplier.Name} added.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var supplier = await _db.Suppliers.FindAsync(id);
        if (supplier == null) return NotFound();
        ViewData["Title"] = "Edit supplier";
        ViewData["Action"] = nameof(Edit);
        return View("Form", supplier);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id, [Bind("SupplierId,Name,Email,Phone,Country,Address,LeadTime")] Supplier input)
    {
        if (id != input.SupplierId) return NotFound();
        var supplier = await _db.Suppliers.FindAsync(id);
        if (supplier == null) return NotFound();

        Normalize(input);
        if (!ModelState.IsValid)
        {
            ViewData["Title"] = "Edit supplier";
            ViewData["Action"] = nameof(Edit);
            return View("Form", input);
        }

        supplier.Name = input.Name;
        supplier.Email = input.Email;
        supplier.Phone = input.Phone;
        supplier.Country = input.Country;
        supplier.Address = input.Address;
        supplier.LeadTime = input.LeadTime;
        await _db.SaveChangesAsync();
        TempData["Message"] = $"{supplier.Name} updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var supplier = await _db.Suppliers.FindAsync(id);
        if (supplier == null) return NotFound();
        var itemCount = await _db.Inventory.CountAsync(i => i.SupplierId == id);
        if (itemCount > 0)
        {
            TempData["Error"] = $"{supplier.Name} supplies {itemCount} inventory item(s). Remove those items before deleting the supplier.";
            return RedirectToAction(nameof(Index));
        }
        _db.Suppliers.Remove(supplier);
        await _db.SaveChangesAsync();
        TempData["Message"] = $"{supplier.Name} deleted.";
        return RedirectToAction(nameof(Index));
    }

    private static void Normalize(Supplier s)
    {
        s.Name = s.Name?.Trim() ?? "";
        s.Email = s.Email?.Trim() ?? "";
        s.Phone = s.Phone?.Trim() ?? "";
        s.Country = s.Country?.Trim() ?? "";
        s.Address = s.Address?.Trim() ?? "";
    }
}
