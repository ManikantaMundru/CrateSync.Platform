<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, provide, ref, watch } from 'vue'
import {
  dashboardDisplayModeKey, preferenceKey, readPreferences, savePreferences, removePreferences, relativeDates,
  type DashboardDisplayMode, type DashboardPeriod, type DashboardPreferences,
} from '@/services/dashboardPreferences'
import { requiredReportGroups, capabilitySignature, type DashboardReportGroup } from '@/services/dashboardRequestPlan'
import { useAuthStore } from '@/stores/auth'
import OperationalAlertsPanel from '@/components/dashboard/OperationalAlertsPanel.vue'
import DashboardMetricCard from '@/components/dashboard/DashboardMetricCard.vue'
import DashboardWidget from '@/components/dashboard/DashboardWidget.vue'
import DashboardBarTable from '@/components/dashboard/DashboardBarTable.vue'
import DashboardReportPanel from '@/components/dashboard/DashboardReportPanel.vue'
import DashboardFilters from '@/components/dashboard/DashboardFilters.vue'
import OperationsDashboard from '@/components/dashboard/OperationsDashboard.vue'
import WarehouseDashboard from '@/components/dashboard/WarehouseDashboard.vue'
import FinanceDashboard from '@/components/dashboard/FinanceDashboard.vue'
import FinanceDetailDashboard from '@/components/dashboard/FinanceDetailDashboard.vue'
import ExecutiveDashboard from '@/components/dashboard/ExecutiveDashboard.vue'
import {
  getDashboardCapabilities, getDashboardOverview, getDashboardOperations, getWarehouseDashboard, getFinanceDashboard, formatDashboardMoney,
  type DashboardCapabilities, type DashboardFilter, type DashboardOverview, type DashboardOperations, type WarehouseDashboardData, type FinanceDashboardData,
} from '@/services/dashboard'

const auth = useAuthStore()
const tenant = computed(() => auth.me?.currentTenant ?? null)
const capabilities = ref<DashboardCapabilities | null>(null)
const overview = ref<DashboardOverview | null>(null)
const operations = ref<DashboardOperations | null>(null)
const operationsError = ref('')
const warehouseData = ref<WarehouseDashboardData | null>(null)
const warehouseError = ref('')
const financeData = ref<FinanceDashboardData | null>(null)
const financeError = ref('')
const filter = ref<DashboardFilter>({ from: '', to: '', warehouseId: '' })
const currency = ref('')
const primaryReport = ref('')
const breakdownReport = ref('')
const displayMode = ref<DashboardDisplayMode>('chart')
provide(dashboardDisplayModeKey, displayMode)
const period = ref<DashboardPeriod>('month')
const preferenceMessage = ref('')
const preferenceError = ref(false)
const hasSavedPreferences = ref(false)
const storageKey = computed(() => auth.me?.userId && tenant.value && auth.isAuthenticated
  ? preferenceKey(auth.me.userId, tenant.value.tenantId, tenant.value.accessMode) : '')
let pendingPreferences: DashboardPreferences | null = null
const busy = ref(false)
const error = ref('')
let request: AbortController | null = null
let generation = 0
let timer: ReturnType<typeof setInterval> | undefined
let loadedScope = ''
let lastAccessSignature = ''
const refreshing = ref(false)
const groupLoading = ref<DashboardReportGroup[]>([])
const loadedGroups = new Set<DashboardReportGroup>()
let reportRequest: AbortController | null = null
let reportGeneration = 0

const title = computed(() => {
  if (tenant.value?.accessMode === 'SuperAdmin' || tenant.value?.roles.includes('TenantOwner'))
    return 'Business overview'
  if (tenant.value?.roles.includes('Finance')) return 'Financial overview'
  if (tenant.value?.roles.includes('TenantAdmin')) return 'Operations overview'
  return 'Warehouse overview'
})
const availableCurrencies = computed(() => [...new Set([
  ...(overview.value?.currencies.map(row => row.currency) ?? []),
  ...(financeData.value?.profitability.map(row => row.currency) ?? []),
  ...(financeData.value?.cashFlow.map(row => row.currency) ?? []),
  ...(financeData.value?.payables.map(row => row.currency) ?? []),
  ...(financeData.value?.details?.customers.map(row => row.currency) ?? []),
  ...(warehouseData.value?.paymentMethods.map(row => row.currency) ?? []),
  ...(warehouseData.value?.outstandingInvoices.map(row => row.currency) ?? []),
])].sort())
const isExecutive = computed(() => capabilities.value?.canViewOperations && capabilities.value?.canViewFinancialPerformance)
const financeDetailReports = ['finance-receivable-age', 'finance-customer-balances', 'finance-customer-invoices',
  'finance-refunds', 'finance-refund-customers', 'finance-cash-categories', 'finance-cash-methods',
  'finance-payable-age', 'finance-supplier-invoices']
