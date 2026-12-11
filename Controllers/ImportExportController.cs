using System.Security.Claims;
using InventoryManager.Data;
using InventoryManager.Models;
using InventoryManager.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InventoryManager.Controllers;

[Authorize]
public class ImportExportController : Controller
{
    private readonly AppDbContext _db;
    private readonly SettingsService _settings;
    private readonly LowStockNotifier _notifier;

    public ImportExportController(AppDbContext db, SettingsService settings, LowStockNotifier notifier)
    {
        _db = db;
        _settings = settings;
        _notifier = notifier;
    }

    // Import/export movements have no destination.
    private IQueryable<Movement> Plain() =>
        _db.Movements.Where(m => m.Destination == null || m.Destination == "");

    public async Task<IActionResult> Index(string? mode, string? code)
    {
        return View(new ImportExportVm
        {
            Mode = mode == "export" ? "export" : "import",
            Code = code,
            RecordedCount = await Plain().CountAsync(),
            Recent = await Plain().Include(m => m.Lines).ThenInclude(l => l.Item)
                .OrderByDescending(m => m.MovementId).Take(20).ToListAsync(),
            SampleBarcodes = await _db.Inventory.Where(i => i.Barcode != null)
                .OrderBy(i => i.ItemsId).Select(i => i.Barcode!).Take(3).ToListAsync()
        });
    }

    [HttpGet]
    public async Task<IActionResult> Lookup(string? code)
    {
        var item = await Find(code);
        if (item == null) return Json(new { found = false });
        return Json(new { found = true, id = item.ItemsId, name = item.Name, sku = item.Sku, barcode = item.Barcode, quantity = item.Quantity });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirm(string? mode, List<int>? itemIds, List<int?>? quantities)
    {
        mode = mode == "export" ? "export" : "import";
        var isImport = mode == "import";

        if (itemIds == null || quantities == null || itemIds.Count == 0 || itemIds.Count != quantities.Count)
        {
            TempData["Error"] = itemIds == null || itemIds.Count == 0
                ? "The list is empty. Add at least one item before confirming."
                : "The list was incomplete. Please check it and try again.";
            return RedirectToAction(nameof(Index), new { mode });
        }

        // Merge repeated entries
        var merged = itemIds.Select((id, i) => new { Id = id, Qty = quantities[i] ?? 0 })
            .GroupBy(r => r.Id)
            .Select(g => new { Id = g.Key, Qty = g.Sum(x => (long)x.Qty) })
            .ToList();

        var ids = merged.Select(m => m.Id).ToList();
        var items = await _db.Inventory.Where(i => ids.Contains(i.ItemsId)).ToDictionaryAsync(i => i.ItemsId);

        var problems = new List<string>();
        foreach (var row in merged)
        {
            if (!items.TryGetValue(row.Id, out var item)) { problems.Add("One of the items no longer exists."); continue; }
            if (row.Qty <= 0 || row.Qty > 1_000_000) problems.Add($"Enter a quantity between 1 and 1,000,000 for {item.Name}.");
            else if (!isImport && row.Qty > item.Quantity)
                problems.Add($"Only {item.Quantity} of {item.Name} in stock, but {row.Qty} were listed.");
        }
        if (problems.Count > 0)
        {
            TempData["Error"] = string.Join(" ", problems) + " Nothing was changed.";
            return RedirectToAction(nameof(Index), new { mode });
        }

        var multiplier = _settings.Get().LowStockMultiplier;
        var before = items.ToDictionary(kv => kv.Key, kv => StockStatus.Of(kv.Value, multiplier));

        var movement = new Movement
        {
            Date = DateTime.Now,
            Destination = null,
            Type = isImport ? "in" : "out",
            Status = "Completed",
            Lines = merged.Select(r => new InventoryMovement { ItemsId = r.Id, Quantity = (int)r.Qty }).ToList()
        };
        foreach (var r in merged) items[r.Id].Quantity += isImport ? (int)r.Qty : -(int)r.Qty;

        _db.Movements.Add(movement);
        await _db.SaveChangesAsync();

        if (!isImport)
        {
            var email = User.FindFirstValue(ClaimTypes.Email);
            foreach (var r in merged) _notifier.NotifyIfWorse(items[r.Id], before[r.Id], email);
        }

        var totalUnits = merged.Sum(r => r.Qty);
        TempData["Message"] = $"{(isImport ? "Imported" : "Exported")} {totalUnits} {(totalUnits == 1 ? "unit" : "units")} " +
                              $"across {merged.Count} {(merged.Count == 1 ? "item" : "items")} as one batch.";
        TempData["BatchDone"] = mode;
        return RedirectToAction(nameof(Index), new { mode });
    }

    private async Task<InventoryItem?> Find(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        var c = code.Trim().ToLower();
        return await _db.Inventory.FirstOrDefaultAsync(i =>
            (i.Barcode != null && i.Barcode.ToLower() == c) || (i.Sku != null && i.Sku.ToLower() == c));
    }
}
