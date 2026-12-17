using Npgsql;
using System.Text.Json;

sealed class Store(NpgsqlDataSource db, StorageOptions options) : ICommunityStore, IIdentityStore
{
    public async Task<bool> Ready()
    {
        await using var query = db.CreateCommand("SELECT 1 FROM accounts, communities, access_index LIMIT 0");
        await query.ExecuteNonQueryAsync();
        return true;
    }

    public async Task<bool> Register(string login, string hash)
    {
        await using var cmd = db.CreateCommand(
            "INSERT INTO accounts(id,login,password_hash) VALUES($1,$2,$3) ON CONFLICT DO NOTHING");
        cmd.Parameters.AddWithValue(Guid.NewGuid());
        cmd.Parameters.AddWithValue(login);
        cmd.Parameters.AddWithValue(hash);
        return await cmd.ExecuteNonQueryAsync() == 1;
    }

    public async Task<AccountLogin?> Find(string login)
    {
        await using var cmd = db.CreateCommand("SELECT id,password_hash FROM accounts WHERE login=$1");
        cmd.Parameters.AddWithValue(login);
        await using var row = await cmd.ExecuteReaderAsync();
        return await row.ReadAsync() ? new AccountLogin(row.GetGuid(0), row.GetString(1)) : null;
    }

    public async Task Initialize()
    {

        using var sql = new StreamReader(typeof(Store).Assembly
            .GetManifestResourceStream("Koinoxtista.Persistence.001.sql")!);
        await using var connection = await db.OpenConnectionAsync();
        await using var tx = await connection.BeginTransactionAsync();
        Migrations.Apply(tx, options.Bootstrap, "core", await sql.ReadToEndAsync(),
            "CREATE INDEX IF NOT EXISTS access_by_community ON access_index(community,person)");
        await tx.CommitAsync();
        await Ready();
    }

    public async Task<List<object>> List(Guid person)
    {
        await using var cmd = db.CreateCommand("""
            SELECT id, state->>'Name' FROM communities
            JOIN access_index ON community=id WHERE person=$1 ORDER BY 2,id
            """);
        cmd.Parameters.AddWithValue(person);
        await using var rows = await cmd.ExecuteReaderAsync();
        List<object> result = [];
        while (await rows.ReadAsync()) result.Add(new { id = rows.GetGuid(0), name = rows.GetString(1) });
        return result;
    }

    // One lock per community serializes joins, ballot closing and balance changes.
    public async Task<T> Apply<T>(Guid id, Guid actor, Func<Community,T> operation,
        bool write = false, bool join = false, Community? create = null)
    {
        await using var conn = await db.OpenConnectionAsync();
        await using var tx = await conn.BeginTransactionAsync();
        var state = create;
        if (state is null)
        {
            var sql = "SELECT state::text FROM communities WHERE id=$1"
                + (join ? "" : " AND EXISTS (SELECT 1 FROM access_index WHERE community=$1 AND person=$2)")
                + (write ? " FOR UPDATE" : "");
            await using var read = new NpgsqlCommand(sql, conn, tx);
            read.Parameters.AddWithValue(id);
            if (!join) read.Parameters.AddWithValue(actor);
            if (await read.ExecuteScalarAsync() is not string json) throw new RuleError("Δεν βρέθηκε.", 404);
            state = JsonSerializer.Deserialize<Community>(json)!;
        }
        var result = operation(state);
        if (write)
        {
            await using var save = new NpgsqlCommand(create is null
                ? "UPDATE communities SET state=$2::jsonb WHERE id=$1"
                : "INSERT INTO communities(id,state) VALUES($1,$2::jsonb)", conn, tx);
            save.Parameters.AddWithValue(id);
            save.Parameters.AddWithValue(JsonSerializer.Serialize(state));
            await save.ExecuteNonQueryAsync();
            if (join || create is not null)
            {
                await using var index = new NpgsqlCommand(
                    "INSERT INTO access_index VALUES($1,$2) ON CONFLICT DO NOTHING", conn, tx);
                index.Parameters.AddWithValue(actor);
                index.Parameters.AddWithValue(id);
                await index.ExecuteNonQueryAsync();
            }
        }
        await tx.CommitAsync();
        return result;
    }
}
