# System architecture

```mermaid
flowchart LR
  Browser[Vue SPA] -->|OIDC code + PKCE| Id[IdentityServer]
  Browser -->|Bearer access token| API[ASP.NET Core API]
  API --> Modules[Modular application slices]
  Modules -->|EF Core writes / Dapper reads| DB[(Shared SQL Server)]
  Id --> DB
  API --> Worker[Outbox and report workers]
  Worker --> DB
  Worker -->|SMTP TLS| Mail[Titan or approved relay]
```

## Ownership

| Module | Responsibility |
| --- | --- |
| Tenancy | Organisations, regional/branding settings, activity |
| Identity | Users, memberships, tenant and warehouse roles |
| Catalog | Products and varieties |
| TradingPartners | Customers and suppliers |
| Warehousing | Warehouse reference data |
| InboundLogistics | Shipments, clearance, documents, deliveries, samples and costs |
| Inventory | Batch/origin stock, reservation, movement, transfer and pricing |
| Sales | Orders, allocation, dispatch, fulfilment and durable outbox |
| Finance | Receivables, payables, credits, refunds, cash flow, profitability |
| Invoicing | Commercial invoice snapshots and sequences |
| Dashboard | Read-side operational and financial summaries |
| Reports | Report catalogue, workbook export, recipients, preferences and schedules |

Host controllers coordinate application slices; cross-module events/contracts remain separate. EF contexts own their schemas; Dapper joins are explicit and tenant-scoped. Do not assume cross-schema IDs are enforced foreign keys.

## Critical workflows

Inbound shipment creation sends header, line details and freight references as a single command and saves the aggregate in one EF transaction. Header-only draft creation and separate add-line/reference endpoints remain available for existing clients.

Inbound receipt -> integration event -> inventory batch receipt; regulatory samples and damaged/missing quantities are distinct. Sales confirmation -> allocation/reservation -> dispatch -> fulfilment -> durable outbox -> commercial invoice issuance -> finance registration. Credits/refunds and landed costs feed reconciled profitability. Unknown costs remain unknown. See reports.md and existing transactional-outbox.md.

Authentication: OIDC code/PKCE -> API bearer token -> /api/me -> explicit tenant session. SuperAdmin enters tenant separately. TenantOwner and Finance can access sensitive finance; TenantAdmin manages operations and operational reporting; warehouse users are scoped. Server-side checks are authoritative. Report worker establishes trusted tenant scope only from persisted schedule and active tenant, not request input.

Deployment: two backend processes and static SPA, one shared database, shared Data Protection keys, durable signing keys. No Redis. See Azure runbook.
