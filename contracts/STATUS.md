# Catalog validation

API writes and offline imports share [field validation](Catalog.cs). Imports additionally require canonical values and references within the same schema slice. [Verification](../tests/integration/STATUS.md) · [Version rules](catalog.md)

## Community archive

[ArchiveV1](ArchiveV1.cs) fixes the ZIP payload independently of live models. Keep format 1 readable. Its people list covers the owner and current members. Historical identities without access will need a separate representation before revocation ships. [Compatibility checks](../tests/integration/STATUS.md)
