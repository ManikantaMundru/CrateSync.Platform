# Commercial invoice issuance cutover

Stop all API instances (including workers), back up SQL Server, ensure Finance migrations and InitialInvoicing are applied, then apply MigrateCommercialInvoices using InvoicingDbContext before starting the new API. Do not run mixed old/new API versions. Migration requires empty Invoicing tables and copies existing invoice IDs, lines, original numbers, dates, snapshots and invoice sequence counters. Finance payment and credit note records are untouched. Down intentionally fails because new issued invoices cannot safely be discarded.

New fulfilment messages have one host notification handler. It checks Invoicing first, obtains existing Finance settings and a version-one document snapshot only when a new document is needed, issues and numbers the invoice in Invoicing, then registers the identical commercial IDs and values in Finance. The existing Sales outbox retries the handoff; both writes are independently idempotent. The two database commits are not atomic together; the UI uses Finance and shows an invoice only after registration. Sales credit exposure still includes fulfilled orders awaiting Finance registration.

The new Invoicing store owns commercial issuance and invoice sequences. Finance retains its legacy aggregate as a compatibility receivable, including original lines and snapshot, and still owns settings, snapshot preparation, PDF rendering, credit notes, void operations and settlement. Invoicing commercial void state is only a migration-time snapshot for historical rows; live void synchronization is not yet implemented. Do not expose its read provider as authoritative for lifecycle state until that is implemented. Credit note sequence stays in Finance. Existing Finance invoice sequence rows are retained but no longer advanced by the new issuance path.

Reconcile before deploying further changes:
```sql
SELECT i.Id, i.InvoiceNumber
FROM invoicing.CustomerInvoices i
LEFT JOIN finance.CustomerInvoices f ON f.Id = i.Id AND f.TenantId = i.TenantId
WHERE f.Id IS NULL OR f.InvoiceNumber <> i.InvoiceNumber;

SELECT f.Id, f.InvoiceNumber
FROM finance.CustomerInvoices f
LEFT JOIN invoicing.CustomerInvoices i ON i.Id = f.Id AND i.TenantId = f.TenantId
WHERE i.Id IS NULL;
```

No frontend/API changes. Previously fulfilled orders with no invoice and no outbox message are not backfilled. Migration rollback requires restoring a reconciled backup, not dropping issued documents. Validate sequential numbering, old/new PDF downloads, payment recording, retries after Finance registration failure, and historical totals before production rollout.
