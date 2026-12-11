using System.Text.Json;
using InventoryManager.Models;

namespace InventoryManager.Services;

public class PurchaseOrderStore
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private readonly string _path;
    private readonly object _lock = new();
    private readonly ILogger<PurchaseOrderStore> _log;

    public PurchaseOrderStore(IWebHostEnvironment env, ILogger<PurchaseOrderStore> log)
    {
        _path = Path.Combine(env.ContentRootPath, "purchase-orders.json");
        _log = log;
    }

    private List<PurchaseOrder> Read()
    {
        if (!File.Exists(_path)) return new List<PurchaseOrder>();
        try
        {
            return JsonSerializer.Deserialize<List<PurchaseOrder>>(File.ReadAllText(_path)) ?? new List<PurchaseOrder>();
        }
        catch (JsonException ex)
        {
            _log.LogError(ex, "purchase-orders.json could not be read");
            File.Copy(_path, _path + ".corrupt-" + DateTime.Now.ToString("yyyyMMddHHmmss"), true);
            return new List<PurchaseOrder>();
        }
    }

    // Writes to a temporary file
    private void Write(List<PurchaseOrder> list)
    {
        var tmp = _path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(list, Json));
        File.Move(tmp, _path, true);
    }

    public List<PurchaseOrder> All()
    {
        lock (_lock) return Read().OrderByDescending(p => p.CreatedAt).ToList();
    }

    public PurchaseOrder? Get(string id)
    {
        lock (_lock) return Read().FirstOrDefault(p => p.Id == id);
    }

    public bool NumberInUse(string poNumber, string? exceptId)
    {
        lock (_lock)
            return Read().Any(p => p.Id != exceptId && string.Equals(p.PoNumber, poNumber, StringComparison.OrdinalIgnoreCase));
    }

    public void Add(PurchaseOrder po)
    {
        lock (_lock)
        {
            var list = Read();
            list.Add(po);
            Write(list);
        }
    }

    public bool Replace(PurchaseOrder po)
    {
        lock (_lock)
        {
            var list = Read();
            var i = list.FindIndex(p => p.Id == po.Id);
            if (i < 0) return false;
            list[i] = po;
            Write(list);
            return true;
        }
    }

    public bool Delete(string id)
    {
        lock (_lock)
        {
            var list = Read();
            if (list.RemoveAll(p => p.Id == id) == 0) return false;
            Write(list);
            return true;
        }
    }
}
