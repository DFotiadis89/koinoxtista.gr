# Portability checks

## Local archive checks · 2026-12-18

- Windows x64 · Restored packages and ran [Checks](README.md) in Debug and Release. All 18 original checks and the SQLite archive checks passed. The original c80d454 importer and exporter also passed the [fixture](fixtures/community-v1.json) before the refactor. The revised CLI inspected that original ZIP.
- Debug · SQLite → disposable PostgreSQL 16 → fresh SQLite passed. Each leg compared the full rebinding and export, verified access and invitation exclusion, and rejected 30 invalid imports. A conflicting second catalog definition rolled back the first slice, access and community together.
- Pending for these edits · the complete portability workflow, including the other round trip, HTTP tests, package builds and Linux runners. See the [dependency warning](../../backend/STATUS.md).

## Earlier CI

- [Database run](https://github.com/DFotiadis89/koinoxtista.gr/actions/runs/50171445453) passed. PostgreSQL → SQLite → fresh PostgreSQL preserved a synthetic offline edit, mapped identities, access, votes, ledger and linked records. Checks include malformed fields, schema conflict rollback, collision refusal, populated SQLite adoption, a future revision and PostgreSQL index recreation.
- [Package jobs](https://github.com/DFotiadis89/koinoxtista.gr/actions/runs/50171661133) passed on Windows x64, Linux x64 and Linux ARM64. Each self-contained executable served the frontend, handled four concurrent unit writes and reopened the same database after forced termination.
- [Latest workflow](https://github.com/DFotiadis89/koinoxtista.gr/actions/workflows/portability.yml) also checks catalog outage and recovery independently of core readiness. Confirm the commit before using its artifacts.

Still open · physical Raspberry Pi validation, manual launcher and browser checks, external PostgreSQL with a TLS proxy, power loss during a write, and sustained multi-user load. Imports require a single destination database. Test on copies before migrating live data.

[Operator guide](../../docs/recovery.md) · [Test entry points](README.md)
