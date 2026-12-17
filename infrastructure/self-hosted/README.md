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

## Linux with an existing PostgreSQL server

[Production Compose](production.yaml) binds to loopback and expects an external database. Set `KOINO_MAIN` privately. Optionally set `KOINO_CATALOG` for a second PostgreSQL database. For custom definitions mount a private host directory via `KOINO_CONFIG_DIR` and set `KOINO_SCHEMA=/config/catalog.json`. The app user needs read access.

Stop all writers and back up first. From the repository root, use a migration connection with schema privileges for the first two commands. Switch to runtime credentials with read and write access to the application tables before starting the service.

```sh
docker compose -f infrastructure/self-hosted/production.yaml build app
docker compose -f infrastructure/self-hosted/production.yaml run --rm --no-deps app --migrate
docker compose -f infrastructure/self-hosted/production.yaml up -d --wait
curl -fsS http://127.0.0.1:5080/ready
curl -fsS http://127.0.0.1:5080/health/catalog
```

Production disables automatic schema upgrades. Core readiness and catalog availability are separate. A failed initialization of the optional catalog requires a restart after repair. Production sign-in requires HTTPS through a trusted proxy. Keep the service private pending the [public-use review](../../docs/local.md).

[Transfer and rollback](../../docs/recovery.md) · [Offline launch](../../docs/portable.md)
