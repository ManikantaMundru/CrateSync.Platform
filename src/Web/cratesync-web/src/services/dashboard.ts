import { apiFetch } from '@/services/api'

export interface DashboardCapabilities {
  canViewOperations: boolean
  tenantWide: boolean
  canViewCollections: boolean
  canViewFinancialPerformance: boolean
  warehouses: { id: string; name: string }[]
  timeZone: string
  baseCurrency: string | null
}

export interface DashboardCurrencySummary {
  currency: string
  grossSales: number
  grossCollections: number
  refundsPaid: number
  netCollections: number
  outstanding: number
  overdue: number
  refundLiability: number
}

export interface DashboardOverview {
  asOfUtc: string
  from: string
  to: string
  orders: {
    fulfilled: number
    awaitingDispatch: number
    dispatched: number
    missingInvoices: number
  }
  stock: { onHand: number; reserved: number; available: number }
  currencies: DashboardCurrencySummary[]
}

export interface DashboardFilter {
  from: string
  to: string
  warehouseId: string
}

export function getDashboardCapabilities(signal: AbortSignal) {
  return apiFetch<DashboardCapabilities>('/api/dashboard/capabilities', { signal })
}

export function getDashboardOverview(filter: DashboardFilter, signal: AbortSignal) {
  const query = new URLSearchParams()
  if (filter.from) query.set('from', filter.from)
  if (filter.to) query.set('to', filter.to)
  if (filter.warehouseId) query.set('warehouseId', filter.warehouseId)
  return apiFetch<DashboardOverview>('/api/dashboard/overview?' + query, { signal })
}

export function formatDashboardMoney(value: number, currency: string) {
  return new Intl.NumberFormat(undefined, {
    style: 'currency',
    currency,
    currencyDisplay: 'code',
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  }).format(value)
}

export interface DashboardTrendPoint {
  day: string
  currency: string
  grossSales: number
  netCollections: number
}

export interface DashboardPerformanceRow {
  id: string
  name: string
  currency: string
  grossSales: number
  netCollections: number
  packages: number
  orders: number
}

export interface DashboardOperations {
  asOfUtc: string
  trend: DashboardTrendPoint[]
  warehouses: DashboardPerformanceRow[]
  products: DashboardPerformanceRow[]
  customers: DashboardPerformanceRow[]
  shipments: { status: number; count: number }[]
  arrivals: {
    id: string
    trackingNumber: string
    containerNumber: string | null
    originCountry: string
    expectedArrivalAtUtc: string
    overdue: boolean
  }[]
  overdueArrivals: number
  shipmentsWithDiscrepancies: number
  includesTenantLogistics: boolean
}

export function getDashboardOperations(filter: DashboardFilter, signal: AbortSignal) {
  const query = new URLSearchParams()
  if (filter.from) query.set('from', filter.from)
  if (filter.to) query.set('to', filter.to)
  if (filter.warehouseId) query.set('warehouseId', filter.warehouseId)
  return apiFetch<DashboardOperations>('/api/dashboard/operations?' + query, { signal })
}
