# Κοινόχτιστα offline

Download the artifact for your system from the [Portability runs](https://github.com/DFotiadis89/koinoxtista.gr/actions/workflows/portability.yml). Check the branch and commit. Extract the outer artifact and the package inside it to a new folder. Keep the files together.

- Windows x64 — run `start.cmd`.
- Linux x64 or ARM64 — extract the tarball with `tar -xzf` and run `./start.sh`. Use a glibc-based distribution with ICU and OpenSSL.

Open [Κοινόχτιστα](http://127.0.0.1:5080/) on this computer. Keep the launcher running. Stop with Ctrl+C. This build includes the Greek web client and .NET runtime. It binds to IPv4 loopback. Use a private OS account on a trusted machine.

## Keep your data

The database is `community.db` under the current user's local application data directory in `Koinoxtista` (normally %LOCALAPPDATA% on Windows or ~/.local/share on Linux). Set `KOINO_PORTABLE_DIR` to an absolute private directory before launching to choose another location. Keep it outside the package. Leave `ConnectionStrings__Catalog` unset.

1. Before upgrading, stop all instances. Copy the entire data directory, including any SQLite sidecar files, and your custom catalog JSON into protected storage. Keep the previous package.
2. Restore into a new directory. Point `KOINO_PORTABLE_DIR` at that copy and set `Catalog__Path` to your custom JSON if applicable. Start the new package. It applies database upgrades automatically.
3. Sign in, compare balances and unit membership, check votes and linked rows, then open a ledger export. Keep the original until verified. For rollback use the old package with the untouched backup.

A community ZIP excludes credentials and pending invitations. It cannot replace this full backup. See the [operator guide](https://github.com/DFotiadis89/koinoxtista.gr/blob/portability/runtime-and-storage/docs/recovery.md) for cross-database transfers.
