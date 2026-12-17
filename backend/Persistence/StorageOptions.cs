using Microsoft.Data.Sqlite;
using Npgsql;

record StorageOptions(bool Bootstrap);

static class StorageRegistration
{
    public static void AddStorage(this WebApplicationBuilder builder)
    {
        var config = builder.Configuration;
        var provider = config["Storage:Provider"] ?? "Postgres";
        var connection = config.GetConnectionString("Main");
        var catalog = config.GetConnectionString("Catalog");
        var services = builder.Services;
        var options = new StorageOptions(config.GetValue("Storage:Bootstrap", true));
        services.AddSingleton(options);
        if (provider.Equals("SQLite", StringComparison.OrdinalIgnoreCase))
        {
            if (!string.IsNullOrWhiteSpace(catalog))
                throw new InvalidOperationException("SQLite uses one file. Unset ConnectionStrings__Catalog.");
            var sqlite = new SqliteConnectionStringBuilder(connection ?? "Data Source=koinoxtista.db")
            { ForeignKeys = true };
            if (sqlite.Mode == SqliteOpenMode.Memory || sqlite.DataSource is "" or ":memory:")
                throw new InvalidOperationException("Select a persistent SQLite file.");
            services.AddSingleton(new SqliteStore(sqlite.ToString(), options));
            services.AddSingleton<ICommunityStore>(s => s.GetRequiredService<SqliteStore>());
            services.AddSingleton<IIdentityStore>(s => s.GetRequiredService<SqliteStore>());
            services.AddSingleton<ICatalogStore>(s => s.GetRequiredService<SqliteStore>());
            return;
        }
        if (!provider.Equals("Postgres", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Storage provider must be Postgres or SQLite.");
        if (string.IsNullOrWhiteSpace(connection)) throw new InvalidOperationException("Set ConnectionStrings__Main");
        services.AddSingleton(_ => NpgsqlDataSource.Create(connection));
        services.AddSingleton<Store>();
        services.AddSingleton<ICommunityStore>(s => s.GetRequiredService<Store>());
        services.AddSingleton<IIdentityStore>(s => s.GetRequiredService<Store>());
        services.AddSingleton<ICatalogStore>(_ =>
            new PostgresCatalog(NpgsqlDataSource.Create(string.IsNullOrWhiteSpace(catalog) ? connection : catalog), options));
    }
}
