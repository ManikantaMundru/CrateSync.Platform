# Executive and detailed finance dashboard

The executive report is available only when both operational and financial capabilities are present (owner/superadmin or equivalent authorized combined role). It reuses the existing overview, operations and finance responses, with clickable KPIs and contextual side panel. No new permission grants.

Finance adds current receivables ageing by due timestamp, customer outstanding/refund liabilities, and up to 25 follow-up invoices per currency. The existing finance cash-flow query adds category/method totals from its validated temporary table, so the totals are based on all matching valid movements, not the first page. Supplier invoice age uses the invoice date because the domain has no due-date field; it is not overdue ageing. Supplier and original shipment names are tenant-scoped lookups. Cash and payables remain tenant-wide and are omitted under a warehouse filter.

No migration, SignalR or new packages. Existing polling and query orchestration remain; profiling, full reconciliation and browser verification are required. The executive summary is a composition of separate current reads, not a transactionally consistent snapshot.
