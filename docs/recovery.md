# Move one community

Use a matching release at both ends. Work offline. Stop all writers, including any second app using the same catalog, before export or import. The exporter reads state and rows separately. Use only a trusted archive, a private directory and protected transport. ZIP contents include identifiable votes and ledger history. SHA-256 detects corruption but cannot prove who made the file.

## Before you start

- Make a full backup first. See [SQLite recovery](portable.md) or the [PostgreSQL restore drill](../infrastructure/self-hosted/README.md). Back up a separate catalog database at the same time. Save custom definitions, keys and private configuration separately.
- Set `ConnectionStrings__Main` explicitly for each CLI operation. For SQLite set `Storage__Provider=SQLite` and use `Data Source=/absolute/path/community.db`. For PostgreSQL use `Storage__Provider=Postgres` and your private connection string. A PostgreSQL source may use `ConnectionStrings__Catalog` for a separate database. Unset it for import. Destination tables must share one database for atomic commit.
- The CLI reads environment variables. It does not infer a portable path. Run the package executable from its directory. On Windows substitute `.\Koinoxtista.exe` for `./Koinoxtista`.

## Source

Find the community UUID in the owner's community list or the operator's database. Use a new filename.

```sh
./Koinoxtista transfer export "$COMMUNITY_ID" community.koinoxtista.zip
./Koinoxtista transfer inspect community.koinoxtista.zip
```

Record the owner, people, versions and entry count. Format 1 includes versions with rows and their definitions. The limit is 64 MiB uncompressed JSON. Credentials and pending invitations are excluded.

## Destination

1. Switch to destination settings. Match `Catalog__Path` to the intended active schema before initialization. An embedded stock definition with the same version as a different custom definition will conflict. Import does not activate a version.
2. Run `./Koinoxtista --migrate`. Start the destination privately, register the required accounts and stop it. A portable launch must point at the same file via `KOINO_PORTABLE_DIR`.
3. With the destination operator, use `SELECT id, login FROM accounts` to confirm each local UUID. Confirm the source identities with the source operator. Create a private JSON object mapping every source UUID to a distinct existing destination UUID, including the owner. Never guess from array order.
4. Import into a database without this community ID. An existing ID, unknown destination person or conflicting definition aborts import. There is no overwrite or merge.

```sh
./Koinoxtista transfer import community.koinoxtista.zip map.json
```

Restart and verify owner and member access separately. Compare the ledger and ODS totals, voting eligibility, ballots, linked rows and active version. Reissue pending invitations. Retain the original until verified. If verification fails, stop the new instance and return to the original. Avoid edits on both copies.

## Upgrades

Database revision, catalog definition version and ZIP format are independent. The [migration runner](../backend/Persistence/Migrations.cs) adopts the original schema at revision 1 and adds indexes at 2. PostgreSQL core and catalog have independent transactions, even on a shared server. SQLite uses one. A failure in a later component can leave an earlier one upgraded. Fix the issue and rerun before starting the service, or restore all backups together. Never lower a stored revision manually.

[Portable build](portable.md) · [Self-hosting](../infrastructure/self-hosted/README.md) · [Home](../README.md)
