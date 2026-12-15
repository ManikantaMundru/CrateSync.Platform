# CrateSync usage guide

This guide describes the V1 workflow. Available actions depend on your assigned role and warehouse. Screenshots will be added using synthetic demo data.

## 1. Sign in and choose an organisation

Open the portal and sign in. Choose your organisation if you belong to more than one. SuperAdmin must explicitly enter an organisation to perform tenant operations.

**Screenshot to add:** Login and organisation selector (login.png).

## 2. Organisation setup

Administrators configure company, regional settings (currency and timezone), branding and terminology in Settings. Add users and assign the minimum necessary permissions. Share manual activation links privately; the recipient sets their own password.

**Screenshot to add:** Settings and Users (settings.png, users.png).

## 3. Master data

Create products and varieties, suppliers, customers and warehouses before recording shipments or sales. Ensure origin and variety match the actual goods. Use active records in operational forms.

**Screenshot to add:** Product and warehouse grids (products.png, warehouses.png).

## 4. Inbound shipments

Create a shipment with supplier, origin and container details. Add all expected product/variety quantities, packaging and optional purchase costs before saving. Enter the supplier batch code or use the lightning button to generate one if unavailable. Duplicate last line copies the batch code and the other values; select a different variety or change the batch code before saving if the same variety and batch would be duplicated. Creating a shipment saves the header, lines and freight details together: validation failures do not leave a partially saved shipment. Record shipment progress and clearance events. Allocate deliveries to warehouses, capture transport details and receipt outcomes. Record samples separately from missing or damaged crates. Confirm actual accepted quantities before closing the shipment.

**Screenshot to add:** Shipment details, delivery allocation and receipt (shipment.png, receipt.png).

## 5. Inventory

Review balances by warehouse, batch, product and origin. On hand is physical stock; reserved is committed stock; available is the remaining sellable quantity. Review movements, selling prices and warehouse transfers. Record transfer receipt outcomes rather than assuming all dispatched stock arrived.

**Screenshot to add:** Stock balance and transfer (inventory.png, transfer.png).

## 6. Sales and invoicing

Create a sales order for a customer and warehouse; select batch/origin, quantity and price. Confirm and verify allocation, then dispatch and fulfil. Fulfilment triggers invoice issuance through the durable outbox. Check generated invoice and payment status. Do not dispatch unallocated stock.

**Screenshot to add:** Sales order and invoice (sales.png, invoice.png).

## 7. Finance

Finance and TenantOwner can review supplier payables, customer receivables, payments, credits, refunds, landed costs and profitability. Record actual payment and reference details. Do not treat missing costs as zero; investigate unreconciled lines. Currency totals are separate.

**Screenshot to add:** Finance dashboard and invoice payments (finance.png, payments.png).

## 8. Reports and Excel

TenantAdmin, Finance and TenantOwner open Reports, select a permitted report, choose applicable date/warehouse filters, run it and download Excel. Export contains all matching rows, not only the visible page. Finance reports require finance permissions.

**Screenshot to add:** Report table and export (reports.png).

## 9. Email and scheduled reports

The owner enables report email in Settings; platform SMTP must also be enabled. In Reports > Email recipients, add an active recipient. Finance-authorized users approve financial recipients. Send a data-free test email first. In Scheduled reports choose report, recipients and daily local time, create schedules and enable them. Send Now counts as today's delivery attempt; duplicate attempts for the same schedule/date are blocked. Period reports use previous local day, snapshots use current data. Accepted means SMTP accepted, not guaranteed inbox delivery. Review delivery history before retrying; no automatic retry after claim.

**Screenshot to add:** Recipients, schedules and delivery history (recipients.png, schedules.png, history.png).

## 10. Troubleshooting and support

If an action is missing, check your role and selected organisation. If stock, invoice or financial totals appear inconsistent, retain the record IDs and report period and ask your administrator. Do not share access tokens, passwords, activation links or real customer data in screenshots. Sign out on shared computers.
