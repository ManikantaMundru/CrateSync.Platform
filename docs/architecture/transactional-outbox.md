# Transactional outbox: first adoption

Sales order fulfilment and its sales.order-fulfilled.v1 integration event are saved atomically in SalesDbContext. The previous immediate fulfilment event handler is removed. The host polls module-owned dispatchers in fresh scopes; the Sales dispatcher uses a SQL Server transaction-owned application lock to avoid concurrent processing across hosts. Finance's existing issuance service checks the tenant/order under its invoice lock and remains idempotent. Delivery is at least once, not exactly once: a crash after invoice commit but before marking the message processed causes replay.

Other reservation, dispatch, cancellation and shipment events remain synchronous. Do not route them through this dispatcher until their consumers and user-facing consistency expectations are reviewed.

Apply the SalesDbContext migration before starting the new API. The worker is enabled by default; Outbox:Enabled=false disables delivery, not enqueueing. Sales invoice availability is asynchronous and the existing Refresh action can retrieve it. Old fulfilled orders without invoices are not automatically backfilled.

Failures retry indefinitely with capped exponential delay (5 seconds to 15 minutes). Attempts and exception type are retained without sensitive exception text. Monitor pending rows and repeated failures:

```sql
SELECT Id, TenantId, EventType, Attempts, NextAttemptAtUtc, LastError
FROM sales.OutboxMessages
WHERE ProcessedAtUtc IS NULL
ORDER BY OccurredAtUtc;
```

Do not delete unprocessed messages or roll back the migration until all pending events are reconciled. Processed message retention and an operator UI are future work. Payload contains business data; restrict database access.

The first consumer is invoice issuance only. New consumers must use stable message IDs and idempotent processing. No global inbox or generic arbitrary-type deserialization is introduced. No frontend changes or external broker are needed.
