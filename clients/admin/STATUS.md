# Schema editor

2026-12-17 · Installed and locked Keystatic core 0.6.9 and Astro integration 6.0.0 on Node 24. Offline npm ci and the loopback dev editor passed. An extra standalone Astro build failed with NoAdapterInstalled.

On a test copy, Keystatic saved and reopened v2 with a required inspections.job reference to maintenance. The [catalog checks](../../docs/catalog.md) passed for linked records, reload and community switching without web changes.

Resolved on the portability branch · [Canonical comparison](../../contracts/Catalog.cs) treats omitted and empty targets equally on ordinary fields. [Regression checks](../../tests/integration/Checks.cs) preserve real schema edits. The original issue was a v2 → v1 save omitting five blank targets.

[Scope](README.md)
