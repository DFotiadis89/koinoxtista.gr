using System.Globalization;
using System.Text.RegularExpressions;

record ColumnSpec(string Key, string Label, string Kind, bool Required, string? Target);
record TableSpec(string Key, string Label, ColumnSpec[] Fields);
record CatalogRow(Guid Id, string Table, Dictionary<string,string> Values);
record NewRow(int Version, Dictionary<string,string>? Values);

interface ICatalogStore
{
    Task Initialize(CatalogSpec spec);
    Task<List<CatalogRow>> Read(Guid community, int version);
    Task Insert(Guid community, int version, CatalogRow row, IReadOnlyList<(string Table, Guid Id)> links);
}

record CatalogSpec(int Version, TableSpec[] Tables)
{
    // Keystatic omits an empty target when saving an ordinary field.
    public string Canonical()
    {
        Validate();
        return System.Text.Json.JsonSerializer.Serialize(this with {
            Tables = Tables.Select(t => t with {
                Fields = t.Fields.Select(f => f with { Target = f.Target ?? "" }).ToArray()
            }).ToArray()
        });
    }

    public void Validate()
    {
        static void ValidateName(string key, string label, HashSet<string> keys)
        {
            if (key is null || !Regex.IsMatch(key, @"\A[a-z][a-z0-9_]{0,39}\z") ||
                key is "constructor" or "prototype" || !keys.Add(key))
                throw new InvalidDataException($"Invalid or duplicate key {key}");
            Rules.Text(label);
        }
        if (Version < 1 || Tables is not { Length: >= 1 and <= 24 })
            throw new InvalidDataException("Expected a positive version and 1–24 tables");
        if (Tables.Any(t => t is null)) throw new InvalidDataException("Null table");
        HashSet<string> names = [];
        foreach (var t in Tables)
        {
            ValidateName(t.Key, t.Label, names);
            if (t.Fields is not { Length: >= 1 and <= 24 } || t.Fields[0] is not { Kind: "text", Required: true })
                throw new InvalidDataException($"First field of {t.Key} must be required text");
            HashSet<string> fields = [];
            foreach (var f in t.Fields)
            {
                if (f is null) throw new InvalidDataException("Null field");
                ValidateName(f.Key, f.Label, fields);
                if (f.Kind == "reference" ? !Tables.Any(x => x.Key == f.Target)
                    : f.Kind is not ("text" or "date" or "integer") || !string.IsNullOrEmpty(f.Target))
                    throw new InvalidDataException($"Invalid type or target on {t.Key}.{f.Key}");
            }
        }
        // A required cycle cannot be populated when inserts require existing targets.
        HashSet<string> ready = [];
        for (int pass = 0; pass < Tables.Length; pass++)
            foreach (var t in Tables)
                if (t.Fields.Where(f => f.Required && f.Kind == "reference").All(f => ready.Contains(f.Target!)))
                    ready.Add(t.Key);
        if (ready.Count != Tables.Length) throw new InvalidDataException("Required relationship cycle");
    }

    public async Task<CatalogRow> Add(ICatalogStore db, Guid community, string key, NewRow input)
    {
        var (values, links) = ValidateRow(key, input);
        var row = new CatalogRow(Guid.NewGuid(), key, values);
        await db.Insert(community, Version, row, links);
        return row;
    }

    internal (Dictionary<string,string> Values, List<(string Table, Guid Id)> Links)
        ValidateRow(string key, NewRow input)
    {
        if (input.Version != Version) throw new RuleError("Ανανεώστε τη σελίδα.", 409);
        var table = Tables.SingleOrDefault(t => t.Key == key) ?? throw new RuleError("Άγνωστος πίνακας.", 404);
        if (input.Values is null || input.Values.Keys.Any(k => !table.Fields.Any(f => f.Key == k)))
            throw new RuleError("Άγνωστο πεδίο.");
        Dictionary<string,string> values = [];
        List<(string, Guid)> links = [];
        foreach (var f in table.Fields)
        {
            var raw = input.Values.GetValueOrDefault(f.Key)?.Trim();
            if (string.IsNullOrEmpty(raw) && !f.Required) continue;
            var value = Rules.Text(raw);
            switch (f.Kind)
            {
                case "reference":
                    if (!Guid.TryParseExact(value, "D", out var id)) throw new RuleError(f.Label);
                    links.Add((f.Target!, id));
                    value = id.ToString();
                    break;
                case "integer":
                    if (!int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n))
                        throw new RuleError(f.Label);
                    value = n.ToString(CultureInfo.InvariantCulture);
                    break;
                case "date":
                    if (!DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                        throw new RuleError(f.Label);
                    break;
            }
            values[f.Key] = value;
        }
        return (values, links);
    }
}
