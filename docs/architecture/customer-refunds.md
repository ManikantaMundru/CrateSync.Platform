# Customer refunds

Credit notes reduce commercial revenue and the receivable. They do not move cash. Refunds record completed cash outflows against the remaining invoice refund liability. Finance retains the existing commercial compatibility record; no invoice numbering, payment history or inventory return workflow is replaced.

Gross collected = sum of customer payments. Net collected = gross collected minus refunds. Remaining refund liability = max(0, net collected minus net invoice amount). Refunds are positive separate transactions, not negative receipts. They may only be recorded against a nonvoid invoice with sufficient liability. Duplicate references per invoice are rejected. The existing invoice rowversion is checked for refund and payment writes; credit note writes also force a parent update. The API requires ManageFinance (owner, Finance or SuperAdmin); WarehouseAdmin and TenantAdmin cannot record refunds solely by virtue of their collection permissions.

Refund records include amount, currency, reference, method, notes, authenticated recorder and timestamps. The refund date cannot precede the latest recorded supporting payment or credit, and cannot be in the future. This conservative date rule may reject late entry of historical refunds where later credits have already been recorded.

Apply migration 20261209030000_AddCustomerRefunds before starting the API. Existing records are untouched. The migration prohibits dropping a nonempty refund ledger on downgrade. Refunds appear in the existing cash flow Payment direction alongside supplier payments; this preserves the response contract. Profitability revenue remains based on credit notes; refunds must not deduct revenue twice. Profitability includes refund totals and refund-only periods. Invoice PDF shows refunds paid and remaining liability. No actual bank transfer, separate approval queue, refund reversal, or automatic refund is implemented.

Validate unpaid credit, partially paid credit, fully paid credit, partial/full refunds, duplicate references, concurrent writes, date validation, tenant isolation, Finance permissions, cash flow and PDF rendering before production.
