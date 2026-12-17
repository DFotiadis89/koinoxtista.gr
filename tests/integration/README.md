# Cross-module checks

Start with the [repair proposal](../../docs/architecture/voting.md) in both directions.

1. Create a second community with the same unit labels.
2. Open a proposal in the first community and change a role after opening.
3. Retry one ballot and verify a single contribution against the original snapshot.
4. Confirm the second community cannot see or change that proposal.
5. Repeat for both [hosting modes](../../infrastructure/README.md).

Run `dotnet run --project tests/integration/Checks.csproj` from the root for in-memory checks.
With the [local app](../../infrastructure/self-hosted/README.md) running, use `pwsh -File tests/integration/Local.ps1` for HTTP and ODS checks. Each run leaves two synthetic accounts and two communities in the disposable database. The test adds a second membership after opening. Managed hosting remains untested.

[Home](../../README.md)

[Portability workflow](../../.github/workflows/portability.yml) · [Results and limits](STATUS.md)

Use [transfer.py](transfer.py) only inside a fresh disposable CI stack. It creates a database and exercises migration, rollback and identity mapping with synthetic data. [portable.py](portable.py) needs a self-contained executable and an unused loopback port 5080.
