namespace CoreBridge.Infrastructure.Intake;

/// <summary>Parser CSV mínimo con soporte de comillas dobles ("" escape) y comas/saltos dentro de celdas citadas.</summary>
public static class IntakeCsvReader
{
    public static List<Dictionary<string, string>> Read(string path)
    {
        var rows = ParseRows(File.ReadAllText(path));
        if (rows.Count == 0)
            return [];
        var headers = rows[0].Select(h => h.Trim().ToLowerInvariant()).ToList();
        var result = new List<Dictionary<string, string>>();
        foreach (var row in rows.Skip(1))
        {
            if (row.All(string.IsNullOrWhiteSpace))
                continue;
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < headers.Count; i++)
                dict[headers[i]] = i < row.Count ? row[i].Trim() : string.Empty;
            dict["__row"] = (result.Count + 2).ToString(System.Globalization.CultureInfo.InvariantCulture);
            result.Add(dict);
        }
        return result;
    }

    private static List<List<string>> ParseRows(string text)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var cell = new System.Text.StringBuilder();
        var inQuotes = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                    else inQuotes = false;
                }
                else cell.Append(c);
            }
            else if (c == '"' && cell.Length == 0) inQuotes = true;
            else if (c == ',') { row.Add(cell.ToString()); cell.Clear(); }
            else if (c == '\n')
            {
                row.Add(cell.ToString()); cell.Clear();
                rows.Add(row); row = [];
            }
            else if (c != '\r') cell.Append(c);
        }
        if (cell.Length > 0 || row.Count > 0)
        {
            row.Add(cell.ToString());
            rows.Add(row);
        }
        return rows;
    }
}
