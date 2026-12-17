# Local Codex · catalog checks

1. Use a disposable database. Build the [Compose image](../infrastructure/self-hosted/README.md) with the stock catalog.
2. Run [Local.ps1](../tests/integration/Local.ps1) with the -StockCatalog switch. Check owner access, member denial and cross-community references.
3. As owner, open Προσαρμοσμένοι πίνακες. Add a supplier, then select it in a maintenance job. Reload and switch communities.
4. Install and lock the [editor](../clients/admin/README.md) separately. Keep it off the public network.
5. On a test copy add a table, increment version and rebuild. Verify the form appears without client changes.
6. Restore the original definition and rebuild. Verify original rows return. Test a separate PostgreSQL database too.

Set ConnectionStrings__Catalog on the backend for independent catalog storage. Otherwise it uses ConnectionStrings__Main.
The core app still requires PostgreSQL. Back up both databases if separated.
The [adapter](../backend/Persistence/PostgresCatalog.cs) stores logical tables in catalog_rows with a 500-row demo limit per community and version.
Only create and list are implemented. No automatic migration, arbitrary SQL or browser database access.
