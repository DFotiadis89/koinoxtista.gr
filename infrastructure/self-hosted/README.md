# self-hosted

Run the [local fixture](../../docs/local.md) from the repository root with Docker Desktop and PowerShell 7.4+. Keep the generated password outside the repository and reuse it with the data volume.

```powershell
$compose = 'infrastructure/self-hosted/compose.yaml'
$local = Join-Path $env:LOCALAPPDATA 'Koinoxtista'
[void][IO.Directory]::CreateDirectory($local)
$secret = Join-Path $local 'postgres-password.txt'
if (!(Test-Path -LiteralPath $secret)) {
    [IO.File]::WriteAllText($secret, [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(32)))
}
docker compose -f $compose up -d --build --wait
curl.exe --fail --retry 8 --retry-connrefused http://127.0.0.1:5080/health
```

Open [the application](http://127.0.0.1:5080/) or run the [HTTP checks](../../tests/integration/README.md). Only loopback HTTP is published. PostgreSQL data and ASP.NET Data Protection keys use separate named volumes. Use `docker compose -f $compose stop` to stop both services.

## Database restore drill

Use a new database name for each drill. Keep backups private. The dump excludes the password file and Data Protection keys. Development keys are stored unencrypted in the local volume.

```powershell
$db = 'restore_' + (Get-Date -Format yyyyMMddHHmmss)
$dump = Join-Path $local "$db.dump"
docker compose -f $compose exec -T db pg_dump -U postgres -Fc -f "/tmp/$db.dump" koinoxtista
docker compose -f $compose cp "db:/tmp/$db.dump" $dump
docker compose -f $compose cp $dump "db:/tmp/$db.copy"
docker compose -f $compose exec -T db createdb -U postgres $db
docker compose -f $compose exec -T db pg_restore -U postgres --exit-on-error -d $db "/tmp/$db.copy"
```

[Boundaries](AGENTS.md) · [Next step](STATUS.md) · [Contracts](../../contracts/README.md)
[Up](../README.md)
