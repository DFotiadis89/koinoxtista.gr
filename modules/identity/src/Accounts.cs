using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;

record Credentials(string Login, string Password);
static class Accounts
{
    public static Guid Subject(this ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public static void MapAccounts(this WebApplication app)
    {
        var group = app.MapGroup("/api");
        group.MapPost("/register", async (Credentials data, IIdentityStore db, PasswordHasher<string> hasher) =>
        {
            var name = Rules.Text(data.Login).ToLowerInvariant();
            if (name.Length < 3 || data.Password?.Length is not (>= 12 and <= 128))
                throw new RuleError("Όνομα τουλάχιστον 3 χαρακτήρων και κωδικός 12–128 χαρακτήρων.");
            if (!await db.Register(name, hasher.HashPassword(name, data.Password))) throw new RuleError("Το όνομα χρησιμοποιείται.", 409);
            return Results.NoContent();
        }).RequireRateLimiting("login");
        group.MapPost("/login", async (Credentials data, HttpContext ctx, IIdentityStore db, PasswordHasher<string> hasher) =>
        {
            var name = Rules.Text(data.Login).ToLowerInvariant();
            var row = await db.Find(name);
            if (row is null || data.Password is null ||
                hasher.VerifyHashedPassword(name, row.Hash, data.Password) == PasswordVerificationResult.Failed)
                return Results.Unauthorized();
            var identity = new ClaimsIdentity(new Claim[] {
                new(ClaimTypes.NameIdentifier, row.Id.ToString()), new(ClaimTypes.Name, name)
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
