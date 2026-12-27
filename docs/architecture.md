# Architecture Notes
- **Domain**: Batches, contribution entries, immutable adjustments, rejection codes, reconciliation invariants.
- **Application**: Idempotent ingestion workflows, variance calculation, exception handling.
- **Infrastructure**: EF Core DbContext, SQL Server migrations, audit persistence.
- **Api**: REST endpoints, OpenAPI, correlation IDs.
