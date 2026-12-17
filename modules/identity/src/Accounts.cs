using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Npgsql;

record Credentials(string Login, string Password);
static class Accounts
{
    public static Guid Subject(this ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public static void MapAccounts(this WebApplication app)
    {
        var group = app.MapGroup("/api");
        group.MapPost("/register", async (Credentials data, NpgsqlDataSource db, PasswordHasher<string> hasher) =>
        {
            var name = Rules.Text(data.Login).ToLowerInvariant();
            if (name.Length < 3 || data.Password?.Length is not (>= 12 and <= 128))
                throw new RuleError("Όνομα τουλάχιστον 3 χαρακτήρων και κωδικός 12–128 χαρακτήρων.");
            await using var cmd = db.CreateCommand(
                "INSERT INTO accounts VALUES($1,$2,$3) ON CONFLICT DO NOTHING");
            cmd.Parameters.AddWithValue(Guid.NewGuid());
            cmd.Parameters.AddWithValue(name);
            cmd.Parameters.AddWithValue(hasher.HashPassword(name, data.Password));
            if (await cmd.ExecuteNonQueryAsync() != 1) throw new RuleError("Το όνομα χρησιμοποιείται.", 409);
            return Results.NoContent();
        }).RequireRateLimiting("login");
        group.MapPost("/login", async (Credentials data, HttpContext ctx, NpgsqlDataSource db, PasswordHasher<string> hasher) =>
        {
            var name = Rules.Text(data.Login).ToLowerInvariant();
            await using var cmd = db.CreateCommand("SELECT id,password_hash FROM accounts WHERE login=$1");
            cmd.Parameters.AddWithValue(name);
            await using var row = await cmd.ExecuteReaderAsync();
            if (!await row.ReadAsync() || data.Password is null ||
                hasher.VerifyHashedPassword(name, row.GetString(1), data.Password) == PasswordVerificationResult.Failed)
                return Results.Unauthorized();
            var identity = new ClaimsIdentity(new Claim[] {
                new(ClaimTypes.NameIdentifier, row.GetGuid(0).ToString()), new(ClaimTypes.Name, name)
            }, CookieAuthenticationDefaults.AuthenticationScheme);
            await ctx.SignInAsync(new ClaimsPrincipal(identity));
            return Results.NoContent();
        }).RequireRateLimiting("login");
        group.MapPost("/logout", async (HttpContext ctx) =>
        {
            await ctx.SignOutAsync();
            return Results.NoContent();
        }).RequireAuthorization();
    }
}
