using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using System.Data.Common;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

if (args is ["--probe"])
{
    using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try
    {
        using var response = await client.GetAsync("http://127.0.0.1:8080/ready");
        Environment.ExitCode = response.IsSuccessStatusCode ? 0 : 1;
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { Environment.ExitCode = 1; }
    return;
}
if (args is ["transfer", .. var parameters])
{
    var config = new ConfigurationBuilder().AddEnvironmentVariables().Build();
    await TransferTool.Execute(config, parameters);
    return;
}
var portable = args is ["--portable"];
var migrate = args is ["--migrate"];
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = portable || migrate ? Array.Empty<string>() : args,
    ContentRootPath = portable ? AppContext.BaseDirectory : null
});
if (portable)
{
    builder.Configuration["Storage:Provider"] = "SQLite";
    var dir = Environment.GetEnvironmentVariable("KOINO_PORTABLE_DIR")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Koinoxtista");
    if (!Path.IsPathFullyQualified(dir)) throw new InvalidOperationException("Use an absolute portable directory.");
    Directory.CreateDirectory(dir);
    builder.Configuration["ConnectionStrings:Main"] = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder
        { DataSource = Path.Combine(dir, "community.db") }.ToString();
    builder.WebHost.ConfigureKestrel(server => server.Listen(System.Net.IPAddress.Loopback, 5080));
}
if (migrate) builder.Configuration["Storage:Bootstrap"] = "true";
builder.AddStorage();
builder.Services.AddSingleton(new PasswordHasher<string>(Microsoft.Extensions.Options.Options.Create(
    new PasswordHasherOptions { IterationCount = 210000 })));
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
{
    o.Cookie.Name = "koinoxtista";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Strict;
    o.Cookie.SecurePolicy = (portable || builder.Environment.IsDevelopment())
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
await app.Services.GetRequiredService<ICommunityStore>().Initialize();
if (migrate)
{
    await app.Services.GetRequiredService<ICatalogStore>().Initialize(CatalogApi.ReadDefinition(app.Configuration["Catalog:Path"]));
    await app.DisposeAsync();
    return;
}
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
app.MapGet("/ready", async (ICommunityStore store) =>
{
    try { return Results.StatusCode(await store.Ready() ? 200 : 503); }
    catch (Exception ex) when (ex is DbException or TimeoutException) { return Results.StatusCode(503); }
});
app.MapAccounts();
app.MapCommunities();
await app.MapCatalog();
app.Run();
