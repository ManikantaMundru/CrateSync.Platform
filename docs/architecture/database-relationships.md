# Database relationship map

Verified against checked-in EF model snapshots for module table names and primary relationship paths. This is a **logical ERD**, not generated SQL DDL. Labels "ref" identify cross-module or application-managed references; do not add database foreign keys based on this diagram. Labels "FK" indicate relationships present in the inspected models. Owned values mapped to the same table are omitted. Consult snapshots and migrations for exact optionality, delete behavior, composite keys and indexes. One SQL database contains all schemas.

## Tenancy and identity

```mermaid
erDiagram
 TENANCY_TENANTS ||--o| TENANCY_SETTINGS : FK
 TENANCY_TENANTS ||--o{ TENANCY_ASSETS : FK
 TENANCY_TENANTS ||--o{ TENANCY_ACTIVITY : ref
 TENANCY_TENANTS ||--o{ IDENTITY_MEMBERSHIPS : ref
 IDENTITY_USERS ||--o{ IDENTITY_MEMBERSHIPS : FK
 IDENTITY_MEMBERSHIPS ||--o{ IDENTITY_TENANT_ROLES : FK
 IDENTITY_MEMBERSHIPS ||--o{ IDENTITY_WAREHOUSE_ASSIGNMENTS : FK
 IDENTITY_USERS ||--o{ IDENTITY_USER_ROLES : FK
 IDENTITY_ROLES ||--o{ IDENTITY_USER_ROLES : FK
 IDENTITY_USERS ||--o{ IDENTITY_USER_CLAIMS : FK
 IDENTITY_USERS ||--o{ IDENTITY_USER_LOGINS : FK
 IDENTITY_USERS ||--o{ IDENTITY_USER_TOKENS : FK
 IDENTITY_ROLES ||--o{ IDENTITY_ROLE_CLAIMS : FK
 WAREHOUSES ||--o{ IDENTITY_WAREHOUSE_ASSIGNMENTS : ref
```

Table names: tenancy.Tenants, TenantSettings, TenantAssets, ActivityEntries; identity.Users, Roles, UserTenantMemberships, UserTenantRoles, UserWarehouseAssignments, UserRoles, UserClaims, UserLogins, UserTokens, RoleClaims. idsrv operational tables are owned by Duende PersistedGrantDbContext; inspect its migration snapshot for the exact version-specific list.

## Import, storage and sales

```mermaid
erDiagram
 PRODUCTS ||--o{ PRODUCT_VARIETIES : FK
 SUPPLIERS ||--o{ INBOUND_SHIPMENTS : ref
 INBOUND_SHIPMENTS ||--o{ INBOUND_SHIPMENT_LINES : FK
 INBOUND_SHIPMENTS ||--o{ SHIPMENT_CLEARANCE_EVENTS : FK
 INBOUND_SHIPMENTS ||--o{ SHIPMENT_DOCUMENTS : FK
 INBOUND_SHIPMENTS ||--o{ SHIPMENT_EXPENSES : FK
 INBOUND_SHIPMENTS ||--o{ SHIPMENT_COST_EXCHANGE_RATES : FK
 INBOUND_SHIPMENTS ||--o{ REGULATORY_SAMPLES : FK
 INBOUND_SHIPMENTS ||--o{ SHIPMENT_RECEIPTS : FK
 INBOUND_SHIPMENTS ||--o{ SHIPMENT_DELIVERIES : FK
 SHIPMENT_DELIVERIES ||--o{ SHIPMENT_DELIVERY_ALLOCATIONS : FK
 INBOUND_SHIPMENT_LINES ||--o{ SHIPMENT_DELIVERY_ALLOCATIONS : ref
 PRODUCT_VARIETIES ||--o{ INBOUND_SHIPMENT_LINES : ref
 WAREHOUSES ||--o{ SHIPMENT_DELIVERIES : ref
 WAREHOUSES ||--o{ INVENTORY_BALANCES : ref
 PRODUCT_VARIETIES ||--o{ INVENTORY_BALANCES : ref
 INBOUND_SHIPMENT_LINES ||--o{ INVENTORY_BALANCES : batch_ref
 INVENTORY_BALANCES ||--o{ STOCK_MOVEMENTS : FK
 INVENTORY_BALANCES ||--o{ STOCK_RESERVATIONS : FK
 INVENTORY_BALANCES ||--o{ SELLING_PRICE_CHANGES : FK
 WAREHOUSES ||--o{ WAREHOUSE_TRANSFERS : source_ref
 WAREHOUSES ||--o{ WAREHOUSE_TRANSFERS : destination_ref
 CUSTOMERS ||--o{ SALES_ORDERS : ref
 WAREHOUSES ||--o{ SALES_ORDERS : ref
 SALES_ORDERS ||--o{ SALES_ORDER_LINES : FK
 PRODUCT_VARIETIES ||--o{ SALES_ORDER_LINES : ref
 SALES_ORDERS ||--o{ OUTBOX_MESSAGES : event_ref
```

