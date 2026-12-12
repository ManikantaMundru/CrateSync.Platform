# API query efficiency

## Customer invoice search
Resolve permission and warehouse scope before querying. Null warehouse scope means tenant-wide; empty means no access. Restricted reads use a tenant-correlated EXISTS against Sales orders and assigned warehouse IDs, with a parameterized JSON array (SQL Server compatibility level 130+). Tenant-wide reads retain invoices even if the sales order is missing, matching prior behavior. Restricted reads exclude missing or other-tenant orders. Existing status/customer filters, response fields, ordering and financial calculations are unchanged. No public warehouse-scope input. No pagination change in this PR.

## /api/me
Batch metadata for membership tenant IDs and the selected tenant when acting as platform admin. Keep membership order, roles, inactive memberships, missing tenant/settings exclusion and current active tenant checks. Use a narrow summary projection and one parameterized JSON array instead of per-tenant reads and a separate active status lookup. No caching or authorization relaxation.

## Verification
Compare tenant-wide and restricted invoice results, empty scopes, missing and cross-tenant order references, status/customer filters, membership order, inactive or missing tenant, and platform-admin selected tenant. Query count improvements are structural, not measured latency. Build and live database tests not executed in authoring environment. Frontend auth coordination and reference-data caching remain separate follow-ups.
