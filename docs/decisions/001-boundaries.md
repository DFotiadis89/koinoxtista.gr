# 001 · Module boundaries

Use a modular monolith so a self-hosted instance can run as one application.
Managed hosting uses the same feature contracts.

Each module owns its state. Consumers use versioned interfaces and test with local fixtures.
Shared changes require coordination. Language, database and deployment tooling remain open.

[Decisions](README.md) · [Contracts](../../contracts/README.md)
