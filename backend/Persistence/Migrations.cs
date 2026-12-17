using System.Data.Common;
using Npgsql;

// Append steps only. Version 1 adopts the original unversioned schema.
// The caller owns a single transaction for DDL and the version marker.
static class Migrations
{
    internal static void Apply(DbTransaction tx, bool bootstrap, string component, params string[] steps)
    {
        using var cmd = tx.Connection!.CreateCommand();
        cmd.Transaction = tx;
        void Execute(string sql)
        {
            cmd.CommandText = sql;
            cmd.ExecuteNonQuery();
        }

        // All names and steps are internal constants, never user-supplied SQL.
        if (component is not ("core" or "catalog" or "sqlite"))
            throw new ArgumentException(nameof(component));
        if (bootstrap)
        {
            if (tx is NpgsqlTransaction)
                Execute("SELECT pg_advisory_xact_lock(810425071)");
            Execute("CREATE TABLE IF NOT EXISTS koino_schema(component text PRIMARY KEY, version integer NOT NULL)");
        }
        cmd.CommandText = $"SELECT version FROM koino_schema WHERE component='{component}'";
        var stored = cmd.ExecuteScalar();
        var version = stored is null ? 0 : Convert.ToInt32(stored);
        if (version < 0 || version > steps.Length || (!bootstrap && version != steps.Length))
            throw new InvalidDataException($"Unsupported {component} database version {version}, expected {steps.Length}. Check backups and run --migrate with the correct release.");
        while (version < steps.Length)
        {
            Execute(steps[version]);
            version++;
            Execute($"INSERT INTO koino_schema(component,version) VALUES('{component}',{version}) ON CONFLICT(component) DO UPDATE SET version=excluded.version");
        }
    }
}
