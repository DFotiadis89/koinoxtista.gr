# Catalog v1

The [editor](../clients/admin/README.md) defines one schema per installation.
Only the community owner may read and append records. Clients never supply database settings.

- GET /api/communities/{id}/catalog returns spec and rows for the active version.
- POST /api/communities/{id}/catalog/{table} takes version and values keyed by field name.
- Send strings for text, signed integers, ISO dates and reference UUIDs. Use the existing cookie and X-Koinoxtista header.
- References must exist in the same community, version and target table.

Definitions are immutable per version. An omitted ordinary target equals an empty one. A different definition with the same version disables the catalog while the core stays available. Explicit migration fails on that conflict. [Archive import](../docs/recovery.md) shares API value validation.
A higher version starts an empty dataset. Old rows remain stored. Plan a migration before switching real data.
[Provider contract](Catalog.cs) · [Local checks](../docs/catalog.md)
