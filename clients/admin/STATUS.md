# Schema editor

2026-12-17 · Installed and locked Keystatic core 0.6.9 and Astro integration 6.0.0 on Node 24. Offline npm ci and the loopback dev editor passed. An extra standalone Astro build failed with NoAdapterInstalled.

On a test copy, Keystatic saved and reopened v2 with a required inspections.job reference to maintenance. The [catalog checks](../../docs/catalog.md) passed for linked records, reload and community switching without web changes.

Open issue · Save without edits left v1 intact. Saving version 2 then 1 omitted five empty target strings. The [version guard](../../contracts/catalog.md) rejected that rewritten v1 on startup. Restoring the original file recovered the rows. Review empty and absent targets before changing version comparison.

[Scope](README.md)