const reportOptions = computed(() => {
  const options: { value: string; label: string }[] = []
  if (isExecutive.value) options.push({ value: 'executive', label: 'Executive overview' })
  if (capabilities.value?.canViewFinancialPerformance) {
    options.push({ value: 'finance-receivable-age', label: 'Receivables ageing' },
      { value: 'finance-customer-balances', label: 'Outstanding by customer' },
      { value: 'finance-customer-invoices', label: 'Customer invoice follow-up' },
      { value: 'finance-refunds', label: 'Refund liability' },
      { value: 'finance-refund-customers', label: 'Refund liability by customer' })
    options.push({ value: 'finance-profitability', label: 'Profitability' },
      { value: 'finance-revenue', label: 'Net revenue' },
      { value: 'finance-profit-collection', label: 'Profit by collection status' })
    for (const dimension of ['product', 'warehouse', 'customer', 'shipment']) {
      options.push({ value: 'finance-profit-' + dimension, label: 'Gross profit by ' + dimension },
        { value: 'finance-revenue-' + dimension, label: 'Revenue by ' + dimension })
    }
    if (!filter.value.warehouseId) {
      options.push({ value: 'finance-cash', label: 'Cash movement' },
        { value: 'finance-payables', label: 'Supplier payables' },
        { value: 'finance-suppliers', label: 'Outstanding by supplier' },
        { value: 'finance-cash-categories', label: 'Cash movement by category' },
        { value: 'finance-cash-methods', label: 'Cash movement by method' },
        { value: 'finance-payable-age', label: 'Supplier invoice age' },
        { value: 'finance-supplier-invoices', label: 'Supplier invoice follow-up' })
    }
  }
  if (capabilities.value?.canViewOperations) {
    options.push({ value: 'trend', label: 'Sales & collections trend' },
      { value: 'warehouse-sales', label: 'Sales by warehouse' },
      { value: 'warehouse-collections', label: 'Collections by warehouse' },
      { value: 'products', label: 'Top-selling products' },
      { value: 'customers', label: 'Top customers' })
  }
  const administered = capabilities.value?.administeredWarehouseIds ?? []
  const showWarehouse = administered.length > 0 &&
    (filter.value.warehouseId ? administered.includes(filter.value.warehouseId) : !capabilities.value?.tenantWide)
  if (showWarehouse) {
    options.push({ value: 'payment-methods', label: 'Payment methods' },
      { value: 'stock-age', label: 'Stock ageing' },
      { value: 'outstanding-invoices', label: 'Outstanding customer invoices' },
      { value: 'old-stock', label: 'Stock requiring attention' },
      { value: 'deliveries', label: 'Incoming deliveries' },
      { value: 'warehouse-summary', label: 'Warehouse summary & actions' })
  }
  if (capabilities.value?.canViewCollections || (showWarehouse && filter.value.warehouseId && capabilities.value?.administeredWarehouseIds?.includes(filter.value.warehouseId))) options.push({ value: 'collections', label: 'Sales & collections summary' },
    { value: 'receivables', label: 'Receivables' })
  options.push({ value: 'orders', label: 'Order pipeline' }, { value: 'inventory', label: 'Inventory' })
  if (capabilities.value?.canViewOperations && !filter.value.warehouseId)
    options.push({ value: 'logistics', label: 'Operations & exceptions overview' })
  if (!capabilities.value?.tenantWide && showWarehouse) {
    const index = options.findIndex(option => option.value === 'collections')
    if (index >= 0) options.unshift(...options.splice(index, 1))
  }
  return options
})
const showBreakdown = ref(true)
const relatedReports: Record<string, string[]> = {
  executive: ['finance-profitability', 'finance-receivable-age', 'finance-cash', 'logistics'],
  'finance-cash': ['finance-cash-categories', 'finance-cash-methods'],
  'finance-receivable-age': ['finance-customer-balances', 'finance-customer-invoices'],
  'finance-refunds': ['finance-refund-customers'],
  'finance-profitability': ['finance-profit-product', 'finance-profit-warehouse', 'finance-profit-customer', 'finance-profit-shipment', 'finance-profit-collection'],
  'finance-revenue': ['finance-revenue-product', 'finance-revenue-warehouse', 'finance-revenue-customer', 'finance-revenue-shipment'],
  'finance-payables': ['finance-suppliers', 'finance-payable-age', 'finance-supplier-invoices'],
  trend: ['warehouse-sales', 'warehouse-collections', 'products', 'customers', 'payment-methods'],
  'warehouse-sales': ['products', 'customers'],
  'warehouse-collections': ['payment-methods'],
  collections: ['trend', 'warehouse-collections', 'payment-methods'],
  receivables: ['finance-receivable-age', 'finance-customer-balances', 'finance-customer-invoices', 'outstanding-invoices'],
  inventory: ['stock-age', 'old-stock'],
  'stock-age': ['old-stock'],
  orders: ['deliveries'],
  logistics: ['deliveries'],
  deliveries: ['warehouse-summary'],
  'warehouse-summary': ['deliveries', 'old-stock', 'outstanding-invoices'],
}
const breakdownOptions = computed(() => {
  const related = relatedReports[primaryReport.value] ?? []
  return related.flatMap(value => reportOptions.value.filter(option => option.value === value))
})
function selectReport(value: string) {
  if (primaryReport.value === value) return
  primaryReport.value = value
  breakdownReport.value = ''
}
watch(breakdownOptions, options => {
  if (!options.length) {
    // Keep the user's visibility preference when a report has no related options.
    breakdownReport.value = ''
  } else if (!options.some(option => option.value === breakdownReport.value)) {
    breakdownReport.value = options[0]?.value ?? ''
  }
})
const breakdownVisible = computed(() => showBreakdown.value && breakdownOptions.value.length > 0)
function openMetric(report: string) {
  if (reportOptions.value.some(option => option.value === report)) selectReport(report)
}
const operationReports = ['trend', 'warehouse-sales', 'warehouse-collections', 'products', 'customers', 'logistics']
const warehouseReports = ['payment-methods', 'stock-age', 'outstanding-invoices', 'old-stock', 'deliveries', 'warehouse-summary']
const financialSummary = computed(() => financeData.value?.profitability.find(row => row.currency === currency.value))
const money = computed(() => overview.value?.currencies.find(row => row.currency === currency.value))
const format = (amount: number) => formatDashboardMoney(amount, currency.value)
const orders = computed(() => overview.value ? [
  { label: 'Awaiting dispatch (current)', value: overview.value.orders.awaitingDispatch },
  { label: 'Dispatched (current)', value: overview.value.orders.dispatched },
  { label: 'Fulfilled (period)', value: overview.value.orders.fulfilled },
] : [])
const stock = computed(() => overview.value ? [
  { label: 'Available packages', value: overview.value.stock.available },
  { label: 'Reserved packages', value: overview.value.stock.reserved },
  { label: 'On-hand packages', value: overview.value.stock.onHand },
] : [])
const collections = computed(() => money.value ? [
  { label: 'Gross sales', value: money.value.grossSales },
  { label: 'Gross receipts', value: money.value.grossCollections },
  { label: 'Refunds paid', value: money.value.refundsPaid },
  { label: 'Net collections', value: money.value.netCollections },
] : [])

