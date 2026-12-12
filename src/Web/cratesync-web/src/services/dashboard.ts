import { apiFetch } from '@/services/api'

export interface DashboardCapabilities {
  administeredWarehouseIds: string[] | null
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

export interface WarehouseDashboardData {
  asOfUtc: string
  paymentMethods: { currency: string; method: string; amount: number; count: number }[]
  stockAge: { bucket: string; packages: number }[]
  ageingBatches: {
    id: string; warehouseId: string; warehouseName: string; productName: string;
    varietyName: string; originCountry: string; batchCode: string | null;
    available: number; originalReceivedAtUtc: string | null
  }[]
  outstandingInvoices: {
    invoiceId: string; salesOrderId: string; invoiceNumber: string; customerName: string;
    currency: string; outstanding: number; dueAtUtc: string | null
  }[]
  deliveryCounts: { status: number; count: number }[]
  deliveries: {
    id: string; shipmentId: string; warehouseName: string; trackingNumber: string;
    containerNumber: string | null; status: number; allocatedPackages: number
  }[]
}

export function getWarehouseDashboard(filter: DashboardFilter, signal: AbortSignal) {
  const query = new URLSearchParams()
  if (filter.from) query.set('from', filter.from)
  if (filter.to) query.set('to', filter.to)
  if (filter.warehouseId) query.set('warehouseId', filter.warehouseId)
  return apiFetch<WarehouseDashboardData>('/api/dashboard/warehouse-operations?' + query, { signal })
}

export interface FinanceProfitSummary {
  currency: string
  netRevenue: number
  costedRevenue: number
  knownCostOfGoods: number
  knownGrossProfit: number
  grossProfit: number | null
  marginPercent: number | null
  collectedGrossProfit: number
  pendingCollectionProfit: number
  unclassifiedProfit: number
  lineCount: number
  uncostedLines: number
  unreconciledLines: number
}

export interface FinanceDashboardData {
  asOfUtc: string
  profitability: FinanceProfitSummary[]
  breakdowns: { dimension: string; key: string; name: string; summary: FinanceProfitSummary }[]
  cashFlow: { currency: string; received: number; paid: number; netMovement: number }[]
  payables: { currency: string; outstanding: number; invoiceCount: number }[]
  suppliers: { supplierId: string; currency: string; outstanding: number }[]
  excludedCashPayments: number
  includesTenantWideFinance: boolean
  details?: FinanceDashboardDetails | null
  cashBreakdowns?: { currency: string; category: string; method: string; amount: number; count: number }[] | null
}

export function getFinanceDashboard(filter: DashboardFilter, signal: AbortSignal) {
  const query = new URLSearchParams()
  if (filter.from) query.set('from', filter.from)
  if (filter.to) query.set('to', filter.to)
  if (filter.warehouseId) query.set('warehouseId', filter.warehouseId)
  return apiFetch<FinanceDashboardData>('/api/dashboard/finance?' + query, { signal })
}

export interface FinanceAgeingRow {
  currency: string
  bucket: string
  amount: number
  invoiceCount: number
}
export interface FinanceInvoiceAttention {
  id: string
  invoiceNumber: string
  partnerName: string
  currency: string
  outstanding: number
  dueAtUtc: string | null
  invoiceDateUtc: string
}
export interface FinanceDashboardDetails {
  receivableAgeing: FinanceAgeingRow[]
  customers: { id: string; name: string; currency: string; outstanding: number; overdue: number; refundLiability: number }[]
  customerInvoices: FinanceInvoiceAttention[]
  supplierNames: { id: string; name: string }[]
  shipmentNames: { id: string; name: string }[]
  payableInvoiceAge: FinanceAgeingRow[]
  supplierInvoices: FinanceInvoiceAttention[]
}

export interface OperationalAlerts {
  asOfUtc: string
  ageingStockBalances: number
  unavailableStockBalances: number
  awaitingDispatch: number
  awaitingReceipt: number
  overdueInvoices: number | null
}

export function getOperationalAlerts(warehouseId: string, signal: AbortSignal) {
  const query = new URLSearchParams()
  if (warehouseId) query.set('warehouseId', warehouseId)
  return apiFetch<OperationalAlerts>('/api/dashboard/alerts?' + query, { signal })
}
