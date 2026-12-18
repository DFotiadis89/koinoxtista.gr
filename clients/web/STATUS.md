# web

## 2026-12-18 · Signed-out scene

[EntryScene](src/components/EntryScene.astro) uses a [local WebP](src/assets/koinoxtista.webp) of the apartment illustration from the Ifaistos showcase. Astro generates four sizes. The optional light effect stops on sign-in, out of view, in a hidden tab or with reduced motion.

- Node 24.24.0 passed `node --test tests/overview.test.js` (3/3) and `npm run build` with Astro 6.4.8, both on `8cde9c7` and with this change.
- Headless Chromium 158 with synthetic API responses passed at 320, 360, 390 (2×), 768, 1024 and 1440 px. Checked tab order, 401 and 429 messages, registration, login, member and owner links, switching communities sharing the unit name Α1, four logout cycles, reduced motion and horizontal overflow.
- At 390 px (2×) the sign-in page loaded one 800 px WebP (98,872 body bytes). At 1440 px it loaded one 1120 px WebP (168,480 bytes). An existing session fetched no artwork. Both authenticated roles matched the baseline screenshots at these two widths.
- Also passed a blocked image, missing IntersectionObserver, simulated tab visibility and scrolling offscreen. The real API, server authorization, physical keyboards and mobile devices remain unverified in this run.

Written countersignature requested by Δημοσθένης — **Λύχνος · 灯 | Δημοσθένης**

## Earlier checks

2026-12-18 · Added a Greek [overview](src/overview.js) inside the community workspace. It uses the current statement and ballots. Owners also see recent activity and server counts. The [offline demo](tests/dashboards.html) uses synthetic data. Platform health and collection breakdowns have no published API.

The original review covered source only. The local run above completes the pending web checks with synthetic data.

2026-12-17 · Node 24 and Astro 6.4.8 built with npm install and npm ci. Reviewed the lockfile. npm flagged install scripts for esbuild and sharp.

Two isolated Chromium sessions passed the [local fixture](../../docs/local.md) against the Release build and the Compose app. Switching between communities with identical unit labels cleared the previous statement and ballots. Both accounts downloaded their scoped ODS files.

Collabora on Android still needs a manual check.

[Scope](README.md)
