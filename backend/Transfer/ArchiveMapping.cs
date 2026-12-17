record CatalogSlice(CatalogSpec Definition, List<CatalogRow> Rows);

static class ArchiveMapping
{
    internal static ArchiveV1.Document Export(Guid id, Community group, List<CatalogSlice> catalogs)
    {
        var people = group.Units.SelectMany(u => u.Members).Append(group.Owner).Distinct().Order().ToArray();
        // Keep the original empty Invites object without exposing pending tokens or changing the source.
        var state = new ArchiveV1.State(group.Name, group.Owner,
            group.Units.Select(u => new ArchiveV1.Unit(u.Id, u.Name, u.Shares, [.. u.Members])).ToArray(),
            [],
            group.Proposals.Select(p => new ArchiveV1.Proposal(p.Id, p.Title, p.Source, p.QuorumPercent,
                p.Electorate, p.Votes, p.Closed)).ToArray(),
            group.Entries.Select(e => new ArchiveV1.Entry(e.Request, e.Unit, e.Description, e.Cents, e.At)).ToArray(),
            group.History.Select(a => new ArchiveV1.Activity(a.Action, a.At, a.Actor)).ToArray());
        return new(ArchiveV1.Version, id, state, people, catalogs.Select(ExportCatalog).ToArray());
    }

    static ArchiveV1.Catalog ExportCatalog(CatalogSlice slice)
    {
        var tables = slice.Definition.Tables.Select(t => new ArchiveV1.Table(t.Key, t.Label,
            t.Fields.Select(f => new ArchiveV1.Field(f.Key, f.Label, f.Kind, f.Required, f.Target)).ToArray()));
        return new(new(slice.Definition.Version, tables.ToArray()),
            slice.Rows.Select(r => new ArchiveV1.Row(r.Id, r.Table, r.Values)).ToArray());
    }

    internal static CatalogSpec ToSpec(ArchiveV1.Definition definition) =>
        new(definition.Version, definition.Tables.Select(t => new TableSpec(t.Key, t.Label,
            t.Fields.Select(f => new ColumnSpec(f.Key, f.Label, f.Kind, f.Required, f.Target)).ToArray())).ToArray());

    internal static Community Rebind(this ArchiveV1.Document archive, Dictionary<Guid, Guid> map)
    {
        if (archive.People.Length != map.Count || !archive.People.All(map.ContainsKey) ||
            map.Values.Contains(Guid.Empty) || map.Values.Distinct().Count() != map.Count)
            throw new InvalidDataException("Supply exactly one distinct local account per source account.");

        var state = archive.State;
        Guid Person(Guid id) => map[id];
        return new Community {
            Name = state.Name, Owner = Person(state.Owner),
            Units = state.Units.Select(u => new Unit(u.Id, u.Name, u.Shares, u.Members.Select(Person).ToHashSet())).ToList(),
            Entries = state.Entries.Select(e => new Entry(e.Request, e.Unit, e.Description, e.Cents, e.At)).ToList(),
            History = state.History.Select(a => new Activity(a.Action, a.At, a.Actor is Guid id ? Person(id) : null)).ToList(),
            Proposals = state.Proposals.Select(p => new Proposal(p.Id, p.Title, p.Source, p.QuorumPercent,
                p.Electorate.ToDictionary(e => e.Key, e => e.Value.Select(Person).ToArray()),
                p.Votes.ToDictionary(v => v.Key, v => v.Value.ToDictionary(b => Person(b.Key), b => b.Value)))
                { Closed = p.Closed }).ToList()
        };
    }
}
