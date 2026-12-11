using System.Text.RegularExpressions;

namespace InventoryManager.Services;

public static class SqlGuard
{
    private static readonly HashSet<string> Tables = new() { "inventory", "category", "supplier" };

    private static readonly HashSet<string> Columns = new()
    {
        "items_id", "sku", "name", "category_id", "quantity", "min_quantity", "price", "barcode", "supplier_id",
        "email", "phone", "country", "address", "lead_time"
    };

    private static readonly HashSet<string> Words = new()
    {
        "select", "distinct", "from", "where", "and", "or", "not", "like", "in", "is", "null", "between",
        "join", "inner", "left", "on", "order", "by", "asc", "desc", "limit", "offset", "group", "having",
        "count", "sum", "avg", "min", "max", "lower", "upper", "coalesce", "ifnull", "length", "abs", "round",
        "instr", "trim", "substr", "exists", "case", "when", "then", "else", "end", "escape", "true", "false"
    };

    private static readonly Regex Literal = new(@"'(?:[^']|'')*'", RegexOptions.Compiled);
    private static readonly Regex Identifier = new(@"[a-z_][a-z0-9_]*", RegexOptions.Compiled);
    private static readonly Regex AllowedChars = new(@"^[a-z0-9_\s.,()=<>!+\-*/%|]*$", RegexOptions.Compiled);
    private static readonly Regex StartsCorrectly =
        new(@"^\s*select\s+(distinct\s+)?(inventory\s*\.\s*)?items_id\b", RegexOptions.Compiled);
    private static readonly Regex FromInventory = new(@"\bfrom\s+inventory\b", RegexOptions.Compiled);

    public static (bool Ok, string? Error, string Sql) Validate(string? sql)
    {
        var text = (sql ?? "").Trim();
        if (text.EndsWith(';')) text = text[..^1].TrimEnd();
        if (text.Length == 0) return (false, "The query was empty.", text);
        if (text.Length > 1500) return (false, "The query was too long.", text);

        var scan = Literal.Replace(text.ToLowerInvariant(), " 0 ");
        if (scan.Contains('\'')) return (false, "A text value was not closed with a quote.", text);
        if (scan.Contains(';')) return (false, "Only one statement is allowed.", text);
        if (scan.Contains("--") || scan.Contains("/*") || scan.Contains("*/")) return (false, "Comments are not allowed.", text);
        if (!AllowedChars.IsMatch(scan)) return (false, "The query contains a character that isn't allowed (no quotes around names, no aliases, no parameters).", text);
        if (!StartsCorrectly.IsMatch(scan)) return (false, "It must start with SELECT inventory.items_id.", text);
        if (!FromInventory.IsMatch(scan)) return (false, "It must select FROM inventory.", text);

        foreach (Match m in Identifier.Matches(scan))
        {
            var w = m.Value;
            if (!Words.Contains(w) && !Tables.Contains(w) && !Columns.Contains(w))
                return (false, $"'{w}' isn't allowed. Use only the listed tables and columns, full table names, and no aliases.", text);
        }
        return (true, null, text);
    }
}
