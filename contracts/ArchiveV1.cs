// The format-1 JSON shape is independent of database revisions and live domain types.
// Keep every nested record here so new domain fields cannot silently enter the ZIP.
static class ArchiveV1
{
    internal const int Version = 1;
    internal sealed record Document(int Format, Guid Id, State State, Guid[] People, Catalog[] Catalogs);
    internal sealed record State(string Name, Guid Owner, Unit[] Units,
        Dictionary<string, System.Text.Json.JsonElement> Invites, Proposal[] Proposals,
        Entry[] Entries, Activity[] History);
    internal sealed record Unit(Guid Id, string Name, int Shares, Guid[] Members);
    internal sealed record Entry(Guid Request, Guid Unit, string Description, long Cents, DateTimeOffset At);
    internal sealed record Activity(string Action, DateTimeOffset At, Guid? Actor);
    internal sealed record Proposal(Guid Id, string Title, Guid? Source, int QuorumPercent,
        Dictionary<Guid, Guid[]> Electorate, Dictionary<Guid, Dictionary<Guid, bool>> Votes, bool Closed);

    internal sealed record Catalog(Definition Definition, Row[] Rows);
    internal sealed record Definition(int Version, Table[] Tables);
    internal sealed record Table(string Key, string Label, Field[] Fields);
    internal sealed record Field(string Key, string Label, string Kind, bool Required, string? Target = null);
    internal sealed record Row(Guid Id, string Table, Dictionary<string, string> Values);
}
