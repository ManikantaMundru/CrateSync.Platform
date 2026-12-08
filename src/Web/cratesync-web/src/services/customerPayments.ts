import { apiFetch } from '@/services/api'

export interface CustomerPayment {
  id: string
  amount: number
  reference: string
  paidAtUtc: string
  method: string | null
  notes?: string | null
  recordedBy?: string | null
  recordedAtUtc?: string | null
}

export interface RecordPaymentRequest {
  amount: number
  reference: string
  method: string
  notes: string | null
  paidAtUtc: string | null
}

export function recordCustomerPayment(path: string, request: RecordPaymentRequest) {
  return apiFetch<string>(path, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(request),
  })
}
