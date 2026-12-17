using Npgsql;
using System.Text.Json;

sealed class PostgresCatalog(NpgsqlDataSource data, StorageOptions options) : ICatalogStore, IAsyncDisposable
{
    public ValueTask DisposeAsync() => data.DisposeAsync();

    public async Task Initialize(CatalogSpec spec)
    {
        await using var conn = await data.OpenConnectionAsync();
        await using var tx = await conn.BeginTransactionAsync();
        Migrations.Apply(tx, options.Bootstrap, "catalog", """
            CREATE TABLE IF NOT EXISTS catalog_versions (
                version integer PRIMARY KEY, definition jsonb NOT NULL
            );
            CREATE TABLE IF NOT EXISTS catalog_rows (
                community uuid NOT NULL, version integer NOT NULL REFERENCES catalog_versions(version),
                entity text NOT NULL, id uuid NOT NULL, payload jsonb NOT NULL,
                recorded_at timestamptz NOT NULL DEFAULT now(),
                PRIMARY KEY (community, version, entity, id)
            );
            """, "CREATE INDEX IF NOT EXISTS catalog_chronology ON catalog_rows(community,version,recorded_at,id)");
        var definition = spec.Canonical();
        await using var register = new NpgsqlCommand("""
            INSERT INTO catalog_versions(version, definition) VALUES ($1,$2::jsonb)
            ON CONFLICT (version) DO NOTHING
            """, conn, tx);
        register.Parameters.AddWithValue(spec.Version);
        register.Parameters.AddWithValue(definition);
        await register.ExecuteNonQueryAsync();
        await using var verify = new NpgsqlCommand(
            "SELECT definition::text FROM catalog_versions WHERE version=$1", conn, tx);
        verify.Parameters.AddWithValue(spec.Version);
        if (await verify.ExecuteScalarAsync() is not string saved ||
            JsonSerializer.Deserialize<CatalogSpec>(saved)?.Canonical() != definition)
            throw new InvalidDataException("Catalog version already exists with a different definition. Review migration first.");
        await tx.CommitAsync();
    }

    public async Task<List<CatalogRow>> Read(Guid community, int version)
    {
        await using var cmd = data.CreateCommand("""
            SELECT id, entity, payload::text FROM catalog_rows
            WHERE community=$1 AND version=$2 ORDER BY recorded_at, id
            """);
        cmd.Parameters.AddWithValue(community);
        cmd.Parameters.AddWithValue(version);
        await using var reader = await cmd.ExecuteReaderAsync();
        List<CatalogRow> rows = [];
        while (await reader.ReadAsync())
            rows.Add(new(reader.GetGuid(0), reader.GetString(1),
                JsonSerializer.Deserialize<Dictionary<string,string>>(reader.GetString(2))!));
        return rows;
    }

    public async Task Insert(Guid community, int version, CatalogRow row, IReadOnlyList<(string Table, Guid Id)> links)
    {
        await using var conn = await data.OpenConnectionAsync();
        await using var tx = await conn.BeginTransactionAsync();
        await using var guard = new NpgsqlCommand("SELECT pg_advisory_xact_lock(hashtextextended($1, 0))", conn, tx);
        guard.Parameters.AddWithValue(community.ToString());
        await guard.ExecuteNonQueryAsync();
        await using var count = new NpgsqlCommand(
            "SELECT count(*) FROM catalog_rows WHERE community=$1 AND version=$2", conn, tx);
        count.Parameters.AddWithValue(community);
        count.Parameters.AddWithValue(version);
        if (Convert.ToInt64(await count.ExecuteScalarAsync()) >= 500)
            throw new RuleError("Όριο δοκιμής 500 εγγραφών ανά κοινότητα και έκδοση.", 409);

        foreach (var link in links)
        {
            await using var target = new NpgsqlCommand("""
                SELECT 1 FROM catalog_rows WHERE community=$1 AND version=$2
                AND entity=$3 AND id=$4 FOR KEY SHARE
                """, conn, tx);
            target.Parameters.AddWithValue(community);
            target.Parameters.AddWithValue(version);
            target.Parameters.AddWithValue(link.Table);
            target.Parameters.AddWithValue(link.Id);
            if (await target.ExecuteScalarAsync() is null)
                throw new RuleError("Η σχετική εγγραφή δεν βρέθηκε.");
        }
        await using var cmd = new NpgsqlCommand("""
            INSERT INTO catalog_rows(community,version,entity,id,payload) VALUES ($1,$2,$3,$4,$5::jsonb)
            """, conn, tx);
        cmd.Parameters.AddWithValue(community);
        cmd.Parameters.AddWithValue(version);
        cmd.Parameters.AddWithValue(row.Table);
        cmd.Parameters.AddWithValue(row.Id);
        cmd.Parameters.AddWithValue(JsonSerializer.Serialize(row.Values));
        await cmd.ExecuteNonQueryAsync();
        await tx.CommitAsync();
    }
}
