using System.Globalization;
using InventoryManager.Data;
using InventoryManager.Models;
using InventoryManager.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InventoryManager.Controllers;

[Authorize]
public class PurchaseOrdersController : Controller
{
    private readonly AppDbContext _db;
    private readonly SettingsService _settings;
    private readonly PurchaseOrderStore _store;

    public PurchaseOrdersController(AppDbContext db, SettingsService settings, PurchaseOrderStore store)
    {
        _db = db;
        _settings = settings;
        _store = store;
    }

    public async Task<IActionResult> Index(int? supplierId) =>
        View(await BuildVm(supplierId, null));

    [HttpGet]
    public async Task<IActionResult> Edit(string id)
    {
        var po = _store.Get(id);
        if (po == null) return NotFound();
        return View("Index", await BuildVm(po.SupplierId, po));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(int supplierId, string? poNumber, DateTime? expectedDelivery, List<int>? itemIds)
    {
        var supplier = await _db.Suppliers.FindAsync(supplierId);
        if (supplier == null)
        {
            TempData["Error"] = "Choose a supplier first.";
            return RedirectToAction(nameof(Index));
        }

        var number = string.IsNullOrWhiteSpace(poNumber) ? NewNumber() : poNumber.Trim();
        if (_store.NumberInUse(number, null))
        {
            TempData["Error"] = $"The PO number {number} is already used.";
            return RedirectToAction(nameof(Index), new { supplierId });
        }

        var ids = (itemIds ?? new List<int>()).Distinct().ToList();
        var items = await _db.Inventory.Where(i => i.SupplierId == supplierId && ids.Contains(i.ItemsId)).ToDictionaryAsync(i => i.ItemsId);
        var lines = new List<PurchaseOrderLine>();
        foreach (var id in ids)
        {
            if (!items.TryGetValue(id, out var item)) continue;
            var qty = ReadQty(id);
            if (qty <= 0)
            {
                TempData["Error"] = $"Enter a quantity of 1 or more for {item.Name}.";
                return RedirectToAction(nameof(Index), new { supplierId });
            }
            lines.Add(new PurchaseOrderLine { ItemsId = id, Sku = item.Sku ?? "", Name = item.Name, Quantity = qty, UnitPrice = item.Price });
        }
        if (lines.Count == 0)
        {
            TempData["Error"] = "Select at least one product from this supplier.";
            return RedirectToAction(nameof(Index), new { supplierId });
        }

        var s = _settings.Get();
        var po = new PurchaseOrder
        {
            PoNumber = number,
            SupplierId = supplier.SupplierId,
            ExpectedDelivery = expectedDelivery,
            Currency = s.Currency,
            Lines = lines
        };
        CopySupplier(po, supplier);
        CopyShipTo(po, s);
        _store.Add(po);

        TempData["Message"] = $"{po.PoNumber} created.";
        TempData["AutoDownload"] = po.Id;   // Starts the PDF download
        return RedirectToAction(nameof(Index), new { supplierId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(string id, string? poNumber, DateTime? expectedDelivery, List<int>? itemIds)
    {
        var po = _store.Get(id);
        if (po == null) return NotFound();

        var number = string.IsNullOrWhiteSpace(poNumber) ? po.PoNumber : poNumber.Trim();
        if (_store.NumberInUse(number, po.Id))
        {
            TempData["Error"] = $"The PO number {number} is already used.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        var ids = (itemIds ?? new List<int>()).Distinct().ToList();
        var current = await _db.Inventory.Where(i => i.SupplierId == po.SupplierId && ids.Contains(i.ItemsId)).ToDictionaryAsync(i => i.ItemsId);
        var existing = po.Lines.ToDictionary(l => l.ItemsId);

        var lines = new List<PurchaseOrderLine>();
        foreach (var lineId in ids)
        {
            var qty = ReadQty(lineId);
            if (existing.TryGetValue(lineId, out var old))
            {
                if (qty <= 0)
                {
                    TempData["Error"] = $"Enter a quantity of 1 or more for {old.Name}.";
                    return RedirectToAction(nameof(Edit), new { id });
                }
                // Refresh the name and SKU if the item still exists.
                current.TryGetValue(lineId, out var live);
                lines.Add(new PurchaseOrderLine
                {
                    ItemsId = lineId,
                    Sku = live?.Sku ?? old.Sku,
                    Name = live?.Name ?? old.Name,
                    Quantity = qty,
                    UnitPrice = old.UnitPrice
                });
            }
            else if (current.TryGetValue(lineId, out var item))
            {
                if (qty <= 0)
                {
                    TempData["Error"] = $"Enter a quantity of 1 or more for {item.Name}.";
                    return RedirectToAction(nameof(Edit), new { id });
                }
                lines.Add(new PurchaseOrderLine { ItemsId = lineId, Sku = item.Sku ?? "", Name = item.Name, Quantity = qty, UnitPrice = item.Price });
            }
        }
        if (lines.Count == 0)
        {
            TempData["Error"] = "A purchase order needs at least one product. Delete it from the history if you no longer need it.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        po.PoNumber = number;
        po.ExpectedDelivery = expectedDelivery;
        po.Lines = lines;
        po.UpdatedAt = DateTime.Now;
        CopyShipTo(po, _settings.Get());
        var supplier = await _db.Suppliers.FindAsync(po.SupplierId);
        if (supplier != null) CopySupplier(po, supplier);

        _store.Replace(po);
        TempData["Message"] = $"{po.PoNumber} updated.";
        return RedirectToAction(nameof(Index), new { supplierId = po.SupplierId });
    }

    [HttpGet]
    public IActionResult Download(string id)
    {
        var po = _store.Get(id);
        if (po == null) return NotFound();
        var name = new string(po.PoNumber.Select(c => char.IsLetterOrDigit(c) || c == '-' ? c : '_').ToArray());
        return File(PurchaseOrderPdf.Build(po), "application/pdf", name + ".pdf");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Delete(string id)
    {
        var po = _store.Get(id);
        if (po == null)
        {
            TempData["Error"] = "That purchase order no longer exists.";
            return RedirectToAction(nameof(Index));
        }
        _store.Delete(id);
        TempData["Message"] = $"{po.PoNumber} deleted.";
        return RedirectToAction(nameof(Index), new { supplierId = po.SupplierId });
    }

    private async Task<PurchaseOrderVm> BuildVm(int? supplierId, PurchaseOrder? editing)
    {
        var s = _settings.Get();
        var suppliers = await _db.Suppliers.OrderBy(x => x.Name).ToListAsync();
        var supplier = editing != null
            ? suppliers.FirstOrDefault(x => x.SupplierId == editing.SupplierId) ?? new Supplier
            {
                SupplierId = editing.SupplierId, Name = editing.SupplierName, Email = editing.SupplierEmail,
                Phone = editing.SupplierPhone, Country = editing.SupplierCountry, Address = editing.SupplierAddress
            }
            : suppliers.FirstOrDefault(x => x.SupplierId == supplierId) ?? suppliers.FirstOrDefault();

        var items = supplier == null
            ? new List<InventoryItem>()
            : await _db.Inventory.Include(i => i.Category).Where(i => i.SupplierId == supplier.SupplierId).OrderBy(i => i.Name).ToListAsync();

        var rows = items.Select(i =>
        {
            var line = editing?.Lines.FirstOrDefault(l => l.ItemsId == i.ItemsId);
            return new PoRow
            {
                ItemId = i.ItemsId,
                Sku = i.Sku ?? "",
                Name = i.Name,
                Category = i.Category?.Name ?? "",
                Stock = i.Quantity,
                UnitPrice = line?.UnitPrice ?? i.Price,
                Selected = line != null,
                Quantity = line?.Quantity ?? Math.Max(i.MinQuantity * 2 - i.Quantity, 1),
                BelowMin = StockStatus.Of(i, s.LowStockMultiplier) != StockLevel.InStock
            };
        }).ToList();

        if (editing != null)
        {
            foreach (var l in editing.Lines.Where(l => items.All(i => i.ItemsId != l.ItemsId)))
                rows.Insert(0, new PoRow
                {
                    ItemId = l.ItemsId, Sku = l.Sku, Name = l.Name, UnitPrice = l.UnitPrice,
                    Selected = true, Quantity = l.Quantity, Orphan = true
                });
        }

        return new PurchaseOrderVm
        {
            Suppliers = suppliers,
            Supplier = supplier,
            Rows = rows,
            PoNumber = editing?.PoNumber ?? NewNumber(),
            Expected = editing?.ExpectedDelivery ?? DateTime.Today.AddDays(supplier?.LeadTime ?? 7),
            Currency = editing?.Currency ?? s.Currency,
            Editing = editing,
            History = editing == null ? _store.All() : new List<PurchaseOrder>()
        };
    }

    private int ReadQty(int itemId) =>
        int.TryParse(Request.Form[$"qty_{itemId}"], NumberStyles.Integer, CultureInfo.InvariantCulture, out var q) && q <= 1_000_000 ? q : 0;

    private static string NewNumber() => $"PO-{DateTime.Now:yyyy}-{Random.Shared.Next(1, 100000):D5}";

    private static void CopySupplier(PurchaseOrder po, Supplier s)
    {
        po.SupplierName = s.Name;
        po.SupplierEmail = s.Email;
        po.SupplierPhone = s.Phone;
        po.SupplierCountry = s.Country;
        po.SupplierAddress = s.Address;
    }

    private static void CopyShipTo(PurchaseOrder po, AppSettings s)
    {
        po.ShipToAddress = s.SourceAddress;
        po.ShipToPlace = string.Join(", ", new[] { s.City, s.Country }.Where(x => !string.IsNullOrWhiteSpace(x)));
    }
}
