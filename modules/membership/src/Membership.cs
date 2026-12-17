using System.Security.Cryptography;
using System.Text;

static class Membership
{
    static string Hash(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

    public static string Invite(Community group, Guid unit)
    {
        group.Find(unit);
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        group.Invites[Hash(token)] = new(unit, DateTimeOffset.UtcNow.AddDays(1));
        return token;
    }

    public static void Join(Community group, Guid person, string? token)
    {
        if (token?.Length != 48 || !group.Invites.Remove(Hash(token), out var invite)
            || invite.Expires <= DateTimeOffset.UtcNow)
            throw new RuleError("Άκυρη ή ληγμένη πρόσκληση.", 403);
        group.Find(invite.Unit).Members.Add(person);
    }
}