function clearReports() {
  reportGeneration++
  reportRequest?.abort()
  reportRequest = null
  groupLoading.value = []
  loadedGroups.clear()
  operations.value = null
  warehouseData.value = null
  financeData.value = null
  operationsError.value = ''
  warehouseError.value = ''
  financeError.value = ''
}

function currentReports() {
  const allowed = reportOptions.value.map(option => option.value)
  const main = allowed.includes(primaryReport.value) ? primaryReport.value : allowed[0] ?? ''
  const related = (relatedReports[main] ?? []).filter(report => allowed.includes(report))
  const secondary = related.includes(breakdownReport.value) ? breakdownReport.value : related[0] ?? ''
  return showBreakdown.value ? [main, secondary] : [main]
}

function scopeKey() {
  return JSON.stringify([storageKey.value, filter.value.from, filter.value.to, filter.value.warehouseId])
}

function chooseCurrency() {
  if (availableCurrencies.value.includes(currency.value)) return
  const base = capabilities.value?.baseCurrency
  currency.value = base && availableCurrencies.value.includes(base) ? base : availableCurrencies.value[0] ?? ''
}

async function loadReports(force = false) {
  const access = capabilities.value
  if (!access || !overview.value || !storageKey.value || loadedScope !== scopeKey()) return

  const administered = access.administeredWarehouseIds ?? []
  const warehouseAllowed = administered.length > 0 &&
    (filter.value.warehouseId ? administered.includes(filter.value.warehouseId) : !access.tenantWide)
  const groups = requiredReportGroups(currentReports()).filter(group =>
    group === 'finance' ? access.canViewFinancialPerformance :
      group === 'operations' ? access.canViewOperations : warehouseAllowed)
  const needed = groups.filter(group => force || !loadedGroups.has(group))
  reportGeneration++
  reportRequest?.abort()
  groupLoading.value = []
  if (!needed.length) return

  const controller = new AbortController()
  reportRequest = controller
  const current = reportGeneration
  const scope = loadedScope
  const snapshot = { ...filter.value }
  const isCurrent = () => current === reportGeneration && scope === loadedScope &&
    scope === scopeKey() && !controller.signal.aborted
  groupLoading.value = needed
  await Promise.all(needed.map(async group => {
    try {
      if (group === 'finance') {
        financeError.value = ''
        const result = await getFinanceDashboard(snapshot, controller.signal)
        if (isCurrent()) financeData.value = result
      } else if (group === 'operations') {
        operationsError.value = ''
        const result = await getDashboardOperations(snapshot, controller.signal)
        if (isCurrent()) operations.value = result
      } else {
        warehouseError.value = ''
        const result = await getWarehouseDashboard(snapshot, controller.signal)
        if (isCurrent()) warehouseData.value = result
      }
      if (isCurrent()) loadedGroups.add(group)
    } catch (exception) {
      if (!isCurrent()) return
      loadedGroups.delete(group)
      const message = exception instanceof Error ? exception.message : 'Unable to load report.'
      // Fail closed on a failed refresh; do not continue displaying potentially revoked data.
      if (group === 'finance') {
        financeData.value = null
        financeError.value = message
      } else if (group === 'operations') {
        operations.value = null
        operationsError.value = message
      } else {
        warehouseData.value = null
        warehouseError.value = message
      }
    } finally {
      if (isCurrent()) groupLoading.value = groupLoading.value.filter(value => value !== group)
    }
  }))
  if (isCurrent()) chooseCurrency()
}

