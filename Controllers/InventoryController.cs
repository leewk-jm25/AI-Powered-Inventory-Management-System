using InventoryManager.Data;
using InventoryManager.Models;
using InventoryManager.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace InventoryManager.Controllers;

[Authorize]
public class InventoryController : Controller
{
    private readonly AppDbContext _db;
    private readonly SettingsService _settings;
    private readonly AiSearchService _aiSearch;

    public InventoryController(AppDbContext db, SettingsService settings, AiSearchService aiSearch)
    {
        _db = db;
        _settings = settings;
        _aiSearch = aiSearch;
    }

    public async Task<IActionResult> Index(string? q, int? categoryId, bool ai = false)
    {
        var s = _settings.Get();

        var query = _db.Inventory.Include(i => i.Category).Include(i => i.Supplier).AsQueryable();

        List<int>? aiIds = null;
        string? aiSql = null, aiExplanation = null, aiError = null;
        if (ai && !string.IsNullOrWhiteSpace(q))
        {
            var result = await _aiSearch.SearchAsync(q, s.LowStockMultiplier, HttpContext.RequestAborted);
            if (result.Error == null)
            {
                var ids = result.Ids;
                aiIds = ids;
                aiSql = result.Sql;
                aiExplanation = result.Explanation;
                query = query.Where(i => ids.Contains(i.ItemsId));
            }
            else
            {
                aiError = result.Error;   // fall back to the normal keyword search
            }
        }

        if (aiIds == null && !string.IsNullOrWhiteSpace(q))
        {
            var pattern = $"%{q.Trim()}%";
            query = query.Where(i =>
                EF.Functions.Like(i.Name, pattern) ||
                EF.Functions.Like(i.Sku!, pattern) ||
                (i.Barcode != null && EF.Functions.Like(i.Barcode, pattern)));
        }
        if (categoryId.HasValue) query = query.Where(i => i.CategoryId == categoryId.Value);

        var all = await _db.Inventory.ToListAsync();

        var items = await query.OrderBy(i => i.Name).ToListAsync();
        if (aiIds != null) items = items.OrderBy(i => aiIds.IndexOf(i.ItemsId)).ToList();

        return View(new InventoryIndexViewModel
        {
            Items = items,
            Categories = await _db.Categories.OrderBy(c => c.Name).ToListAsync(),
            Q = q,
            CategoryId = categoryId,
            Currency = s.Currency,
            Multiplier = s.LowStockMultiplier,
            TotalItems = all.Count,
            TotalValue = all.Sum(i => i.Price * i.Quantity),
            LowCount = all.Count(i => StockStatus.Of(i, s.LowStockMultiplier) == StockLevel.Low),
            CriticalCount = all.Count(i => StockStatus.Of(i, s.LowStockMultiplier) == StockLevel.Critical),
            MovementCounts = await _db.InventoryMovements.GroupBy(l => l.ItemsId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N),
            Ai = ai,
            AiAvailable = _aiSearch.IsAvailable,
            AiSql = aiSql,
            AiExplanation = aiExplanation,
            AiError = aiError
        });
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await LoadLists();
        ViewData["Title"] = "Add item";
        ViewData["Action"] = nameof(Create);
        ViewData["AutoSku"] = _settings.Get().AutoSku;
        return View("Form", new InventoryItem());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("Sku,Name,CategoryId,Quantity,MinQuantity,Price,Barcode,SupplierId")] InventoryItem item)
    {
        var autoSku = _settings.Get().AutoSku;
        Normalize(item);

        if (string.IsNullOrWhiteSpace(item.Sku))
        {
            if (autoSku && item.CategoryId > 0) item.Sku = await NextSku(item.CategoryId);
            else if (!autoSku) ModelState.AddModelError(nameof(item.Sku), "Enter a SKU.");
        }
        await ValidateUnique(item, null);

        if (!ModelState.IsValid)
        {
            await LoadLists();
            ViewData["Title"] = "Add item";
            ViewData["Action"] = nameof(Create);
            ViewData["AutoSku"] = autoSku;
            return View("Form", item);
        }

        _db.Inventory.Add(item);
        await _db.SaveChangesAsync();
        TempData["Message"] = $"{item.Name} added.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var item = await _db.Inventory.FindAsync(id);
        if (item == null) return NotFound();
        await LoadLists();
        ViewData["Title"] = "Edit item";
        ViewData["Action"] = nameof(Edit);
        ViewData["AutoSku"] = false;
        return View("Form", item);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        [Bind("ItemsId,Sku,Name,CategoryId,Quantity,MinQuantity,Price,Barcode,SupplierId")] InventoryItem input)
    {
        if (id != input.ItemsId) return NotFound();
        var item = await _db.Inventory.FindAsync(id);
        if (item == null) return NotFound();

        Normalize(input);
        if (string.IsNullOrWhiteSpace(input.Sku)) ModelState.AddModelError(nameof(input.Sku), "Enter a SKU.");
        await ValidateUnique(input, id);

        if (!ModelState.IsValid)
        {
            await LoadLists();
            ViewData["Title"] = "Edit item";
            ViewData["Action"] = nameof(Edit);
            ViewData["AutoSku"] = false;
            return View("Form", input);
        }

        item.Sku = input.Sku;
        item.Name = input.Name;
        item.CategoryId = input.CategoryId;
        item.Quantity = input.Quantity;
        item.MinQuantity = input.MinQuantity;
        item.Price = input.Price;
        item.Barcode = input.Barcode;
        item.SupplierId = input.SupplierId;
        await _db.SaveChangesAsync();
        TempData["Message"] = $"{item.Name} updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, bool deleteMovements = false)
    {
        var item = await _db.Inventory.FindAsync(id);
        if (item == null)
        {
            TempData["Error"] = "That inventory item no longer exists.";
            return RedirectToAction(nameof(Index));
        }

        var lines = await _db.InventoryMovements.Where(l => l.ItemsId == id).ToListAsync();

        if (lines.Count > 0 && !deleteMovements)
        {
            TempData["Error"] = $"{item.Name} has {lines.Count} stock movement record(s). Reload the page and confirm the deletion again.";
            return RedirectToAction(nameof(Index));
        }

        var movementIds = lines.Select(l => l.MovementId).Distinct().ToList();
        var emptied = new List<int>();
        foreach (var movementId in movementIds)
        {
            if (!await _db.InventoryMovements.AnyAsync(l => l.MovementId == movementId && l.ItemsId != id))
                emptied.Add(movementId);
        }
        var emptyMovements = await _db.Movements.Where(m => emptied.Contains(m.MovementId)).ToListAsync();

        _db.InventoryMovements.RemoveRange(lines);
        _db.Movements.RemoveRange(emptyMovements);
        _db.Inventory.Remove(item);
        await _db.SaveChangesAsync();

        TempData["Message"] = lines.Count == 0
            ? $"{item.Name} deleted."
            : $"{item.Name} deleted, along with {lines.Count} stock movement {(lines.Count == 1 ? "record" : "records")}.";
        return RedirectToAction(nameof(Index));
    }

    private static void Normalize(InventoryItem item)
    {
        item.Name = item.Name?.Trim() ?? "";
        item.Sku = string.IsNullOrWhiteSpace(item.Sku) ? null : item.Sku.Trim().ToUpperInvariant();
        item.Barcode = string.IsNullOrWhiteSpace(item.Barcode) ? null : item.Barcode.Trim();
    }

    private async Task ValidateUnique(InventoryItem item, int? excludeId)
    {
        if (item.Sku != null &&
            await _db.Inventory.AnyAsync(i => i.Sku == item.Sku && i.ItemsId != (excludeId ?? 0)))
            ModelState.AddModelError(nameof(item.Sku), "This SKU is already used by another item.");

        if (item.Barcode != null &&
            await _db.Inventory.AnyAsync(i => i.Barcode == item.Barcode && i.ItemsId != (excludeId ?? 0)))
            ModelState.AddModelError(nameof(item.Barcode), "This barcode is already used by another item.");
    }

    private async Task LoadLists()
    {
        ViewBag.Categories = new SelectList(await _db.Categories.OrderBy(c => c.Name).ToListAsync(), "CategoryId", "Name");
        ViewBag.Suppliers = new SelectList(await _db.Suppliers.OrderBy(s => s.Name).ToListAsync(), "SupplierId", "Name");
    }

    private async Task<string> NextSku(int categoryId)
    {
        var category = await _db.Categories.FindAsync(categoryId);
        var prefix = new string((category?.Name ?? "ITM").Where(char.IsLetter).Take(3).ToArray()).ToUpperInvariant();
        prefix = prefix.PadRight(3, 'X');

        var existing = await _db.Inventory
            .Where(i => i.Sku != null && i.Sku.StartsWith(prefix + "-"))
            .Select(i => i.Sku!)
            .ToListAsync();

        var max = 0;
        foreach (var sku in existing)
            if (int.TryParse(sku.Substring(prefix.Length + 1), out var n) && n > max) max = n;

        return $"{prefix}-{max + 1:000}";
    }
}
