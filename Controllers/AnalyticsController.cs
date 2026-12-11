using System.Globalization;
using InventoryManager.Data;
using InventoryManager.Models;
using InventoryManager.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InventoryManager.Controllers;

[Authorize]
public class AnalyticsController : Controller
{
    private readonly AppDbContext _db;
    private readonly SettingsService _settings;
    private readonly AiReportService _report;

    public AnalyticsController(AppDbContext db, SettingsService settings, AiReportService report)
    {
        _db = db;
        _settings = settings;
        _report = report;
    }

    public async Task<IActionResult> Index()
    {
        var s = _settings.Get();
        var items = await _db.Inventory.Include(i => i.Category).ToListAsync();
        var levels = items.Select(i => StockStatus.Of(i, s.LowStockMultiplier)).ToList();
        var inStock = levels.Count(l => l == StockLevel.InStock);
        var low = levels.Count(l => l == StockLevel.Low);
        var critical = levels.Count(l => l == StockLevel.Critical);
        var attention = low + critical;
        var health = items.Count == 0 ? 100 : (int)Math.Round(100.0 * inStock / items.Count);
        var totalValue = items.Sum(i => i.Price * i.Quantity);
        var pending = await _db.Movements.CountAsync(m => m.Status == "Pending");

        var byCategory = items.GroupBy(i => i.Category?.Name ?? "Uncategorised").ToList();
        var topCategory = byCategory.OrderByDescending(g => g.Sum(i => i.Quantity)).FirstOrDefault();

        // Stock movements for the last 14 days
        var start = DateTime.Today.AddDays(-13);
        var moves = (await _db.Movements.Include(m => m.Lines).Where(m => m.Status == "Completed").ToListAsync())
            .Where(m => m.Date.Date >= start).ToList();
        var labels = new List<string>(); var ins = new List<double>(); var outs = new List<double>();
        for (var d = start; d <= DateTime.Today; d = d.AddDays(1))
        {
            labels.Add(d.ToString("d MMM", CultureInfo.InvariantCulture));
            var day = moves.Where(m => m.Date.Date == d).ToList();
            ins.Add(day.Where(m => m.Type == "in").Sum(m => m.Lines.Sum(l => l.Quantity)));
            outs.Add(day.Where(m => m.Type == "out").Sum(m => m.Lines.Sum(l => l.Quantity)));
        }

        var summary = topCategory == null
            ? "Add inventory items to see insights here."
            : $"{topCategory.Key} currently represents the largest stock position at {topCategory.Sum(i => i.Quantity)} units. " +
              (pending == 0 ? "No distributions are waiting." : $"{pending} pending {(pending == 1 ? "distribution is" : "distributions are")} awaiting completion.");

        var vm = new AnalyticsVm
        {
            HealthPercent = health,
            AttentionCount = attention,
            PendingMoves = pending,
            Summary = summary,
            RestockText = attention == 0
                ? "Every SKU is above its minimum."
                : $"Replenish {attention} low-stock SKU{(attention == 1 ? "" : "s")} before the next outbound cycle.",
            CapitalText = $"{Money.Format(Math.Round(totalValue), s.Currency)} is currently held across {items.Count} active SKUs.",
            ActionText = attention == 0
                ? "No action needed. Review stock again after the next distribution."
                : "Create a purchase order for critical items and consolidate by supplier.",
            Currency = s.Currency,
            TotalValue = totalValue,
            TotalUnits = items.Sum(i => i.Quantity),
            UniqueProducts = items.Count,
            UnitsByCategory = byCategory.Select(g => new ChartPoint(g.Key, g.Sum(i => i.Quantity))).OrderByDescending(p => p.Value).ToList(),
            ValueByCategory = byCategory.Select(g => new ChartPoint(g.Key, (double)g.Sum(i => i.Price * i.Quantity))).OrderByDescending(p => p.Value).ToList(),
            TopByValue = items.Select(i => new ChartPoint(i.Name, (double)(i.Price * i.Quantity))).OrderByDescending(p => p.Value).Take(5).ToList(),
            InStockCount = inStock, LowCount = low, CriticalCount = critical,
            DayLabels = labels, DaysIn = ins, DaysOut = outs,
            AiAvailable = _report.IsAvailable
        };

        var cached = _report.LoadCached();
        if (cached != null)
        {
            var snap = await _report.BuildSnapshotAsync(HttpContext.RequestAborted);
            vm.Ai = cached.Report;
            vm.AiFresh = cached.Hash == snap.Hash;
        }
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> GenerateAi()
    {
        var (report, error) = await _report.GenerateAsync(HttpContext.RequestAborted);
        if (report == null) TempData["Error"] = "The AI report couldn't be created: " + error;
        else TempData["Message"] = "AI report updated.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Report()
    {
        var s = _settings.Get();
        var items = await _db.Inventory.Include(i => i.Category).OrderBy(i => i.Name).ToListAsync();
        var cur = PdfDoc.Clean(s.Currency);
        string Fmt(decimal d) => $"{cur} {d.ToString("N2", CultureInfo.InvariantCulture)}";

        var doc = new PdfDoc();
        doc.Text(40, 800, 20, "Inventory report", bold: true);
        doc.Text(555, 800, 10, DateTime.Now.ToString("MMM d, yyyy HH:mm", CultureInfo.InvariantCulture), right: true);
        doc.Line(40, 788, 555, 788);

        var low = items.Count(i => StockStatus.Of(i, s.LowStockMultiplier) == StockLevel.Low);
        var crit = items.Count(i => StockStatus.Of(i, s.LowStockMultiplier) == StockLevel.Critical);
        doc.Text(40, 765, 11, $"Products: {items.Count}    Units: {items.Sum(i => i.Quantity)}    Value: {Fmt(items.Sum(i => i.Price * i.Quantity))}", bold: true);
        doc.Text(40, 748, 11, $"Low stock: {low}    Critical: {crit}");

        var y = 722.0;

        void Para(string text, double size, bool bold = false, double indent = 0)
        {
            foreach (var line in PdfDoc.Wrap(text, 515 - indent, size, bold))
            {
                if (y < 60) { doc.AddPage(); y = 790; }
                doc.Text(40 + indent, y, size, line, bold);
                y -= size + 4;
            }
        }

        var ai = _report.LoadCached()?.Report;
        if (ai != null)
        {
            Para("AI analysis", 13, bold: true);
            Para(ai.Headline, 11, bold: true);
            Para(ai.Summary, 10);
            y -= 4;
            if (ai.Insights.Count > 0)
            {
                Para("Key insights", 11, bold: true);
                foreach (var n in ai.Insights) Para($"- {n.Title}: {n.Detail}", 10, indent: 8);
                y -= 4;
            }
            if (ai.Risks.Count > 0)
            {
                Para("Risks", 11, bold: true);
                foreach (var n in ai.Risks) Para($"- {n.Title}: {n.Detail}", 10, indent: 8);
                y -= 4;
            }
            if (ai.Restock.Count > 0)
            {
                Para("Restock recommendations", 11, bold: true);
                foreach (var r in ai.Restock)
                    Para($"- {r.Item} ({r.Sku}): order {r.SuggestedQuantity} from {r.SupplierName}, about {Fmt(r.EstimatedCost)}. Urgency: {r.Urgency}. {r.Reason}", 10, indent: 8);
                y -= 4;
            }
            if (ai.Anomalies.Count > 0)
            {
                Para("Unusual activity", 11, bold: true);
                foreach (var n in ai.Anomalies) Para($"- {n.Title}: {n.Detail}", 10, indent: 8);
                y -= 4;
            }
            Para($"Written by AI on {ai.GeneratedAt.ToString("MMM d, yyyy HH:mm", CultureInfo.InvariantCulture)} from the data at that time. Check figures before acting on them.", 8);
            y -= 14;
        }

        void Header(double top)
        {
            doc.Shade(40, top - 6, 515, 22);
            doc.Text(46, top, 9, "SKU", bold: true);
            doc.Text(110, top, 9, "Item", bold: true);
            doc.Text(300, top, 9, "Category", bold: true);
            doc.Text(420, top, 9, "Qty / Min", bold: true, right: true);
            doc.Text(480, top, 9, "Status", bold: true, right: true);
            doc.Text(550, top, 9, "Value", bold: true, right: true);
        }

        if (y < 120) { doc.AddPage(); y = 790; }
        Header(y);
        y -= 26;
        foreach (var i in items)
        {
            if (y < 60) { doc.AddPage(); y = 790; Header(y); y -= 26; }
            var level = StockStatus.Of(i, s.LowStockMultiplier);
            doc.Text(46, y, 9, PdfDoc.Fit(i.Sku ?? "", 60, 9));
            doc.Text(110, y, 9, PdfDoc.Fit(i.Name, 180, 9));
            doc.Text(300, y, 9, PdfDoc.Fit(i.Category?.Name ?? "", 110, 9));
            doc.Text(420, y, 9, $"{i.Quantity} / {i.MinQuantity}", right: true);
            doc.Text(480, y, 9, level == StockLevel.InStock ? "In stock" : level == StockLevel.Low ? "Low" : "Critical", right: true);
            doc.Text(550, y, 9, Fmt(i.Price * i.Quantity), right: true);
            doc.Line(40, y - 7, 555, y - 7);
            y -= 20;
        }
        return File(doc.Build(), "application/pdf", $"inventory-report-{DateTime.Now:yyyyMMdd}.pdf");
    }
}
