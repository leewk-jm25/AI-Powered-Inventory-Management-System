using System.Text.RegularExpressions;

namespace InventoryManager.Services;

public static class ChatSqlGuard
{
    private static readonly HashSet<string> Tables = new()
    {
        "inventory", "category", "supplier", "movement", "inventory_movement"
    };

    private static readonly HashSet<string> Columns = new()
    {
        "items_id", "sku", "name", "category_id", "quantity", "min_quantity", "price", "barcode", "supplier_id",
        "email", "phone", "country", "address", "lead_time",
        "movement_id", "date", "destination", "type", "status"
    };

    private static readonly HashSet<string> Words = new()
    {
        "select", "distinct", "from", "where", "and", "or", "not", "like", "in", "is", "null", "between",
        "join", "inner", "left", "on", "as", "order", "by", "asc", "desc", "limit", "offset", "group", "having",
        "count", "sum", "avg", "min", "max", "total", "round", "abs", "coalesce", "ifnull", "nullif", "length",
        "lower", "upper", "trim", "substr", "instr", "group_concat", "strftime", "date", "datetime", "julianday",
        "cast", "integer", "real", "text", "case", "when", "then", "else", "end", "exists", "escape", "true", "false"
    };

    private static readonly Regex Literal = new(@"'(?:[^']|'')*'", RegexOptions.Compiled);
    private static readonly Regex Identifier = new(@"[a-z_][a-z0-9_]*", RegexOptions.Compiled);
    private static readonly Regex AllowedChars = new(@"^[a-z0-9_\s.,()=<>!+\-*/%|]*$", RegexOptions.Compiled);
    private static readonly Regex StartsWithSelect = new(@"^\s*select\b", RegexOptions.Compiled);
    private static readonly Regex AliasAfterAs = new(@"\bas\s+([a-z_][a-z0-9_]*)", RegexOptions.Compiled);

    public static (bool Ok, string? Error, string Sql) Validate(string? sql)
    {
        var text = (sql ?? "").Trim();
        if (text.EndsWith(';')) text = text[..^1].TrimEnd();
        if (text.Length == 0) return (false, "The query was empty.", text);
        if (text.Length > 2500) return (false, "The query was too long.", text);

        var scan = Literal.Replace(text.ToLowerInvariant(), " 0 ");
        if (scan.Contains('\'')) return (false, "A text value was not closed with a quote.", text);
        if (scan.Contains(';')) return (false, "Only one statement is allowed.", text);
        if (scan.Contains("--") || scan.Contains("/*") || scan.Contains("*/")) return (false, "Comments are not allowed.", text);
        if (!AllowedChars.IsMatch(scan)) return (false, "The query contains a character that isn't allowed (no quotes around names, no parameters).", text);
        if (!StartsWithSelect.IsMatch(scan)) return (false, "It must be a single SELECT statement.", text);

        var aliases = new HashSet<string>();
        foreach (Match m in AliasAfterAs.Matches(scan))
        {
            var alias = m.Groups[1].Value;
            if (alias == "user" || alias.StartsWith("sqlite_") || Tables.Contains(alias))
                return (false, $"'{alias}' can't be used as a column name.", text);
            aliases.Add(alias);
        }

        foreach (Match m in Identifier.Matches(scan))
        {
            var w = m.Value;
            if (!Words.Contains(w) && !Tables.Contains(w) && !Columns.Contains(w) && !aliases.Contains(w))
                return (false, $"'{w}' isn't allowed. Use only the listed tables and columns, full table names, and no table aliases.", text);
        }
        return (true, null, text);
    }
}
