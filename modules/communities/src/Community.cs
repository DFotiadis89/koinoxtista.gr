sealed class Community
{
    public required string Name { get; init; }
    public required Guid Owner { get; init; }
    public List<Unit> Units { get; init; } = [];
    public Dictionary<string,Invitation> Invites { get; init; } = [];
    public List<Proposal> Proposals { get; init; } = [];
    public List<Entry> Entries { get; init; } = [];
    public List<Activity> History { get; init; } = [];

    public Unit Find(Guid id) => Units.SingleOrDefault(u => u.Id == id)
        ?? throw new RuleError("Άγνωστη ιδιοκτησία.");
    public void AddUnit(string? name, int shares)
    {
        var label = Rules.Text(name);
        if (shares <= 0 || Units.Sum(x => x.Shares) + (long)shares > 1000)
            throw new RuleError("Τα χιλιοστά πρέπει να είναι θετικά και συνολικά έως 1000.");
        if (Units.Any(x => StringComparer.OrdinalIgnoreCase.Equals(x.Name, label)))
            throw new RuleError("Η ιδιοκτησία υπάρχει ήδη.");
        Units.Add(new(Guid.NewGuid(), label, shares, []));
    }
}
