using System.Globalization;
using InventoryManager.Models;

namespace InventoryManager.Services;

public static class PurchaseOrderPdf
{
    public static byte[] Build(PurchaseOrder po)
    {
        var doc = new PdfDoc();
        var cur = PdfDoc.Clean(po.Currency);
        string Fmt(decimal d) => $"{cur} {d.ToString("N2", CultureInfo.InvariantCulture)}";
        string Day(DateTime d) => d.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);

        doc.Text(40, 800, 22, "PURCHASE ORDER", bold: true);
        doc.Text(555, 800, 12, po.PoNumber, bold: true, right: true);
        doc.Text(555, 784, 10, "Date: " + Day(po.CreatedAt), right: true);
        var next = 770.0;
        if (po.UpdatedAt > po.CreatedAt.AddMinutes(1))
        {
            doc.Text(555, next, 10, "Revised: " + Day(po.UpdatedAt), right: true);
            next -= 14;
        }
        doc.Text(555, next, 10, "Expected delivery: " + (po.ExpectedDelivery.HasValue ? Day(po.ExpectedDelivery.Value) : "-"), right: true);
        doc.Line(40, 748, 555, 748);

        doc.Text(40, 728, 10, "SUPPLIER", bold: true);
        doc.Text(40, 713, 11, PdfDoc.Fit(po.SupplierName, 260, 11, true), bold: true);
        var y = 699.0;
        foreach (var part in new[] { po.SupplierAddress, po.SupplierCountry, po.SupplierEmail, po.SupplierPhone })
            if (!string.IsNullOrWhiteSpace(part)) { doc.Text(40, y, 10, PdfDoc.Fit(part, 250, 10)); y -= 14; }

        doc.Text(320, 728, 10, "SHIP TO", bold: true);
        doc.Text(320, 713, 10, PdfDoc.Fit(string.IsNullOrWhiteSpace(po.ShipToAddress) ? "-" : po.ShipToAddress, 235, 10));
        if (!string.IsNullOrWhiteSpace(po.ShipToPlace)) doc.Text(320, 699, 10, PdfDoc.Fit(po.ShipToPlace, 235, 10));

        var top = Math.Min(y, 679) - 20;
        doc.Shade(40, top - 6, 515, 22);
        doc.Text(46, top, 10, "SKU", bold: true);
        doc.Text(130, top, 10, "Item", bold: true);
        doc.Text(380, top, 10, "Qty", bold: true, right: true);
        doc.Text(465, top, 10, "Unit price", bold: true, right: true);
        doc.Text(550, top, 10, "Total", bold: true, right: true);

        var rowY = top - 26;
        foreach (var line in po.Lines)
        {
            if (rowY < 90) { doc.AddPage(); rowY = 790; }
            doc.Text(46, rowY, 10, PdfDoc.Fit(line.Sku, 80, 10));
            doc.Text(130, rowY, 10, PdfDoc.Fit(line.Name, 215, 10));
            doc.Text(380, rowY, 10, line.Quantity.ToString(CultureInfo.InvariantCulture), right: true);
            doc.Text(465, rowY, 10, Fmt(line.UnitPrice), right: true);
            doc.Text(550, rowY, 10, Fmt(line.UnitPrice * line.Quantity), right: true);
            doc.Line(40, rowY - 8, 555, rowY - 8);
            rowY -= 24;
        }

        if (rowY < 70) { doc.AddPage(); rowY = 790; }
        doc.Text(465, rowY - 6, 11, "Estimated total", bold: true, right: true);
        doc.Text(550, rowY - 6, 11, Fmt(po.Total), bold: true, right: true);
        return doc.Build();
    }
}
