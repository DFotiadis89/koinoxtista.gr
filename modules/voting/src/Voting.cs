static class Voting
{
    public static void Cast(Proposal poll, Guid unit, Guid actor, bool yes)
    {
        if (poll.Closed) throw new RuleError("Η ψηφοφορία έκλεισε.", 409);
        Rules.Require(poll.Electorate.TryGetValue(unit, out var members) && members.Contains(actor));
        if (!poll.Votes.TryGetValue(unit, out var votes)) poll.Votes[unit] = votes = [];
        votes[actor] = yes;
    }

    public static (int Yes, int No, int Needed, string Outcome) Count(Proposal poll)
    {
        var yes = 0;
        var no = 0;
        foreach (var votes in poll.Votes.Values)
        {
            var margin = votes.Values.Sum(v => v ? 1 : -1);
            if (margin > 0) yes++;
            if (margin < 0) no++;
        }
        var needed = (poll.Electorate.Count * poll.QuorumPercent + 99) / 100;
        var outcome = !poll.Closed ? "Ανοιχτή" : yes + no < needed ? "Χωρίς απαρτία"
            : yes > no ? "Εγκρίθηκε" : "Δεν εγκρίθηκε";
        return (yes, no, needed, outcome);
    }

    public static object View(Proposal poll, Guid person)
    {
        var tally = Count(poll);
        return new {
            poll.Id, poll.Title, poll.Source, poll.Closed, poll.QuorumPercent,
            tally.Yes, tally.No, tally.Needed, tally.Outcome,
            eligible = poll.Electorate.Where(x => x.Value.Contains(person)).Select(x => new {
                unit = x.Key,
                choice = poll.Votes.TryGetValue(x.Key, out var votes) && votes.TryGetValue(person, out var v)
                    ? (bool?)v : null
            })
        };
    }
}
