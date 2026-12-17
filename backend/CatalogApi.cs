using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using Npgsql;

static class CatalogApi
{
    public static void AddCatalog(this WebApplicationBuilder builder, string fallback)
    {
        var connection = builder.Configuration.GetConnectionString("Catalog");
        builder.Services.AddSingleton<ICatalogStore>(_ =>
            new PostgresCatalog(NpgsqlDataSource.Create(string.IsNullOrWhiteSpace(connection) ? fallback : connection)));
    }

    public static async Task MapCatalog(this WebApplication app)
    {
        using var stream = typeof(CatalogApi).Assembly.GetManifestResourceStream("Koinoxtista.catalog.json")!;
        var spec = JsonSerializer.Deserialize<CatalogSpec>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
        }) ?? throw new InvalidDataException("Missing catalog definition");
        spec.Validate();
        var db = app.Services.GetRequiredService<ICatalogStore>();
        await db.Initialize(spec);

        var api = app.MapGroup("/api/communities/{id:guid}/catalog").RequireAuthorization();
        static async Task Authorize(Store store, Guid id, ClaimsPrincipal actor)
        {
            var person = actor.Subject();
            Rules.Require(await store.Apply(id, person, group => group.Owner == person));
        }
        api.MapGet("/", async (Guid id, Store store, ClaimsPrincipal actor) =>
        {
            await Authorize(store, id, actor);
            return new { spec, rows = await db.Read(id, spec.Version) };
        });
        api.MapPost("/{table}", async (Guid id, string table, Store store, ClaimsPrincipal actor, NewRow row) =>
        {
            await Authorize(store, id, actor);
            return await spec.Add(db, id, table, row);
        });
    }
}
