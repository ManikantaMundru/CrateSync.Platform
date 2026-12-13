import { apiFetch } from '@/services/api'

export interface OutboxPendingEntry {
  id: string
  tenantId: string
  eventType: string
  occurredAtUtc: string
  nextAttemptAtUtc: string
  attempts: number
  lastError: string | null
}

export interface OutboxStatus {
  asOfUtc: string
  summary: {
    pending: number
    ready: number
    retrying: number
    processed: number
    oldestPendingAtUtc: string | null
  }
  items: OutboxPendingEntry[]
  page: number
  pageSize: number
  hasMore: boolean
}

export function getOutboxStatus(
  tenantId: string,
  page: number,
  signal: AbortSignal,
): Promise<OutboxStatus> {
  const query = new URLSearchParams({ page: String(page), pageSize: '25' })
  if (tenantId)
    query.set('tenantId', tenantId)

  return apiFetch<OutboxStatus>(`/api/platform/outbox?${query}`, { signal })
}
