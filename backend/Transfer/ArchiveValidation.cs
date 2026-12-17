static class ArchiveValidation
{
    internal static void Validate(ArchiveV1.Document archive)
    {
        if (archive.Format != ArchiveV1.Version || archive.Id == Guid.Empty)
            throw new InvalidDataException("Unknown format or missing community ID.");

        var state = archive.State;
        if (state.Invites.Count != 0 || Rules.Text(state.Name) != state.Name)
            throw new InvalidDataException("Invalid community name or pending invitations.");

        var people = archive.People.ToHashSet();
        if (people.Contains(Guid.Empty) || people.Count != archive.People.Length)
            throw new InvalidDataException("Invalid or duplicate person.");

        var units = new Dictionary<Guid, Unit>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int shares = 0;
        foreach (var u in state.Units)
        {
            if (u is null || u.Id == Guid.Empty || Rules.Text(u.Name) != u.Name || !names.Add(u.Name) ||
                u.Shares <= 0 || u.Shares > 1000 - shares)
                throw new InvalidDataException("Invalid unit, name or shares.");
            shares += u.Shares;
            var members = u.Members.ToHashSet();
            if (members.Count != u.Members.Length || !units.TryAdd(u.Id, new(u.Id, u.Name, u.Shares, members)))
                throw new InvalidDataException("Duplicate unit or membership.");
        }
        if (!people.SetEquals(units.Values.SelectMany(u => u.Members).Append(state.Owner)))
            throw new InvalidDataException("Community access list mismatch.");

        foreach (var a in state.History)
            if (a is null || a.At == default || Rules.Text(a.Action) != a.Action ||
                (a.Action == "vote" ? a.Actor != null : a.Actor is not Guid actor || !people.Contains(actor)))
                throw new InvalidDataException("Invalid audit entry or actor.");

        ValidateLedger(state.Entries, units);
        ValidateProposals(state.Proposals, units);
        ValidateCatalogs(archive.Catalogs);
    }

    static void ValidateLedger(ArchiveV1.Entry[] entries, Dictionary<Guid, Unit> units)
    {
        foreach (var e in entries)
            if (e is null || e.Request == Guid.Empty || !units.ContainsKey(e.Unit) || e.At == default ||
                Rules.Text(e.Description) != e.Description || e.Cents is < -10_000_000_000L or > 10_000_000_000L)
                throw new InvalidDataException("Invalid ledger entry.");

        var allocation = units.Values.ToList();
        foreach (var request in entries.GroupBy(e => e.Request))
        {
            var first = request.First();
            if (first.Cents < 0 && request.Count() == 1) continue; // One payment.
            if (request.Count() != units.Count || request.Select(e => e.Unit).Distinct().Count() != units.Count ||
                request.Any(e => e.Cents < 0 || e.Description != first.Description || e.At != first.At))
                throw new InvalidDataException("Inconsistent financial request.");

            // Format 1 has fixed shares. Tiny charges can legitimately allocate zero cents to a unit.
            var expected = Expenses.Split(allocation, request.Sum(e => e.Cents));
            if (request.Any(e => e.Cents != expected[e.Unit]))
                throw new InvalidDataException("Expense allocation does not reconcile.");
        }
    }

    static void ValidateProposals(ArchiveV1.Proposal[] proposals, Dictionary<Guid, Unit> units)
    {
        HashSet<Guid> ids = [];
        foreach (var p in proposals)
        {
            if (p is null || p.Id == Guid.Empty || !ids.Add(p.Id) || Rules.Text(p.Title) != p.Title ||
                p.QuorumPercent is < 1 or > 100 || p.Electorate.Count == 0 ||
                (p.Source is Guid source && !p.Electorate.ContainsKey(source)))
                throw new InvalidDataException("Invalid proposal, source or quorum.");

            // A proposal can predate additional units and members.
            foreach (var (unit, voters) in p.Electorate)
            {
                if (!units.TryGetValue(unit, out var u) || voters is not { Length: > 0 } ||
                    voters.Length != voters.Distinct().Count() || !u.Members.IsSupersetOf(voters))
                    throw new InvalidDataException("Invalid electorate.");
            }
            foreach (var (unit, ballots) in p.Votes)
                if (ballots is null || !p.Electorate.TryGetValue(unit, out var voters) ||
                    !voters.ToHashSet().IsSupersetOf(ballots.Keys))
                    throw new InvalidDataException("Ballot outside the frozen electorate.");
        }
    }

    static void ValidateCatalogs(ArchiveV1.Catalog[] catalogs)
    {
        HashSet<int> versions = [];
        foreach (var slice in catalogs)
        {
            if (slice is null || !versions.Add(slice.Definition.Version) ||
                slice.Definition.Tables.Any(t => t is null || t.Fields.Any(f => f is null)) ||
                slice.Rows.Any(r => r is null))
                throw new InvalidDataException("Invalid catalog or duplicate version.");
            var spec = ArchiveMapping.ToSpec(slice.Definition);
            spec.Validate();
            var keys = slice.Rows.Select(r => (r.Table, r.Id)).ToHashSet();
            if (keys.Count != slice.Rows.Length || keys.Count > 500) throw new InvalidDataException("Invalid row count");
            foreach (var row in slice.Rows)
            {
                if (row.Id == Guid.Empty) throw new InvalidDataException("Empty row ID");
                var (values, links) = spec.ValidateRow(row.Table, new(spec.Version, row.Values));
                if (values.Count != row.Values.Count || values.Any(pair => row.Values[pair.Key] != pair.Value))
                    throw new InvalidDataException("Noncanonical catalog value");
                if (links.Any(link => !keys.Contains(link)))
                    throw new InvalidDataException("Dangling catalog reference");
            }
        }
    }
}