async function refresh(reset = false) {
  if (!tenant.value || !auth.isAuthenticated || !storageKey.value) return
  if (!reset && filter.value.from && filter.value.to && filter.value.from > filter.value.to) {
    generation++
    request?.abort()
    clearReports()
    loadedScope = ''
    busy.value = false
    refreshing.value = false
    error.value = 'From date must not be after To date.'
    overview.value = null
    return
  }

  request?.abort()
  reportGeneration++
  reportRequest?.abort()
  groupLoading.value = []
  const controller = new AbortController()
  request = controller
  const current = ++generation
  const identity = storageKey.value
  const isCurrent = () => current === generation && identity === storageKey.value && !controller.signal.aborted
  busy.value = !overview.value
  refreshing.value = true
  error.value = ''
  try {
    const access = await getDashboardCapabilities(controller.signal)
    if (!isCurrent()) return
    const signature = capabilitySignature(access)
    if (signature !== lastAccessSignature) {
      overview.value = null
      clearReports()
      loadedScope = ''
    }
    lastAccessSignature = signature
    capabilities.value = access
    if (pendingPreferences) {
      const saved = pendingPreferences
      pendingPreferences = null
      filter.value = {
        from: saved.period === 'custom' ? saved.from : '',
        to: saved.period === 'custom' ? saved.to : '',
        warehouseId: access.warehouses.some(warehouse => warehouse.id === saved.warehouseId) ? saved.warehouseId : '',
      }
      period.value = saved.period
      currency.value = saved.currency
      displayMode.value = saved.displayMode
      showBreakdown.value = saved.showBreakdown
      primaryReport.value = reportOptions.value.some(option => option.value === saved.report)
        ? saved.report : reportOptions.value[0]?.value ?? ''
      breakdownReport.value = breakdownOptions.value.some(option => option.value === saved.breakdown)
        ? saved.breakdown : breakdownOptions.value[0]?.value ?? ''
    }
    if (period.value !== 'custom') {
      // Re-evaluate relative dates on each refresh, including after midnight.
      // Fall back to the API's current-month default for an unsupported browser zone.
      try {
        filter.value = { ...filter.value, ...relativeDates(period.value, access.timeZone) }
      } catch {
        period.value = 'month'
        filter.value = { ...filter.value, from: '', to: '' }
      }
    }
    if (filter.value.warehouseId && !access.warehouses.some(w => w.id === filter.value.warehouseId))
      filter.value = { ...filter.value, warehouseId: '' }

    if (loadedScope !== scopeKey()) {
      overview.value = null
      clearReports()
      loadedScope = ''
    }

    // Resolve fallback selection before requesting expensive report groups.
    if (!reportOptions.value.some(option => option.value === primaryReport.value))
      primaryReport.value = reportOptions.value[0]?.value ?? ''
    const result = await getDashboardOverview({ ...filter.value }, controller.signal)
    if (!isCurrent()) return
    overview.value = result
    filter.value = { ...filter.value, from: result.from, to: result.to }
    loadedScope = scopeKey()
    busy.value = false

    // Only the active report and visible contextual breakdown determine the
    // detailed endpoints. Independent groups run concurrently.
    const activeGroups = requiredReportGroups(currentReports())
    if (!activeGroups.includes('finance')) { financeData.value = null; loadedGroups.delete('finance') }
    if (!activeGroups.includes('operations')) { operations.value = null; loadedGroups.delete('operations') }
    if (!activeGroups.includes('warehouse')) { warehouseData.value = null; loadedGroups.delete('warehouse') }
    await loadReports(true)
    if (isCurrent()) chooseCurrency()
  } catch (exception) {
    if (!isCurrent()) return
    overview.value = null
    clearReports()
    capabilities.value = null
    loadedScope = ''
    lastAccessSignature = ''
    error.value = exception instanceof Error ? exception.message : 'Unable to load dashboard.'
  } finally {
    if (isCurrent()) {
      busy.value = false
      refreshing.value = false
      if (overview.value && requiredReportGroups(currentReports()).some(group => !loadedGroups.has(group) &&
        !(group === 'finance' ? financeError.value : group === 'operations' ? operationsError.value : warehouseError.value)))
        void loadReports()
    }
  }
}