Schemas: catalog.Products, ProductVarieties; partners.Customers, Suppliers; warehousing.Warehouses; logistics.InboundShipments, InboundShipmentLines, ShipmentClearanceEvents, ShipmentDocuments, ShipmentExpenses, ShipmentCostExchangeRates, RegulatorySamples, ShipmentReceipts, ShipmentDeliveries, ShipmentDeliveryAllocations; inventory.InventoryBalances, StockMovements, StockReservations, SellingPriceChanges, WarehouseTransfers; sales.SalesOrders, SalesOrderLines, OutboxMessages. Batch origin references may be unverified for legacy stock; diagram does not imply every balance has a shipment.

## Finance and commercial invoicing

```mermaid
erDiagram
 SALES_ORDERS ||--o| FINANCE_CUSTOMER_INVOICES : ref
 CUSTOMERS ||--o{ FINANCE_CUSTOMER_INVOICES : ref
 FINANCE_CUSTOMER_INVOICES ||--o{ FINANCE_CUSTOMER_INVOICE_LINES : FK
 FINANCE_CUSTOMER_INVOICES ||--o{ CUSTOMER_PAYMENTS : FK
 FINANCE_CUSTOMER_INVOICES ||--o{ CUSTOMER_CREDIT_NOTES : FK
 FINANCE_CUSTOMER_INVOICES ||--o{ CUSTOMER_REFUNDS : FK
 SUPPLIERS ||--o{ SUPPLIER_INVOICES : ref
 INBOUND_SHIPMENTS ||--o{ SUPPLIER_INVOICES : ref
 SUPPLIER_INVOICES ||--o{ SUPPLIER_INVOICE_LINES : FK
 SUPPLIER_INVOICES ||--o{ SUPPLIER_PAYMENTS : FK
 CUSTOMERS ||--o{ CUSTOMER_CREDIT_POLICIES : ref
 SALES_ORDERS ||--o| COMMERCIAL_CUSTOMER_INVOICES : ref
 COMMERCIAL_CUSTOMER_INVOICES ||--o{ COMMERCIAL_CUSTOMER_INVOICE_LINES : FK
 COMMERCIAL_CUSTOMER_INVOICES ||--o| FINANCE_CUSTOMER_INVOICES : registration_ref
```

finance.CustomerInvoices, CustomerInvoiceLines, CustomerPayments, CustomerCreditNotes, CustomerRefunds, SupplierInvoices, SupplierInvoiceLines, SupplierPayments, CustomerCreditPolicies, TenantFinanceSettings, DocumentSequences. invoicing.CustomerInvoices, CustomerInvoiceLines, InvoiceSequences. Commercial issuance and finance registration share stable identifiers; sequences and settings are tenant scoped.

## Report delivery

```mermaid
erDiagram
 TENANTS ||--o{ RECIPIENTS : ref
 TENANTS ||--o| EMAIL_PREFERENCES : ref
 TENANTS ||--o{ SCHEDULES : ref
 RECIPIENTS ||--o{ SCHEDULES : ref
 SCHEDULES ||--o{ DELIVERIES : ref
 RECIPIENTS {
   uuid Id PK
   uuid TenantId
   string NormalizedEmail
   boolean IsActive
   boolean AllowsFinancialReports
 }
 SCHEDULES {
   uuid Id PK
   uuid TenantId
   uuid RecipientId
   string ReportId
   int LocalMinute
   boolean Enabled
 }
 DELIVERIES {
   uuid ScheduleId PK
   date LocalDate PK
   uuid TenantId
   string Status
 }
```

reports.Recipients, EmailPreferences, Schedules, Deliveries. Unique recipient key (TenantId, NormalizedEmail); unique delivery key (ScheduleId, LocalDate). ReportId points to code catalogue, not a table. These are logical links, no physical FK declared in Reports model.

## Live physical verification

Run this read-only SQL against the selected dev database to compare actual deployed foreign keys with the map:

```sql
SELECT OBJECT_SCHEMA_NAME(f.parent_object_id) AS child_schema,
       OBJECT_NAME(f.parent_object_id) AS child_table,
       COL_NAME(c.parent_object_id,c.parent_column_id) AS child_column,
       OBJECT_SCHEMA_NAME(f.referenced_object_id) AS parent_schema,
       OBJECT_NAME(f.referenced_object_id) AS parent_table,
       COL_NAME(c.referenced_object_id,c.referenced_column_id) AS parent_column
FROM sys.foreign_keys f
JOIN sys.foreign_key_columns c ON c.constraint_object_id=f.object_id
ORDER BY child_schema,child_table,f.name,c.constraint_column_id;
```

The deployed database was not accessed when producing this map.
