using System.Data.Common;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Npgsql;

// Offline operator tool only. No HTTP endpoint exposes ballot or identity data.
static class TransferTool
{
    internal static async Task Execute(IConfiguration config, string[] args)
    {
        if (args is ["inspect", var name])
        {
            var copy = CommunityArchive.Read(name);
            Console.WriteLine(JsonSerializer.Serialize(new { copy.Id, copy.People, copy.State.Owner,
                entries = copy.State.Entries.Count, versions = copy.Catalogs.Select(c => c.Definition.Version) }));
            return;
        }
        var provider = config["Storage:Provider"] ?? "Postgres";
        var sqlite = provider.Equals("SQLite", StringComparison.OrdinalIgnoreCase);
        if (!sqlite && !provider.Equals("Postgres", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Storage provider must be Postgres or SQLite.");
        var main = config.GetConnectionString("Main") ?? throw new InvalidOperationException("Set ConnectionStrings__Main");
        var separate = config.GetConnectionString("Catalog");
        if (sqlite && !string.IsNullOrWhiteSpace(separate))
            throw new InvalidOperationException("SQLite uses one file. Unset ConnectionStrings__Catalog.");
        await using DbConnection db = sqlite
            ? new SqliteConnection(new SqliteConnectionStringBuilder(main) { ForeignKeys = true, Mode = SqliteOpenMode.ReadWrite }.ToString())
            : new NpgsqlConnection(main);
        await db.OpenAsync();
        if (args is ["export", var source, var path])
        {
            var id = Guid.Parse(source);
            var state = JsonSerializer.Deserialize<Community>((string)(await Scalar(db, null,
                sqlite ? "SELECT state FROM communities WHERE id=@p0" : "SELECT state::text FROM communities WHERE id=@p0", id)
                ?? throw new InvalidDataException("No such community")))!;
            state.Invites.Clear();
            var people = state.Units.SelectMany(x => x.Members).Append(state.Owner).Distinct().Order().ToArray();
            await using var catalog = string.IsNullOrWhiteSpace(separate) ? null : new NpgsqlConnection(separate);
            if (catalog != null) await catalog.OpenAsync();
            var slices = await ReadCatalog((DbConnection?)catalog ?? db, id);
            new CommunityArchive(1, id, state, people, slices).Write(path);
            return;
        }
        if (args is ["import", var file, var mapping])
        {
            if (!string.IsNullOrWhiteSpace(separate))
                throw new InvalidOperationException("Import into one database to guarantee atomicity.");
            var archive = CommunityArchive.Read(file);
            var map = JsonSerializer.Deserialize<Dictionary<Guid,Guid>>(await File.ReadAllTextAsync(mapping))!;
            var state = archive.Rebind(map);
            await using var tx = await db.BeginTransactionAsync();
            foreach (var person in map.Values)
                if (await Scalar(db, tx, "SELECT 1 FROM accounts WHERE id=@p0", person) is null)
                    throw new InvalidDataException("Unknown destination account");
            var json = sqlite ? "@p1" : "CAST(@p1 AS jsonb)";
            await ExecuteSql(db, tx, $"INSERT INTO communities(id,state) VALUES(@p0,{json})", archive.Id, JsonSerializer.Serialize(state));
            foreach (var person in map.Values)
                await ExecuteSql(db, tx, "INSERT INTO access_index(person,community) VALUES(@p0,@p1)", person, archive.Id);
            foreach (var slice in archive.Catalogs)
            {
                var v = slice.Definition.Version;
                var definition = slice.Definition.Canonical();
                await ExecuteSql(db, tx, $"INSERT INTO catalog_versions(version,definition) VALUES(@p0,{json}) ON CONFLICT DO NOTHING", v, definition);
                var stored = await Scalar(db, tx, "SELECT CAST(definition AS text) FROM catalog_versions WHERE version=@p0", v);
                if (JsonSerializer.Deserialize<CatalogSpec>((string)stored!)!.Canonical() != definition)
                    throw new InvalidDataException("Conflicting schema version. No records imported.");
                foreach (var row in slice.Rows)
                    await ExecuteSql(db, tx,
                        $"INSERT INTO catalog_rows(community,payload,version,entity,id) VALUES(@p0,{json},@p2,@p3,@p4)",
                        archive.Id, JsonSerializer.Serialize(row.Values), v, row.Table, row.Id);
            }
            await tx.CommitAsync();
            return;
        }
        throw new ArgumentException("Expected export ID FILE, inspect FILE, or import FILE MAP.json");
    }

    static async Task<List<CatalogSlice>> ReadCatalog(DbConnection db, Guid id)
    {
        var order = db is SqliteConnection ? "r.rowid" : "r.recorded_at,r.id";
        await using var query = Command(db, null, """
            SELECT v.version,CAST(v.definition AS text),r.id,r.entity,CAST(r.payload AS text)
            FROM catalog_versions v JOIN catalog_rows r ON v.version=r.version
            WHERE r.community=@p0 ORDER BY v.version,
            """ + order, id);
        await using var reader = await query.ExecuteReaderAsync();
        List<CatalogSlice> slices = [];
        while (await reader.ReadAsync())
        {
            if (slices.Count == 0 || slices[^1].Definition.Version != reader.GetInt32(0))
                slices.Add(new(JsonSerializer.Deserialize<CatalogSpec>(reader.GetString(1))!, []));
            slices[^1].Rows.Add(new(Guid.Parse(reader.GetValue(2).ToString()!), reader.GetString(3),
                JsonSerializer.Deserialize<Dictionary<string,string>>(reader.GetString(4))!));
        }
        return slices;
    }

    static DbCommand Command(DbConnection db, DbTransaction? tx, string text, params object[] values)
    {
        var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = text;
        for (int i = 0; i < values.Length; i++)
        {
            var p = cmd.CreateParameter();
            p.ParameterName = "@p" + i;
            p.Value = db is SqliteConnection && values[i] is Guid id ? id.ToString() : values[i];
            cmd.Parameters.Add(p);
        }
        return cmd;
    }

    static async Task<object?> Scalar(DbConnection db, DbTransaction? tx, string text, params object[] values)
    {
        await using var cmd = Command(db, tx, text, values);
        return await cmd.ExecuteScalarAsync();
    }

    static async Task ExecuteSql(DbConnection db, DbTransaction tx, string text, params object[] values)
    {
        await using var cmd = Command(db, tx, text, values);
        await cmd.ExecuteNonQueryAsync();
    }
}
