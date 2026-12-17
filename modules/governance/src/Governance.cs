static class Governance
{
    public static Proposal Open(Community group, Guid actor, Change input)
    {
        Guid? source = input.Unit == Guid.Empty ? null : input.Unit;
        Rules.Require(source is null ? actor == group.Owner : group.Find(source.Value).Members.Contains(actor));
        if (input.Quorum is < 1 or > 100) throw new RuleError("Απαρτία 1–100%.");
        if (group.Units.Count == 0 || group.Units.Any(x => x.Members.Count == 0))
            throw new RuleError("Χρειάζεται τουλάχιστον ένα μέλος σε κάθε ιδιοκτησία.");
        return new(Guid.NewGuid(), Rules.Text(input.Name), source, input.Quorum,
            group.Units.ToDictionary(x => x.Id, x => x.Members.ToArray()), []);
    }
}
