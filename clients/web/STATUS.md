# web

2026-12-18 · Added a Greek [overview](src/overview.js) inside the community workspace. It uses the current statement and ballots. Owners also see recent activity and server counts. The [offline demo](tests/dashboards.html) uses synthetic data. Platform health and collection breakdowns have no published API.

Source review only. Pending Node 24 `node --test tests/overview.test.js`, `npm run build` and browser checks for role-specific links, narrow screens, community switching and logout. No tests or build run for this change.

2026-12-17 · Node 24 and Astro 6.4.8 built with npm install and npm ci. Reviewed the lockfile. npm flagged install scripts for esbuild and sharp.

Two isolated Chromium sessions passed the [local fixture](../../docs/local.md) against the Release build and the Compose app. Switching between communities with identical unit labels cleared the previous statement and ballots. Both accounts downloaded their scoped ODS files.

Collabora on Android still needs a manual check.

[Scope](README.md)
