# Portability checks

- [Database run](https://github.com/DFotiadis89/koinoxtista.gr/actions/runs/50171445453) passed. PostgreSQL → SQLite → fresh PostgreSQL preserved a synthetic offline edit, mapped identities, access, votes, ledger and linked records. Checks include malformed fields, schema conflict rollback, collision refusal, populated SQLite adoption, a future revision and PostgreSQL index recreation.
- [Package jobs](https://github.com/DFotiadis89/koinoxtista.gr/actions/runs/50171661133) passed on Windows x64, Linux x64 and Linux ARM64. Each self-contained executable served the frontend, handled four concurrent unit writes and reopened the same database after forced termination.
- [Latest workflow](https://github.com/DFotiadis89/koinoxtista.gr/actions/workflows/portability.yml) also checks catalog outage and recovery independently of core readiness. Confirm the commit before using its artifacts.

Still open · physical Raspberry Pi validation, manual launcher and browser checks, external PostgreSQL with a TLS proxy, power loss during a write, and sustained multi-user load. Imports require a single destination database. Test on copies before migrating live data.

[Operator guide](../../docs/recovery.md) · [Test entry points](README.md)
