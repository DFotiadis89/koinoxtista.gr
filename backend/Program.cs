using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Npgsql;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

var builder = WebApplication.CreateBuilder(args);
var connection = builder.Configuration.GetConnectionString("Main")
    ?? throw new InvalidOperationException("Set ConnectionStrings__Main");
builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(connection));
builder.Services.AddSingleton<Store>();
builder.AddCatalog(connection);
builder.Services.AddSingleton(new PasswordHasher<string>(Microsoft.Extensions.Options.Options.Create(
    new PasswordHasherOptions { IterationCount = 210000 })));
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
{
    o.Cookie.Name = "koinoxtista";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Strict;
    o.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    o.ExpireTimeSpan = TimeSpan.FromHours(8);
    o.SlidingExpiration = false;
    o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = 401; return Task.CompletedTask; };
    o.Events.OnRedirectToAccessDenied = c => { c.Response.StatusCode = 403; return Task.CompletedTask; };
});
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    o.AddPolicy("login", c => RateLimitPartition.GetFixedWindowLimiter(
        c.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 12, Window = TimeSpan.FromMinutes(1) }));
});
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 32768);
var app = builder.Build();
await app.Services.GetRequiredService<Store>().Initialize();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.Use(async (c, next) =>
{
    c.Response.Headers.CacheControl = "no-store";
    if (HttpMethods.IsPost(c.Request.Method) && c.Request.Headers["X-Koinoxtista"] != "1")
    {
        c.Response.StatusCode = 403;
        return;
    }
    try { await next(); }
    catch (RuleError e) { await Results.Problem(statusCode: e.Status, detail: e.Message).ExecuteAsync(c); }
});
app.MapGet("/health", () => Results.Ok(new { ready = true }));
app.MapAccounts();
app.MapCommunities();
await app.MapCatalog();
app.Run();