// Selecting another report does not reload the overview or capabilities. Every
// detailed endpoint still performs its own authorization checks.
watch([primaryReport, breakdownReport, showBreakdown], () => {
  if (!refreshing.value) void loadReports()
}, { flush: 'post' })

function apply(next: DashboardFilter) {
  if (next.from !== filter.value.from || next.to !== filter.value.to) period.value = 'custom'
  filter.value = next
  overview.value = null
  clearReports()
  loadedScope = ''
  void refresh()
}
function changePeriod(value: DashboardPeriod) {
  period.value = value
  if (value === 'custom') return
  filter.value = { ...filter.value, from: '', to: '' }
  overview.value = null
  clearReports()
  loadedScope = ''
  void refresh()
}

function saveDefault() {
  if (!storageKey.value || !overview.value || busy.value) return
  const report = reportOptions.value.some(option => option.value === primaryReport.value)
    ? primaryReport.value : reportOptions.value[0]?.value ?? ''
  if (!report) return
  try {
    savePreferences(storageKey.value, {
      version: 1, report, breakdown: breakdownReport.value, showBreakdown: showBreakdown.value,
      warehouseId: filter.value.warehouseId, currency: currency.value, period: period.value,
      from: period.value === 'custom' ? filter.value.from : '',
      to: period.value === 'custom' ? filter.value.to : '',
      displayMode: displayMode.value,
    })
    hasSavedPreferences.value = true
    preferenceError.value = false
    preferenceMessage.value = 'Default dashboard saved on this browser.'
  } catch {
    preferenceError.value = true
    preferenceMessage.value = 'Could not save preferences. Browser storage may be unavailable.'
  }
}

function resetDefault() {
  if (!storageKey.value || busy.value) return
  try {
    removePreferences(storageKey.value)
  } catch {
    preferenceError.value = true
    preferenceMessage.value = 'Could not remove saved preferences.'
    return
  }
  hasSavedPreferences.value = false
  preferenceError.value = false
  preferenceMessage.value = 'Default dashboard restored.'
  period.value = 'month'
  displayMode.value = 'chart'
  showBreakdown.value = true
  filter.value = { from: '', to: '', warehouseId: '' }
  currency.value = ''
  primaryReport.value = ''
  breakdownReport.value = ''
  overview.value = null
  void refresh(true)
}

function refreshVisible() {
  if (document.visibilityState === 'visible' && !refreshing.value && !groupLoading.value.length) void refresh()
}
watch(() => [storageKey.value, tenant.value?.roles.join('|'), tenant.value?.warehouses.map(row => row.warehouseId + ':' + row.role).sort().join('|')], () => {
  const key = storageKey.value
  generation++
  request?.abort()
  clearReports()
  loadedScope = ''
  lastAccessSignature = ''
  refreshing.value = false
  pendingPreferences = key ? readPreferences(key) : null
  hasSavedPreferences.value = pendingPreferences !== null
  preferenceMessage.value = ''
  preferenceError.value = false
  displayMode.value = 'chart'
  period.value = 'month'
  financeData.value = null
  financeError.value = ''
  capabilities.value = null
  overview.value = null
  operations.value = null
  operationsError.value = ''
  currency.value = ''
  primaryReport.value = ''
  breakdownReport.value = ''
  showBreakdown.value = true
  warehouseData.value = null
  warehouseError.value = ''
  filter.value = { from: '', to: '', warehouseId: '' }
  busy.value = false
  error.value = ''
  if (key) void refresh(true)
}, { immediate: true, flush: 'sync' })
onMounted(() => {
  timer = setInterval(refreshVisible, 60_000)
  document.addEventListener('visibilitychange', refreshVisible)
})
onBeforeUnmount(() => {
  generation++
  request?.abort()
  reportGeneration++
  reportRequest?.abort()
  if (timer !== undefined) clearInterval(timer)
  document.removeEventListener('visibilitychange', refreshVisible)
})
</script>

