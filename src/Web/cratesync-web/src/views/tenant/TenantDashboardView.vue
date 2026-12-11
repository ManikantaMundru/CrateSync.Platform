<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { useAuthStore } from '@/stores/auth'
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
const busy = ref(false)
const error = ref('')
let request: AbortController | null = null
let generation = 0
let timer: ReturnType<typeof setInterval> | undefined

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

async function refresh(reset = false) {
  if (!tenant.value || !auth.isAuthenticated) return
  operations.value = null
  operationsError.value = ''
  warehouseData.value = null
  warehouseError.value = ''
  financeData.value = null
  financeError.value = ''
  if (!reset && filter.value.from && filter.value.to && filter.value.from > filter.value.to) {
    generation++
    request?.abort()
    busy.value = false
    error.value = 'From date must not be after To date.'
    overview.value = null
    return
  }

  request?.abort()
  const controller = new AbortController()
  request = controller
  const current = ++generation
  const tenantId = tenant.value.tenantId
  const isCurrent = () => current === generation && tenantId === tenant.value?.tenantId
  busy.value = true
  error.value = ''
  try {
    const access = await getDashboardCapabilities(controller.signal)
    if (!isCurrent()) return
    capabilities.value = access
    // A membership change must never leave previously authorized amounts visible.
    overview.value = null
    if (filter.value.warehouseId && !access.warehouses.some(w => w.id === filter.value.warehouseId))
      filter.value = { ...filter.value, warehouseId: '' }
    const result = await getDashboardOverview(filter.value, controller.signal)
    if (!isCurrent()) return
    overview.value = result
    filter.value = { ...filter.value, from: result.from, to: result.to }
    const currencies = result.currencies.map(row => row.currency)
    if (!currencies.includes(currency.value) && !currency.value)
      currency.value = access.baseCurrency && currencies.includes(access.baseCurrency)
        ? access.baseCurrency : currencies[0] ?? ''
    const administered = access.administeredWarehouseIds ?? []
    if (administered.length && (filter.value.warehouseId ? administered.includes(filter.value.warehouseId) : !access.tenantWide)) {
      try {
        const data = await getWarehouseDashboard(filter.value, controller.signal)
        if (isCurrent()) {
          warehouseData.value = data
          if (!currency.value) currency.value = data.paymentMethods[0]?.currency ?? data.outstandingInvoices[0]?.currency ?? ''
        }
      } catch (exception) {
        if (isCurrent() && !controller.signal.aborted)
          warehouseError.value = exception instanceof Error ? exception.message : 'Unable to load warehouse operations.'
      }
    }
    if (access.canViewFinancialPerformance && isCurrent()) {
      try {
        const data = await getFinanceDashboard(filter.value, controller.signal)
        if (isCurrent()) financeData.value = data
      } catch (exception) {
        if (isCurrent() && !controller.signal.aborted)
          financeError.value = exception instanceof Error ? exception.message : 'Unable to load financial performance.'
      }
    }
    if (isCurrent() && !availableCurrencies.value.includes(currency.value)) {
      currency.value = access.baseCurrency && availableCurrencies.value.includes(access.baseCurrency)
        ? access.baseCurrency : availableCurrencies.value[0] ?? ''
    }
    if (access.canViewOperations && isCurrent()) {
      try {
        const analytics = await getDashboardOperations(filter.value, controller.signal)
        if (isCurrent()) operations.value = analytics
      } catch (exception) {
        if (isCurrent() && !controller.signal.aborted)
          operationsError.value = exception instanceof Error ? exception.message : 'Unable to load operational performance.'
      }
    }
  } catch (exception) {
    if (!isCurrent() || controller.signal.aborted) return
    overview.value = null
    error.value = exception instanceof Error ? exception.message : 'Unable to load dashboard.'
  } finally {
    if (isCurrent()) busy.value = false
  }
}

function apply(next: DashboardFilter) {
  filter.value = next
  overview.value = null
  void refresh()
}
function refreshVisible() {
  if (document.visibilityState === 'visible' && !busy.value) void refresh()
}
watch(() => [tenant.value?.tenantId, auth.isAuthenticated], () => {
  generation++
  request?.abort()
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
  void refresh(true)
}, { immediate: true, flush: 'sync' })
onMounted(() => {
  timer = setInterval(refreshVisible, 60_000)
  document.addEventListener('visibilitychange', refreshVisible)
})
onBeforeUnmount(() => {
  generation++
  request?.abort()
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
        :busy="busy" @apply="apply" @refresh="refresh()" />
      <label v-if="availableCurrencies.length" class="currency-filter">
        <span class="visually-hidden">Reporting currency</span>
        <select v-model="currency" class="form-select form-select-sm">
          <option v-for="code in availableCurrencies" :key="code" :value="code">{{ code }}</option>
        </select>
      </label>
    </header>
    <div v-if="error" class="alert alert-danger mb-0" role="alert">{{ error }}
      <button class="btn btn-sm btn-outline-danger ms-2" @click="refresh()">Retry</button>
    </div>
    <p v-if="busy && !overview" class="small mb-0" role="status">Loading dashboard…</p>
    <template v-if="overview">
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
              {{ busy ? 'Loading report…' : (report.startsWith('finance-') ? financeError : operationReports.includes(report) ? operationsError : warehouseError) || 'No report data available.' }}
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
              {{ busy ? 'Loading report…' : (report.startsWith('finance-') ? financeError : operationReports.includes(report) ? operationsError : warehouseError) || 'No report data available.' }}
            </p>
          </template>
        </DashboardReportPanel>
      </div>
      <small class="text-body-secondary">
        Updated {{ new Date(overview.asOfUtc).toLocaleTimeString() }} · Refreshes every minute ·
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
@media (max-width: 991px) {
  .dashboard-reports, .dashboard-reports.with-breakdown { grid-template-columns: minmax(0, 1fr); }
}
@media (max-width: 480px) {
  .dashboard-kpis { grid-template-columns: repeat(2, minmax(0, 1fr)); }
}
</style>
