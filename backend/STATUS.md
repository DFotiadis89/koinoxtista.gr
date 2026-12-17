# Storage and transfer

[Verification and limits](../tests/integration/STATUS.md) · [Migration and rollback](../docs/recovery.md) · [Portable launch](../docs/portable.md)

Database revision 2 adds indexes. The original unversioned schema is adopted at revision 1. Archive format 1 remains independent of database revisions. Keep all writers stopped while transferring.

2026-12-18 · [Format 1](../contracts/ArchiveV1.cs) now uses explicit [mapping](Transfer/ArchiveMapping.cs) and [validation](Transfer/ArchiveValidation.cs). The CLI, ZIP layout and database revision are unchanged. [SQLite and PostgreSQL checks](../tests/integration/STATUS.md) passed locally. NuGet reported NU1903 for SQLitePCLRaw.lib.e_sqlite3 2.1.11. Review [the advisory](https://github.com/advisories/GHSA-2m69-gcr7-jv3q) before distribution.
