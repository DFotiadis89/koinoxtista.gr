static class Ledger
{
    public static bool Post(Community group, Change change)
    {
        if (change.Request == Guid.Empty || change.Cents is <= 0 or > 100_000_000_00L)
            throw new RuleError("Λείπει το αναγνωριστικό ή το ποσό είναι εκτός ορίων.");
        var title = Rules.Text(change.Name);
        var at = DateTimeOffset.UtcNow;
        var lines = change.Action == "expense" ? Expenses.Split(group.Units, change.Cents)
            : new Dictionary<Guid,long> { [group.Find(change.Unit).Id] = -change.Cents };
        var existing = group.Entries.Where(x => x.Request == change.Request).ToList();
        if (existing.Count > 0)
        {
            if (existing.Count != lines.Count || existing.Any(e => e.Description != title ||
                !lines.TryGetValue(e.Unit, out var amount) || e.Cents != amount))
                throw new RuleError("Το ίδιο αναγνωριστικό έχει διαφορετικά στοιχεία.", 409);
            return false;
        }
        foreach (var line in lines)
            group.Entries.Add(new(change.Request, line.Key, title, line.Value, at));
        return true;
    }

    public static Entry[] Visible(Community group, Guid person) =>
        group.Entries.Where(e => person == group.Owner || group.Find(e.Unit).Members.Contains(person)).ToArray();
}
