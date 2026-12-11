using System.Security.Claims;
using InventoryManager.Data;
using InventoryManager.Models;
using InventoryManager.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InventoryManager.Controllers;

[Authorize]
public class DistributionController : Controller
{
    private readonly AppDbContext _db;
    private readonly SettingsService _settings;
    private readonly LowStockNotifier _notifier;

    public DistributionController(AppDbContext db, SettingsService settings, LowStockNotifier notifier)
    {
        _db = db;
        _settings = settings;
        _notifier = notifier;
    }

    // A distribution is an "out" movement that has destination address.
    private IQueryable<Movement> Distributions() =>
        _db.Movements.Include(m => m.Lines).ThenInclude(l => l.Item)
            .Where(m => m.Destination != null && m.Destination != "");

    public async Task<IActionResult> Index(string? status)
    {
        var all = await Distributions().ToListAsync();
        return View(new DistributionIndexVm
        {
            Status = status,
            Total = all.Count,
            Pending = all.Count(m => m.Status == "Pending"),
            Completed = all.Count(m => m.Status == "Completed"),
            Cancelled = all.Count(m => m.Status == "Cancelled"),
            Returned = all.Count(m => m.Status == "Returned"),
            SourceAddress = _settings.Get().SourceAddress,
            Items = all.Where(m => string.IsNullOrEmpty(status) || m.Status == status)
                       .OrderByDescending(m => m.Date).ThenByDescending(m => m.MovementId).ToList()
        });
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await PrepareForm("", new List<LineInput> { new() });
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(string? destination, List<int?>? itemIds, List<int?>? quantities)
    {
        destination = destination?.Trim() ?? "";
        var rows = new List<LineInput>();
        var count = Math.Max(itemIds?.Count ?? 0, quantities?.Count ?? 0);
        for (var i = 0; i < count; i++)
        {
            var id = itemIds != null && i < itemIds.Count ? itemIds[i] ?? 0 : 0;
            var qty = quantities != null && i < quantities.Count ? quantities[i] ?? 0 : 0;
            if (id <= 0 && qty <= 0) continue;
            rows.Add(new LineInput { ItemId = id, Quantity = qty });
        }

        if (destination.Length == 0) ModelState.AddModelError("", "Enter the delivery address.");
        if (rows.Count == 0) ModelState.AddModelError("", "Add at least one item.");

        // Merge duplicate rows
        var merged = rows.Where(r => r.ItemId > 0).GroupBy(r => r.ItemId)
            .Select(g => new LineInput { ItemId = g.Key, Quantity = g.Sum(x => x.Quantity) }).ToList();
        if (rows.Any(r => r.ItemId <= 0)) ModelState.AddModelError("", "Choose an item.");

        var items = await _db.Inventory.ToDictionaryAsync(i => i.ItemsId);
        foreach (var line in merged)
        {
            if (!items.TryGetValue(line.ItemId, out var item)) { ModelState.AddModelError("", "One of the items no longer exists."); continue; }
            if (line.Quantity <= 0) ModelState.AddModelError("", $"Enter a quantity for {item.Name}.");
            else if (line.Quantity > item.Quantity)
                ModelState.AddModelError("", $"Only {item.Quantity} of {item.Name} in stock.");
        }

        if (!ModelState.IsValid)
        {
            await PrepareForm(destination, rows.Count > 0 ? rows : new List<LineInput> { new() });
            return View();
        }

        var movement = new Movement
        {
            Date = DateTime.Now,
            Destination = destination,
            Type = "out",
            Status = "Pending",
            Lines = merged.Select(l => new InventoryMovement { ItemsId = l.ItemId, Quantity = l.Quantity }).ToList()
        };
        _db.Movements.Add(movement);
        await _db.SaveChangesAsync();
        TempData["Message"] = "Distribution created.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Complete(int id)
    {
        var m = await Distributions().FirstOrDefaultAsync(x => x.MovementId == id);
        if (m == null) return NotFound();
        if (m.Status != "Pending")
        {
            TempData["Error"] = "Only pending distributions can be completed.";
            return RedirectToAction(nameof(Index));
        }

        foreach (var l in m.Lines)
        {
            if (l.Item!.Quantity < l.Quantity)
            {
                TempData["Error"] = $"Not enough {l.Item.Name} in stock, only {l.Item.Quantity} available.";
                return RedirectToAction(nameof(Index));
            }
        }

        var multiplier = _settings.Get().LowStockMultiplier;
        var email = User.FindFirstValue(ClaimTypes.Email);
        var before = m.Lines.ToDictionary(l => l.ItemsId, l => StockStatus.Of(l.Item!, multiplier));

        foreach (var l in m.Lines) l.Item!.Quantity -= l.Quantity;
        m.Status = "Completed";
        await _db.SaveChangesAsync();

        foreach (var l in m.Lines) _notifier.NotifyIfWorse(l.Item!, before[l.ItemsId], email);
        TempData["Message"] = "Distribution completed.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        var m = await Distributions().FirstOrDefaultAsync(x => x.MovementId == id);
        if (m == null) return NotFound();
        if (m.Status != "Pending")
        {
            TempData["Error"] = "Only pending distributions can be cancelled.";
            return RedirectToAction(nameof(Index));
        }
        m.Status = "Cancelled";
        await _db.SaveChangesAsync();
        TempData["Message"] = "Distribution cancelled.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Return(int id)
    {
        var m = await Distributions().FirstOrDefaultAsync(x => x.MovementId == id);
        if (m == null) return NotFound();
        if (m.Status != "Completed")
        {
            TempData["Error"] = "Only completed distributions can be returned.";
            return RedirectToAction(nameof(Index));
        }
        foreach (var l in m.Lines) l.Item!.Quantity += l.Quantity;   // Increase the stock amount
        m.Status = "Returned";
        await _db.SaveChangesAsync();
        TempData["Message"] = "Distribution returned.";
        return RedirectToAction(nameof(Index));
    }

    private async Task PrepareForm(string destination, List<LineInput> rows)
    {
        ViewBag.Items = await _db.Inventory.OrderBy(i => i.Name).ToListAsync();
        ViewBag.Destination = destination;
        ViewBag.Rows = rows;
        ViewBag.Source = _settings.Get().SourceAddress;
    }
}
