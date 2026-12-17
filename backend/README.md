# Koinoxtista host

[Program.cs](Program.cs) starts one ASP.NET Core process. [CommunityApi.cs](CommunityApi.cs) dispatches scoped commands.
[Store](Persistence/Store.cs) serializes writes per community. [Bootstrap](Persistence/001.sql) targets a fresh PostgreSQL database.
[Contracts](../contracts/README.md) · [Local handover](../docs/local.md) · [Home](../README.md)
