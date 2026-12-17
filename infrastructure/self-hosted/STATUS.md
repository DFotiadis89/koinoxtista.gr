# self-hosted

2026-12-17 · [Local setup](README.md) verified with Node 24, .NET 10 and PostgreSQL 16. The application runs on loopback. PostgreSQL has no published port.

- Clean boot, root, client script and health passed. All 15 in-memory checks and the [HTTP fixture](../../tests/integration/README.md) passed.
- Two Chromium sessions verified both proposal directions, frozen eligibility, retries and community isolation. Nonmember reads, writes and ODS downloads returned 404.
- Ακτή split €10.01 into €6.01 and €4.00. A €4.00 payment cleared 002. Calc and Collabora Online agreed on both exports, including Greek labels and leading zeros.
- Eight concurrent retries posted one charge. Eight distinct concurrent payments all posted.
- Restart and restore to a fresh database preserved the complete API views and totals. Existing sessions worked with the original key volume.

Pending before public use are the [handover reviews](../../docs/local.md), database upgrade testing and broader concurrency testing. Managed hosting and Collabora on Android were not tested.

[Scope](README.md)
