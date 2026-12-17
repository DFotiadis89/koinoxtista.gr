# self-hosted

[Portability checks](../../tests/integration/STATUS.md) cover the disposable Linux Compose stack. [Production deployment](README.md) with external databases and a TLS proxy remains a separate operator drill.

2026-12-17 · [Local setup](README.md) verified with Node 24, .NET 10 and PostgreSQL 16. The application runs on loopback. PostgreSQL has no published port.

- Clean boot, root, client script and health passed. All 15 in-memory checks and the [HTTP fixture](../../tests/integration/README.md) passed.
- Two Chromium sessions verified both proposal directions, frozen eligibility, retries and community isolation. Nonmember reads, writes and ODS downloads returned 404.
- Ακτή split €10.01 into €6.01 and €4.00. A €4.00 payment cleared 002. Calc and Collabora Online agreed on both exports, including Greek labels and leading zeros.
- Eight concurrent retries posted one charge. Eight distinct concurrent payments all posted.
- Restart and restore to a fresh database preserved the complete API views and totals. Existing sessions worked with the original key volume.
- [Catalog checks](../../docs/catalog.md) passed with shared and separate PostgreSQL databases using `Local.ps1 -StockCatalog`. Member access and cross-community links were denied. Version 2 started empty, rejected links to version 1 and served identical HTML and JavaScript. Rebuilding the exact original version restored the original row IDs and links. See the [editor findings](../../clients/admin/STATUS.md) before re-saving an existing version.

Pending before public use are the [handover reviews](../../docs/local.md), database upgrade testing and broader concurrency testing. Managed hosting and Collabora on Android were not tested.

[Scope](README.md)