<template>
  <section class="dashboard-workspace">
    <header class="dashboard-toolbar">
      <div class="dashboard-heading">
        <h1>{{ title }}</h1>
        <span class="small text-body-secondary">{{ tenant?.name ?? 'Organisation workspace' }}</span>
      </div>
      <DashboardFilters v-if="capabilities" :filter="filter" :capabilities="capabilities"
        :busy="busy || refreshing" @apply="apply" @refresh="refresh()" />
      <label v-if="availableCurrencies.length" class="currency-filter">
        <span class="visually-hidden">Reporting currency</span>
        <select v-model="currency" class="form-select form-select-sm">
          <option v-for="code in availableCurrencies" :key="code" :value="code">{{ code }}</option>
        </select>
      </label>
    </header>
    <div v-if="capabilities" class="dashboard-preferences">
      <label class="d-flex align-items-center gap-2 small">
        <span>Period</span>
        <select class="form-select form-select-sm w-auto" :value="period" :disabled="busy"
          @change="changePeriod(($event.target as HTMLSelectElement).value as DashboardPeriod)">
          <option value="month">This month</option>
          <option value="today">Today</option>
          <option value="last7">Last 7 days</option>
          <option value="last30">Last 30 days</option>
          <option value="custom">Custom dates</option>
        </select>
      </label>
      <label class="d-flex align-items-center gap-2 small">
        <span>Display</span>
        <select v-model="displayMode" class="form-select form-select-sm w-auto">
          <option value="chart">Chart</option>
          <option value="table">Table</option>
        </select>
      </label>
      <div class="d-flex flex-wrap gap-2 ms-sm-auto">
        <button type="button" class="btn btn-sm btn-outline-primary" :disabled="busy || refreshing || !overview || !storageKey"
          @click="saveDefault">Save as default</button>
        <button v-if="hasSavedPreferences" type="button" class="btn btn-sm btn-outline-secondary"
          :disabled="busy" @click="resetDefault">Reset default</button>
      </div>
      <small v-if="preferenceMessage" role="status" class="w-100"
        :class="preferenceError ? 'text-danger' : 'text-body-secondary'">{{ preferenceMessage }}</small>
    </div>
    <div v-if="error" class="alert alert-danger mb-0" role="alert">{{ error }}
      <button class="btn btn-sm btn-outline-danger ms-2" @click="refresh()">Retry</button>
    </div>
    <p v-if="busy && !overview" class="small mb-0" role="status">Loading dashboard…</p>
    <template v-if="overview">
      <OperationalAlertsPanel
        v-if="storageKey && capabilities"
        :key="JSON.stringify([storageKey, lastAccessSignature, filter.warehouseId])"
        :warehouse-id="filter.warehouseId"
        :refreshing="refreshing"
      />
      <div class="dashboard-kpis">
        <DashboardMetricCard :interactive="reportOptions.some(option => option.value === ('orders'))" @activate="openMetric('orders')" label="Fulfilled orders" :value="overview.orders.fulfilled" description="Selected period" />
        <DashboardMetricCard :interactive="reportOptions.some(option => option.value === ('orders'))" @activate="openMetric('orders')" label="Awaiting dispatch" :value="overview.orders.awaitingDispatch" description="Current" />
        <DashboardMetricCard :interactive="reportOptions.some(option => option.value === ('inventory'))" @activate="openMetric('inventory')" label="Available stock" :value="overview.stock.available.toLocaleString()" description="Packages · current" />
        <DashboardMetricCard label="Awaiting invoice" :value="overview.orders.missingInvoices" description="Selected period" />
        <template v-if="money">
          <DashboardMetricCard :interactive="reportOptions.some(option => option.value === (capabilities?.canViewOperations ? 'trend' : 'collections'))" @activate="openMetric(capabilities?.canViewOperations ? 'trend' : 'collections')" label="Gross fulfilled sales" :value="format(money.grossSales)" description="Before credits · period" />
          <DashboardMetricCard :interactive="reportOptions.some(option => option.value === ('collections'))" @activate="openMetric('collections')" label="Net collections" :value="format(money.netCollections)" description="Receipts less refunds" />
          <DashboardMetricCard :interactive="reportOptions.some(option => option.value === ('receivables'))" @activate="openMetric('receivables')" label="Outstanding" :value="format(money.outstanding)" description="Current balance" />
          <DashboardMetricCard :interactive="reportOptions.some(option => option.value === ('receivables'))" @activate="openMetric('receivables')" label="Overdue" :value="format(money.overdue)" description="Current past-due balance" />
        </template>
        <template v-if="financialSummary && capabilities?.canViewFinancialPerformance">
          <DashboardMetricCard interactive @activate="openMetric('finance-revenue')" label="Net revenue"
            :value="format(financialSummary.netRevenue)" description="Fulfilment period" />
          <DashboardMetricCard interactive @activate="openMetric('finance-profitability')" label="Gross profit"
            :value="financialSummary.grossProfit === null ? 'Incomplete' : format(financialSummary.grossProfit)"
            description="Requires complete costs and reconciliation" />
          <DashboardMetricCard interactive @activate="openMetric('finance-profitability')" label="Gross margin"
            :value="financialSummary.marginPercent === null ? '—' : financialSummary.marginPercent.toFixed(2) + '%'" />
        </template>
      </div>
      <div class="dashboard-reports" :class="{ 'with-breakdown': breakdownVisible }">
        <DashboardReportPanel label="Report" :model-value="primaryReport"
          :options="reportOptions" @update:model-value="selectReport">
          <template #actions>
            <button v-if="breakdownOptions.length" type="button" class="btn btn-sm btn-outline-secondary text-nowrap"
              :aria-expanded="breakdownVisible" :aria-controls="breakdownVisible ? 'dashboard-breakdown' : undefined"
              @click="showBreakdown = !showBreakdown">
              {{ breakdownVisible ? 'Hide breakdown' : 'Show breakdown' }}
            </button>
          </template>
          <template #default="{ report }">
            <ExecutiveDashboard v-if="report === 'executive' && isExecutive"
              :overview="overview" :operations="operations" :finance="financeData" :currency="currency" @report="openMetric" />
            <FinanceDetailDashboard v-else-if="financeDetailReports.includes(report) && financeData && tenant && capabilities?.canViewFinancialPerformance"
              :report="report" :data="financeData" :currency="currency" :tenant-id="tenant.tenantId" />
            <FinanceDashboard v-else-if="report.startsWith('finance-') && financeData && tenant && capabilities?.canViewFinancialPerformance"
              :report="report" :data="financeData" :currency="currency" :tenant-id="tenant.tenantId" />
            <OperationsDashboard v-else-if="operationReports.includes(report) && operations && tenant && capabilities"
              :report="report" :data="operations" :currency="currency" :from="overview.from" :to="overview.to"
              :tenant-id="tenant.tenantId" :time-zone="capabilities.timeZone" />
            <WarehouseDashboard v-else-if="warehouseReports.includes(report) && warehouseData && tenant && capabilities"
              :report="report" :data="warehouseData" :currency="currency" :tenant-id="tenant.tenantId"
              :time-zone="capabilities.timeZone" />
            <DashboardWidget v-else-if="report === 'collections' && money" title="Sales and collections" description="Selected period; not a cash balance.">
              <DashboardBarTable :rows="collections" :format="format" />
            </DashboardWidget>
            <DashboardWidget v-else-if="report === 'receivables' && money" title="Receivables" description="Current balances across all dates.">
              <DashboardBarTable :rows="[
                { label: 'Outstanding', value: money.outstanding },
                { label: 'Overdue (part of outstanding)', value: money.overdue },
                { label: 'Refund liability', value: money.refundLiability },
              ]" :format="format" />
            </DashboardWidget>
            <DashboardWidget v-else-if="report === 'orders'" title="Order pipeline">
              <DashboardBarTable :rows="orders" />
            </DashboardWidget>
            <DashboardWidget v-else-if="report === 'inventory'" title="Inventory" description="Current packages.">
              <DashboardBarTable :rows="stock" />
            </DashboardWidget>
            <p v-else class="small text-body-secondary" role="status">
              {{ (busy || groupLoading.length) ? 'Loading report…' : (report.startsWith('finance-') ? financeError : operationReports.includes(report) ? operationsError : warehouseError) || 'No report data available.' }}
            </p>
          </template>
        </DashboardReportPanel>
        <DashboardReportPanel v-if="breakdownVisible"
          id="dashboard-breakdown" label="Break down by" v-model="breakdownReport"
          :options="breakdownOptions">
          <template #default="{ report }">
            <ExecutiveDashboard v-if="report === 'executive' && isExecutive"
              :overview="overview" :operations="operations" :finance="financeData" :currency="currency" @report="openMetric" />
            <FinanceDetailDashboard v-else-if="financeDetailReports.includes(report) && financeData && tenant && capabilities?.canViewFinancialPerformance"
              :report="report" :data="financeData" :currency="currency" :tenant-id="tenant.tenantId" />
            <FinanceDashboard v-else-if="report.startsWith('finance-') && financeData && tenant && capabilities?.canViewFinancialPerformance"
              :report="report" :data="financeData" :currency="currency" :tenant-id="tenant.tenantId" />
            <OperationsDashboard v-else-if="operationReports.includes(report) && operations && tenant && capabilities"
              :report="report" :data="operations" :currency="currency" :from="overview.from" :to="overview.to"
              :tenant-id="tenant.tenantId" :time-zone="capabilities.timeZone" />
            <WarehouseDashboard v-else-if="warehouseReports.includes(report) && warehouseData && tenant && capabilities"
              :report="report" :data="warehouseData" :currency="currency" :tenant-id="tenant.tenantId"
              :time-zone="capabilities.timeZone" />
            <DashboardWidget v-else-if="report === 'collections' && money" title="Sales and collections" description="Selected period; not a cash balance.">
              <DashboardBarTable :rows="collections" :format="format" />
            </DashboardWidget>
            <DashboardWidget v-else-if="report === 'receivables' && money" title="Receivables" description="Current balances across all dates.">
              <DashboardBarTable :rows="[
                { label: 'Outstanding', value: money.outstanding },
                { label: 'Overdue (part of outstanding)', value: money.overdue },
                { label: 'Refund liability', value: money.refundLiability },
              ]" :format="format" />
            </DashboardWidget>
            <DashboardWidget v-else-if="report === 'orders'" title="Order pipeline">
              <DashboardBarTable :rows="orders" />
            </DashboardWidget>
            <DashboardWidget v-else-if="report === 'inventory'" title="Inventory" description="Current packages.">
              <DashboardBarTable :rows="stock" />
            </DashboardWidget>
            <p v-else class="small text-body-secondary" role="status">
              {{ (busy || groupLoading.length) ? 'Loading report…' : (report.startsWith('finance-') ? financeError : operationReports.includes(report) ? operationsError : warehouseError) || 'No report data available.' }}
            </p>
          </template>
        </DashboardReportPanel>
      </div>
      <small class="text-body-secondary">
        Updated {{ new Date(overview.asOfUtc).toLocaleTimeString() }} · {{ refreshing ? 'Refreshing…' : 'Refreshes every minute' }} ·
        {{ capabilities?.timeZone }} · Stock and receivables are current balances.
      </small>
      <div v-if="overview.orders.missingInvoices > 0" class="alert alert-warning mb-0 py-2 small">
        {{ overview.orders.missingInvoices }} fulfilled order(s) awaiting invoice registration.
      </div>
    </template>
  </section>
