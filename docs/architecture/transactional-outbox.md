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

## Platform monitoring API

SuperAdmin users can call `GET /api/platform/outbox?page=1&pageSize=25` with an optional `tenantId` filter. The response includes pending, ready, retrying and processed counts, oldest pending timestamp, and a paginated list of pending message metadata. Ready and retrying overlap. Processed counts cover retained rows, not lifetime totals. The two SQL result sets are not a transactional snapshot; concurrent dispatch can change counts between reads. Payloads are not returned. No manual replay, deletion, retry reset or retention is introduced. Existing retries remain unchanged. Monitor old pending messages and repeated failures; inspect underlying logs and resolve the cause rather than deleting pending records. Build and SQL execution require local verification.

The platform portal now exposes `/admin/outbox` through the SuperAdmin navigation. It reads the monitoring API, loads organisation labels from `/api/tenants`, supports organisation filters, manual refresh and pagination, and cancels requests on navigation or session-context changes. No payload, mutation or automatic polling is exposed. Timestamps use browser local time. Verify role isolation, filtering, pagination, session changes, error states and mobile layout in the browser.

## Expedited retry

SuperAdmin can POST to `/api/platform/outbox/{messageId}/retry` with tenantId and expectedAttempts. The API returns 202 only when a failed, still-pending event with the matching attempt count is scheduled earlier. Already due, processed, stale or never-failed messages return 409; missing tenant/message pairs return 404. Lock contention returns 409. The same transaction-owned SQL application lock is used by the dispatcher and scheduler. The operation changes only NextAttemptAtUtc, preserves the attempt count and last error, and never publishes directly. Existing invoice idempotency remains unchanged. A disabled worker will not process scheduled events until enabled. Successful scheduling records actor, tenant, message and attempt count in application logs, not the persistent tenant audit trail. The portal requires confirmation and refreshes after acceptance. No schema changes or deletion/replay of processed messages.

## Processed event retention

Opt-in housekeeping is disabled by default. Enable `Outbox:Retention:Enabled=true` only after confirming backup and operational retention requirements. Default retention is 90 days, batch size 250, interval 60 minutes. Supported bounds are 7–3650 days, 1–1000 rows, and 5–1440 minutes. Invalid numeric bounds disable cleanup with an error log. The existing Outbox:Enabled switch also disables housekeeping.

Each API instance waits one interval before its first sweep and removes at most one batch per registered module per interval. Sales uses the same transaction-owned application lock as dispatch and expedited retry; contention skips that sweep. Only rows with non-null ProcessedAtUtc strictly older than the cutoff and null LastError are eligible. Pending rows are never selected, regardless of age or attempts. Deletion is permanent, does not touch invoices, and is logged by count only. Processed dashboard totals represent retained rows and will decrease after cleanup. Multiple API instances can each run a batch serially; the limit is per instance, not cluster-wide. No schema change is required; the existing processed timestamp index is reused. Verify cleanup against a disposable database before enabling in production.

## Reliability regression tests

`OutboxReliabilityTests` uses the generated isolated SQL Server test database and disabled background workers. It covers bounded retention, preservation of pending and failed rows, retry eligibility and history, shared application lock contention, and rejection of tenant administrator requests. Run the API integration test project with its existing SQL Server configuration. These tests do not yet simulate invoice consumer crashes or prove end-to-end invoice idempotency; those require a separate fulfilment/replay journey.

## Invoice handoff replay regression

`InvoiceOutboxReplayTests` uses the real commercial issuance service, SQL outbox dispatcher and Finance registration handler against the isolated integration database. It seeds the durable state after commercial issuance but before Finance registration, dispatches the stored event, then simulates lost acknowledgement by resetting the test row and dispatching again. Both stores must retain the original invoice ID and number, with one row per order and no additional sequence allocation. A separate invalid-event test verifies failure metadata and pending status without invoice creation. This simulates crash recovery state rather than killing a process, and starts at the outbox boundary rather than executing a full sales fulfilment journey. No production replay action is introduced. Tests require local SQL Server execution.
