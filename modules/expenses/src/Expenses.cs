static class Expenses
{
    // Largest remainder, with a stable unit ID tie-break.
    public static Dictionary<Guid,long> Split(List<Unit> units, long cents)
    {
        if (cents is <= 0 or > 100_000_000_00L || units.Sum(u => u.Shares) != 1000)
            throw new RuleError("Ελέγξτε το ποσό και το σύνολο χιλιοστών (1000).");
        var amounts = units.ToDictionary(u => u.Id, u => cents * u.Shares / 1000);
        var remaining = (int)(cents - amounts.Values.Sum());
        foreach (var u in units.OrderByDescending(x => cents * x.Shares % 1000)
                               .ThenBy(x => x.Id).Take(remaining))
            amounts[u.Id]++;
        return amounts;
    }
}
