# Prototype contracts

[Shared types](Domain.cs) · [Routes](../backend/CommunityApi.cs) · [Accounts](../modules/identity/src/Accounts.cs)

POST requests use JSON and X-Koinoxtista set to 1. Use same-origin cookies.
Register, login and logout under /api. List or create at /api/communities/.
Read or post a Change at /api/communities/{id}. Join via /join and export via /ledger.ods under that ID.
Commands include unit, invite, open, vote, close, expense and payment.
Amounts are integer cents. Preserve request UUIDs across financial retries.

[Checks](../tests/integration/Checks.cs) · [Home](../README.md)

[Custom tables and relationships](catalog.md) · [Community archive format 1](ArchiveV1.cs) · [Transfer guide](../docs/recovery.md)