</template>

<style scoped>
.dashboard-workspace { display: grid; gap: .65rem; min-width: 0; }
.dashboard-toolbar {
  display: flex; align-items: center; flex-wrap: wrap; gap: .55rem;
  border: 1px solid var(--cui-border-color); border-radius: .75rem;
  background: var(--cui-body-bg); padding: .65rem .8rem;
}
.dashboard-heading { flex: 1 1 12rem; }
.dashboard-heading h1 { font-size: 1.1rem; margin: 0; }
.dashboard-kpis { display: grid; grid-template-columns: repeat(auto-fit, minmax(135px, 1fr)); gap: .5rem; }
.dashboard-reports { display: grid; grid-template-columns: minmax(0, 1fr); gap: .65rem; align-items: start; }
.dashboard-reports.with-breakdown { grid-template-columns: minmax(0, 13fr) minmax(0, 7fr); align-items: stretch; }
.currency-filter { flex: 0 0 auto; }
.dashboard-preferences {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: .55rem;
  padding: .4rem .65rem;
}
@media (max-width: 991px) {
  .dashboard-reports, .dashboard-reports.with-breakdown { grid-template-columns: minmax(0, 1fr); }
}
@media (max-width: 480px) {
  .dashboard-kpis { grid-template-columns: repeat(2, minmax(0, 1fr)); }
}
</style>
