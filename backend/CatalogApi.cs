using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;

static class CatalogApi
{
    internal static CatalogSpec ReadDefinition(string? path)
    {
        using Stream stream = string.IsNullOrWhiteSpace(path)
            ? typeof(CatalogApi).Assembly.GetManifestResourceStream("Koinoxtista.catalog.json")!
            : File.OpenRead(path);
        var spec = JsonSerializer.Deserialize<CatalogSpec>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
        }) ?? throw new InvalidDataException("Missing catalog definition");
        spec.Validate();
        return spec;
    }

    public static async Task MapCatalog(this WebApplication app)
    {
        var db = app.Services.GetRequiredService<ICatalogStore>();
        CatalogSpec? active = null;
        try
        {
            var spec = ReadDefinition(app.Configuration["Catalog:Path"]);
            await db.Initialize(spec);
            active = spec;
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or JsonException or RuleError
            or UnauthorizedAccessException or System.Data.Common.DbException or TimeoutException)
        {
            app.Logger.LogError(ex, "Catalog inactive. Check the definition, version and storage.");
        }
        CatalogSpec Current() => active ?? throw new RuleError("Ο κατάλογος δεν είναι διαθέσιμος.", 503);

        app.MapGet("/health/catalog", async () =>
        {
            if (active is null) return Results.StatusCode(503);
            try
            {
                // Empty is reserved and never assigned to a community.
                await db.Read(Guid.Empty, active.Version);
                return Results.StatusCode(200);
            }
            catch (Exception ex) when (ex is System.Data.Common.DbException or TimeoutException)
            {
                return Results.StatusCode(503);
            }
        });
        var api = app.MapGroup("/api/communities/{id:guid}/catalog").RequireAuthorization();
        static async Task Authorize(ICommunityStore store, Guid id, ClaimsPrincipal actor)
        {
            var person = actor.Subject();
            Rules.Require(await store.Apply(id, person, group => group.Owner == person));
        }
        api.MapGet("/", async (Guid id, ICommunityStore store, ClaimsPrincipal actor) =>
        {
            await Authorize(store, id, actor);
            var spec = Current();
            return new { spec, rows = await db.Read(id, spec.Version) };
        });
        api.MapPost("/{table}", async (Guid id, string table, ICommunityStore store, ClaimsPrincipal actor, NewRow row) =>
        {
            await Authorize(store, id, actor);
            var spec = Current();
            return await spec.Add(db, id, table, row);
        });
    }
}
