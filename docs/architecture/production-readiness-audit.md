# Production readiness audit — first pass

## Confirmed findings and changes

- Four modules (Finance, InboundLogistics, Inventory, Sales) excluded internal validators from FluentValidation discovery. Reviewed their 15 command validators; enable existing rules without introducing new business rules. Existing clients that relied on invalid input being accepted may now receive validation errors. Exercise normal supplier/customer payment, shipment line (weight vs count), clearance, warehouse delivery, stock transfer, and sales order workflows. Catalog, TradingPartners, Warehousing and Tenancy already enabled internal discovery.
- Shared validation behavior used Task.WhenAll with a shared mutable validation context. Run validators sequentially with a fresh context to avoid overlapping scoped services. No deliberate change to error aggregation.
- Regression coverage verifies discovery across all eight modules with validators.

## Confirmed follow-up findings

- FinanceController.SearchCustomerInvoices performs an order warehouse lookup per invoice for restricted users, after reading the invoice collection. Move warehouse filtering into a tenant-scoped read query before pagination; preserve existing permission checks. Do not parallelize those lookups blindly.
- MeController retrieves tenant metadata once per membership. Consider a batched read through Tenancy contracts, preserving inactive tenant behavior and membership ordering.
- Frontend auth.initialize guards completed initialization, not concurrent initialization; refreshMe issues independent /api/me requests. Review request deduplication with token/session generation guards. auth.getValidUser can call signinSilent near expiry for concurrent API requests; verify OIDC library coordination before changing token handling.
- Existing dashboard group lazy loading and consolidated settings reduce repeated reads, but full profitability queries and combined settings snapshots still need representative measurement. No performance claims without a baseline.

## Next work

1. Dependency vulnerability and ImageSharp licensing remediation; verify fixed versions and license terms.
2. Focused API efficiency PRs: Sales details, Finance restricted invoice reads, /api/me batched metadata, shared reference-data requests.
3. SQL execution plans and pagination audit for Sales, Inventory, Inbound Logistics and Finance; add indexes only with evidence.
4. Operational alerts and audit history after core reliability.

This is a targeted source review, not a complete production certification. No live database, runtime profiling, frontend build, API startup or automated tests were executed here.
