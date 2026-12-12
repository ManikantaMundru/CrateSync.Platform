# Integration test database configuration

The API reads connection strings during minimal-host service registration. The test factory supplies its generated connection string through host configuration before the entry point registers services and repeats it in application configuration. Do not set ConnectionStrings__CrateSync to the development database to make the tests pass.

The factory creates a unique CrateSyncTests_<guid> database on the configured SQL Server (CRATESYNC_TEST_CONNECTION_STRING or Windows LocalDB default). The configured account must be allowed to create and drop test databases. Use a dedicated development/test SQL Server, never a production server. EF context database and server identity are checked before migrations, resets and deletion. The Dapper connection is checked after migrations. Existing fixture schema and reset behavior are otherwise unchanged.

PowerShell example using Windows authentication:
```powershell
$env:CRATESYNC_TEST_CONNECTION_STRING = 'Server=localhost;Integrated Security=true;TrustServerCertificate=true;'
dotnet test
```

Use the actual local SQL Server instance name. The factory overrides the catalog, not the server. Do not commit credentials.

This fixes the early missing connection-string failure reported after PR 111. Actual database connectivity, migrations and business journey assertions still require execution locally; they were not verified in the authoring environment.

## Cross-module migration ordering

For a fresh integration database, migrate Logistics, then Inventory through 20261125220000_AddStockAgeing, then Sales, then remaining Inventory migrations. Sales origin backfill reads Inventory reservations and origin; Inventory 20261206123000_ReconcileLegacyInventory reads Sales origin and batch snapshots. Simply swapping the two modules does not work. Do not remove reconciliation checks or skip migrations. The prerequisite stage is skipped when already applied to avoid downgrading on initialization retries. For fresh deployments use this same dependency ordering for these modules, alongside the other required module migrations. Existing applied migrations are unchanged. Reset explicitly removes delivery/receipt and transfer/selling-price records before their parent records in the dedicated test database.

Verification requires a fresh SQL Server test database and all journey assertions. No live execution was performed in the authoring environment.

## Complete API schema and journey fixtures

Initialize Tenancy, Identity, Catalog, TradingPartners and Warehousing before Logistics and staged Inventory/Sales, then Finance and Invoicing (commercial invoice backfill depends on Finance). IdentityServer operational tables belong to the separate IdentityServer host and are not needed for these API tests with substituted authentication. Seed real tenant-scoped product varieties and warehouses for inventory read joins and transfer destination checks. Exercise planned transfer reservation, dispatch and receipt rather than obsolete immediate transfer behavior. Read received stock using actual shipment line batch IDs. No production permission or credit policy bypass. Existing journey tests still use test authentication and legacy unclassified stock for their sales allocation scenarios; full business and SQL execution must be verified locally.
