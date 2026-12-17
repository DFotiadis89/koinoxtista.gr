sealed class RuleError(string message, int status = 400) : Exception(message)
{
    public int Status { get; } = status;
}
static class Rules
{
    public static string Text(string? input)
    {
        if (input?.Trim() is not { Length: > 0 and <= 100 } s || s.Any(char.IsControl))
            throw new RuleError("Συμπληρώστε 1–100 χαρακτήρες.");
        return s;
    }
    public static void Require(bool condition)
    {
        if (!condition) throw new RuleError("Δεν έχετε πρόσβαση.", 403);
    }
}
record Unit(Guid Id, string Name, int Shares, HashSet<Guid> Members);
record Invitation(Guid Unit, DateTimeOffset Expires);
record Entry(Guid Request, Guid Unit, string Description, long Cents, DateTimeOffset At);
record Activity(string Action, DateTimeOffset At, Guid? Actor);
record Proposal(Guid Id, string Title, Guid? Source, int QuorumPercent,
    Dictionary<Guid,Guid[]> Electorate, Dictionary<Guid,Dictionary<Guid,bool>> Votes)
{
    public bool Closed { get; set; }
}
record Change(string Action, string? Name = null, Guid Unit = default, int Shares = 0,
    Guid Proposal = default, int Quorum = 50, bool? Yes = null, long Cents = 0, Guid Request = default);
