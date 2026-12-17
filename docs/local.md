# Local Codex handover

Target a disposable local environment. See [verification status](../tests/integration/STATUS.md). Keep the public domain disconnected.

1. From the repository root, use .NET 10, Node 24 LTS and PostgreSQL 16 or newer.
2. Run `npm --prefix clients/web ci` using the committed lockfile. Run `npm --prefix clients/web run build`.
3. Copy the contents of `clients/web/dist/` into `backend/wwwroot/` before publishing. Only generated static assets belong there.
4. Run `dotnet build backend/Koinoxtista.csproj` and `dotnet run --project tests/integration/Checks.csproj`.
5. Set `ConnectionStrings__Main` to a private PostgreSQL connection string for a fresh database. The application creates tables on startup.
6. For loopback HTTP only, set `ASPNETCORE_ENVIRONMENT=Development`. Run `dotnet run --project backend --urls http://127.0.0.1:5080`.
7. Open the root page and check `/health`. Use a second browser profile for the member.

## Container experiment

Build Astro in a Node stage, copy dist into backend/wwwroot, then publish the backend with the repository root as build context.
Use the ASP.NET 10 runtime and a private PostgreSQL service. Persist database and Data Protection keys.
Test a clean boot, restart, backup and restore. Keep local secrets outside the repository.

## Fixture

Register two accounts. Create Ακτή with units 001 and 002 at 600 and 400 shares.
Invite each account to one unit, including the owner. Join through the community menu.
Open one proposal from each direction. Refresh the second browser after changes.
Check a €10.01 charge splits €6.01 and €4.00. Post a €4 payment to 002 and compare each export in Calc and Collabora.
Create a second community and confirm direct requests from a nonmember fail, including ODS downloads.

## Before public use

Review registration, recovery, membership revocation, voting privacy, proxy configuration and abuse limits.
Rehearse [upgrades and recovery](recovery.md) against representative backups and expected load. The current snapshot store rewrites a whole community per change.
Ballots are stored by person. This is a local prototype without secret voting or certified accounting.
