# Koinoxtista host

[Program.cs](Program.cs) starts one ASP.NET Core process. [CommunityApi.cs](CommunityApi.cs) dispatches scoped commands.
[Store](Persistence/Store.cs) serializes writes per community. [Bootstrap](Persistence/001.sql) targets a fresh PostgreSQL database.
[Storage selection](Persistence/StorageOptions.cs) supports PostgreSQL or SQLite. [Migrations](Persistence/Migrations.cs) version the physical schema.
[Portable mode](../docs/portable.md) · [Transfer CLI](../docs/recovery.md) · [Archive mapping](Transfer/ArchiveMapping.cs) · [Checks](../tests/integration/STATUS.md)

[Contracts](../contracts/README.md) · [Local handover](../docs/local.md) · [Home](../README.md)
