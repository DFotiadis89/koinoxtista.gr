static class Audit
{
    public static void Record(Community group, string action, Guid person)
    {
        group.History.Add(new(action, DateTimeOffset.UtcNow, action == "vote" ? null : person));
    }
}
