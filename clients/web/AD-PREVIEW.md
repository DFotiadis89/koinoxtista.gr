# Local advertising trial

**Default off.** The preview uses Google Ad Manager sample inventory through Google Publisher Tag. There are no publisher IDs, paid units, impression tracking for the mock, or live switches. Regular builds omit the guide. Authentication, member workspaces and portable packages have no placements.

1. Start [Keystatic](../admin/README.md) and open **Διαφημίσεις · δημόσιος οδηγός**. Pick one placement. Leave the Google checkbox clear for a local placeholder. Save.
2. With Node 24 and the web dependencies installed via `npm ci` in `clients/web`, run `node preview-ads.mjs` there. Open [http://127.0.0.1:4391/guide/expenses/](http://127.0.0.1:4391/guide/expenses/). Use a fresh browser profile without private sessions. Stop and restart the preview after a CMS edit.
3. For a network test, enable the Google checkbox and repeat step 2. Only press the sample button when you want to contact Google. Check one GPT script load and one slot request in DevTools. A blocker, timeout or empty slot can prevent a creative. Reload between tests. Never click the creative.
4. Save **Χωρίς διαφημίσεις** and clear the checkbox to reset. Stop with Ctrl+C. The disposable output stays under `node_modules/.ad-lab`.

| Placement | Position | What to compare |
| --- | --- | --- |
| A · Footer | After the guide | 728 × 90 from 900 px, otherwise 300 × 250. Measure end-of-page reach. |
| B · Inline | After the expense breakdown | 300 × 250. Check whether readers continue to the next section. |
| C · Sidebar | Alongside the guide | 300 × 250 from 1080 px only. Check reading width and absence on mobile. |

Compare each with Off at the same viewport. A sample tests rendering only. Revenue and viewability need separate measurement. The CI browser test intercepts the Google script, uses a fake slot and blocks external requests.

## Before any live launch

Choose an approved publisher product and inventory, review placement eligibility and consent requirements, and verify consent handling before enabling any production requests. Never paste third-party scripts into CMS fields. No live integration is included.

[Google test slot](https://developers.google.com/publisher-tag/guides/get-started) · [Ad sizes](https://developers.google.com/publisher-tag/guides/ad-sizes) · [Controlled loading](https://developers.google.com/publisher-tag/guides/control-ad-loading) · [Publisher consent requirements](https://support.google.com/admanager/answer/13554116)
