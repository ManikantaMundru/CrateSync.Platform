# Azure dev acceptance checklist

Record commit SHA, environment, test role, outcome and evidence. Use synthetic data and dedicated dev mail recipients; never use production data.

| Area | Test | Expected |
| --- | --- | --- |
| Deployment | Both /health/ready and OIDC discovery | HTTP 200; correct HTTPS issuer |
| Identity | Bootstrap once, restart, sign in/out, silent renew | Stable signing and redirect URLs |
| Identity idle | Sign in, leave the tab untouched for 2 minutes, then refresh; repeat with activity every minute | Idle session signs out and reaches login; active session remains usable; 401 triggers reauthentication without replaying a write |
| Activation | Provision user via API, open link on IdentityServer | Password setup succeeds across hosts/restarts |
| Isolation | Two tenants; attempt foreign IDs and warehouse access | No cross-tenant disclosure or mutation |
| Catalog | Create product/variety, customer/supplier, warehouse | Available in operational forms |
| Inbound | Create shipment, clearance, split deliveries, sample/damage/missing receipt | Stock reconciles to accepted batches |
| Inbound regression | Create a shipment with two varieties of one product and one other product; all three use batch B1. Repeat the same variety and B1 | Three distinct lines save; duplicate variety/batch is rejected with a clear message (API 409); receive stock separately by line ID |
| Inbound atomic create | Submit a multi-line shipment with freight; inspect Network. Submit a new shipment with an invalid later line (API test). Repeat as operations-only role including purchase cost | One create POST; all details saved together. Invalid later line leaves no header. Unauthorized cost input is rejected before saving |
| Inbound batch entry | Duplicate a row; generate a batch code with the lightning button on desktop and mobile | All row values copied including batch code; generated code is editable and needs no network call; same-variety duplicate still rejected |
| Inventory | Transfer, reserve/release, pricing, stock movement | Quantities and origin/batch history reconcile |
| Sales | Confirm, allocate, dispatch, fulfil, insufficient stock/cancel | Correct reservation and invoice behavior |
| Finance | Payment, credit, refund, supplier payable, landed cost | Reconciled balances, currency separation |
| Reporting | Run each permitted report and Excel export | Rows and totals reconcile, forbidden roles denied |
| Email | Data-free test, Send Now, schedule | Approved recipient only; same-day claim blocks repeat |
| Recovery | Restart after completed delivery, disable switches | No duplicate attempt; switches respected |
| UI | Mobile, tablet, desktop, dark mode, deep-link refresh | Usable layout and SPA routing |

Run dotnet build CrateSync.Platform.slnx, npm run type-check, npm run build and targeted test projects before deploying. SQL integration tests generate/drop their own database; use a disposable SQL instance and CRATESYNC_TEST_CONNECTION_STRING, not the shared dev database. Keep live SMTP disabled in automated tests. Record defects with steps and correlation ID (no tokens/secrets).
