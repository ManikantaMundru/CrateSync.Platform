# Customer payment collection

Sales is the operational interface for customer collections. TenantOwner, TenantAdmin, Finance and SuperAdmin can collect payments; WarehouseAdmin can collect only against orders in their administered warehouse. WarehouseUser and Viewer do not acquire payment permission.

The Sales host endpoint resolves the invoice from the authorized fulfilled order and invokes the existing Finance payment command. Actor identity comes from authenticated claims. Sales payment history omits internal notes. Sales and Finance reuse RecordPaymentModal, PaymentHistory and PaymentSummary; the existing Finance endpoints and authorization remain unchanged. Existing database mappings remain unchanged.

No migration is required. Payment collection before invoice issuance, separate collector identity, cash deposit reconciliation and a separate persisted receivable are deferred. The original order determines warehouse attribution and RecordedBy identifies the authenticated recorder.

Validate both screens, role/warehouse restrictions, duplicate references, concurrent payments, overpayments, void invoices, payment history and existing credit-note flows before deploying.
