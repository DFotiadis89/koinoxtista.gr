using Microsoft.Data.Sqlite;
using System.Text.Json;

sealed class SqliteStore(string connection, StorageOptions options) : ICommunityStore, IIdentityStore, ICatalogStore
{
    // Commands share a transaction. BEGIN IMMEDIATE serializes read/modify/write across processes.
    internal static SqliteCommand Sql(SqliteTransaction tx, string text, params object[] args)
    {
        var cmd = tx.Connection!.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = text;
        for (int i = 0; i < args.Length; i++)
            cmd.Parameters.AddWithValue("$p" + i, args[i] is Guid id ? id.ToString() : args[i]);
        return cmd;
    }

    private async Task<T> Run<T>(bool write, Func<SqliteTransaction,T> operation)
    {
        await using var db = new SqliteConnection(connection);
        await db.OpenAsync();
        using var tx = db.BeginTransaction(deferred: !write);
        var result = operation(tx);
        tx.Commit();
        return result;
    }

    public async Task Initialize()
    {
        await Run(options.Bootstrap, tx =>
        {
            Migrations.Apply(tx, options.Bootstrap, "sqlite", """
                CREATE TABLE IF NOT EXISTS accounts(id TEXT PRIMARY KEY, login TEXT NOT NULL UNIQUE, password_hash TEXT NOT NULL);
                CREATE TABLE IF NOT EXISTS communities(id TEXT PRIMARY KEY, state TEXT NOT NULL CHECK(json_valid(state)));
                CREATE TABLE IF NOT EXISTS access_index(person TEXT NOT NULL REFERENCES accounts(id),
                    community TEXT NOT NULL REFERENCES communities(id), PRIMARY KEY(person,community));
                CREATE TABLE IF NOT EXISTS catalog_versions(version INTEGER PRIMARY KEY, definition TEXT NOT NULL);
                CREATE TABLE IF NOT EXISTS catalog_rows(community TEXT NOT NULL REFERENCES communities(id),
                    version INTEGER NOT NULL REFERENCES catalog_versions(version), entity TEXT NOT NULL,
                    id TEXT NOT NULL, payload TEXT NOT NULL, PRIMARY KEY(community,version,entity,id));
                """, "CREATE INDEX IF NOT EXISTS access_by_community ON access_index(community,person)");
            return true;
        });
        await Ready();
    }

    public Task<bool> Ready() => Run(false, tx =>
    {
        using var cmd = Sql(tx, "SELECT 1 FROM accounts, communities, access_index LIMIT 0");
        cmd.ExecuteScalar();
        return true;
    });

    public Task<bool> Register(string login, string hash) => Run(true, tx =>
    {
        using var cmd = Sql(tx, "INSERT INTO accounts VALUES($p0,$p1,$p2) ON CONFLICT DO NOTHING", Guid.NewGuid(), login, hash);
        return cmd.ExecuteNonQuery() == 1;
    });

    public Task<AccountLogin?> Find(string login) => Run<AccountLogin?>(false, tx =>
    {
        using var cmd = Sql(tx, "SELECT id,password_hash FROM accounts WHERE login=$p0", login);
        using var row = cmd.ExecuteReader();
        return row.Read() ? new AccountLogin(Guid.Parse(row.GetString(0)), row.GetString(1)) : null;
    });

    public Task<List<object>> List(Guid person) => Run(false, tx =>
    {
        using var cmd = Sql(tx, """
            SELECT id,json_extract(state,'$.Name') FROM communities
            JOIN access_index ON community=id WHERE person=$p0 ORDER BY 2,id
            """, person);
        using var rows = cmd.ExecuteReader();
        List<object> result = [];
        while (rows.Read()) result.Add(new { id = rows.GetString(0), name = rows.GetString(1) });
        return result;
    });

    public Task<T> Apply<T>(Guid id, Guid actor, Func<Community,T> operation,
        bool write = false, bool join = false, Community? create = null) => Run(write, tx =>
    {
        var state = create;
        if (state is null)
        {
            using var read = Sql(tx, """
                SELECT state FROM communities WHERE id=$p0 AND
                ($p1=1 OR EXISTS(SELECT 1 FROM access_index WHERE community=$p0 AND person=$p2))
                """, id, join ? 1 : 0, actor);
            if (read.ExecuteScalar() is not string json) throw new RuleError("Δεν βρέθηκε.", 404);
            state = JsonSerializer.Deserialize<Community>(json)!;
        }
        var result = operation(state);
        if (!write) return result;
        using var save = Sql(tx, create is null
            ? "UPDATE communities SET state=$p1 WHERE id=$p0"
            : "INSERT INTO communities VALUES($p0,$p1)", id, JsonSerializer.Serialize(state));
        save.ExecuteNonQuery();
        if (join || create is not null)
        {
            using var index = Sql(tx, "INSERT INTO access_index VALUES($p0,$p1) ON CONFLICT DO NOTHING", actor, id);
            index.ExecuteNonQuery();
        }
        return result;
    });

    public Task Initialize(CatalogSpec spec) => Run(true, tx =>
    {
        var definition = spec.Canonical();
        using var add = Sql(tx, "INSERT INTO catalog_versions VALUES($p0,$p1) ON CONFLICT DO NOTHING", spec.Version, definition);
        add.ExecuteNonQuery();
        using var query = Sql(tx, "SELECT definition FROM catalog_versions WHERE version=$p0", spec.Version);
        if (query.ExecuteScalar() is not string saved || JsonSerializer.Deserialize<CatalogSpec>(saved)?.Canonical() != definition)
            throw new InvalidDataException("Catalog definition conflicts with an existing version");
        return true;
    });

    public Task<List<CatalogRow>> Read(Guid community, int version) => Run(false, tx =>
    {
        using var cmd = Sql(tx, """
            SELECT id,entity,payload FROM catalog_rows WHERE community=$p0 AND version=$p1 ORDER BY rowid
            """, community, version);
        using var rows = cmd.ExecuteReader();
        List<CatalogRow> result = [];
        while (rows.Read()) result.Add(new(Guid.Parse(rows.GetString(0)), rows.GetString(1),
            JsonSerializer.Deserialize<Dictionary<string,string>>(rows.GetString(2))!));
        return result;
    });

    public Task Insert(Guid community, int version, CatalogRow row, IReadOnlyList<(string Table, Guid Id)> links) =>
        Run(true, tx =>
        {
            using var count = Sql(tx, "SELECT count(*) FROM catalog_rows WHERE community=$p0 AND version=$p1", community, version);
            if (Convert.ToInt64(count.ExecuteScalar()) >= 500) throw new RuleError("Όριο 500 εγγραφών.", 409);
            foreach (var link in links)
            {
                using var check = Sql(tx, """
                    SELECT 1 FROM catalog_rows WHERE community=$p0 AND version=$p1 AND entity=$p2 AND id=$p3
                    """, community, version, link.Table, link.Id);
                if (check.ExecuteScalar() is null) throw new RuleError("Η σχετική εγγραφή δεν βρέθηκε.");
            }
            using var insert = Sql(tx, "INSERT INTO catalog_rows VALUES($p0,$p1,$p2,$p3,$p4)",
                community, version, row.Table, row.Id, JsonSerializer.Serialize(row.Values));
            return insert.ExecuteNonQuery();
        });
}
