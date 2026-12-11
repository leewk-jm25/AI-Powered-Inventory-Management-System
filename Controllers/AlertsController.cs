using InventoryManager.Data;
using InventoryManager.Models;
using InventoryManager.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InventoryManager.Controllers;

[Authorize]
public class AlertsController : Controller
{
    private readonly AppDbContext _db;
    private readonly SettingsService _settings;

    public AlertsController(AppDbContext db, SettingsService settings)
    {
        _db = db;
        _settings = settings;
    }

    public async Task<IActionResult> Index()
    {
        var m = _settings.Get().LowStockMultiplier;
        var items = await _db.Inventory.Include(i => i.Supplier).ToListAsync();
        return View(new AlertsVm
        {
            Critical = items.Where(i => StockStatus.Of(i, m) == StockLevel.Critical)
                .OrderBy(i => StockStatus.Percent(i)).ToList(),
            Low = items.Where(i => StockStatus.Of(i, m) == StockLevel.Low)
                .OrderBy(i => StockStatus.Percent(i)).ToList()
        });
    }
}
