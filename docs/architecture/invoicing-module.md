# Invoicing module foundation

Invoicing owns issued commercial documents and their historical line values. Finance currently remains the only live invoice writer and settlement owner. This PR creates the new module, database schema and public read contract without subscribing to fulfilment events or exposing new API endpoints. The new tables start empty; no data is copied, moved or deleted. Do not switch existing callers to the new provider yet.

The module has no project references to Sales, Finance, Tenancy or any other business module. It follows the existing Domain/Application/Infrastructure/Contracts separation and EF Core write / Dapper read approach.

The initial schema has tenant-scoped unique invoice number and sales order indexes. Commercial status is Issued or Void; credit-note lifecycle and coordinated void operations are deferred. Payment amounts and balances are intentionally absent. Historical imports can preserve original invoice and line IDs and missing legacy snapshots.

Apply the initial migration using InvoicingDbContext. Existing Finance and Sales endpoints, PDF generation, numbering and outbox consumers remain unchanged. The next phase must explicitly migrate data and switch issuance ownership without duplicate writes, and reconcile Finance receivables. Do not delete the Finance tables until reconciliation is complete.
