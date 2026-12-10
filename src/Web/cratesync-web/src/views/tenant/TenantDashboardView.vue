<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { useAuthStore } from '@/stores/auth'
import DashboardMetricCard from '@/components/dashboard/DashboardMetricCard.vue'
import DashboardWidget from '@/components/dashboard/DashboardWidget.vue'
import DashboardBarTable from '@/components/dashboard/DashboardBarTable.vue'
import DashboardFilters from '@/components/dashboard/DashboardFilters.vue'
import OperationsDashboard from '@/components/dashboard/OperationsDashboard.vue'
import WarehouseDashboard from '@/components/dashboard/WarehouseDashboard.vue'
import {
  getDashboardCapabilities, getDashboardOverview, getDashboardOperations, getWarehouseDashboard, formatDashboardMoney,
  type DashboardCapabilities, type DashboardFilter, type DashboardOverview, type DashboardOperations, type WarehouseDashboardData,
} from '@/services/dashboard'

const auth = useAuthStore()
const tenant = computed(() => auth.me?.currentTenant ?? null)
const capabilities = ref<DashboardCapabilities | null>(null)
const overview = ref<DashboardOverview | null>(null)
const operations = ref<DashboardOperations | null>(null)
const operationsError = ref('')
const warehouseData = ref<WarehouseDashboardData | null>(null)
const warehouseError = ref('')
const filter = ref<DashboardFilter>({ from: '', to: '', warehouseId: '' })
const currency = ref('')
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
  ...(warehouseData.value?.paymentMethods.map(row => row.currency) ?? []),
  ...(warehouseData.value?.outstandingInvoices.map(row => row.currency) ?? []),
])].sort())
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
    if (!currencies.includes(currency.value))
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
  <section class="page-stack">
    <div class="page-heading">
      <div>
        <p class="eyebrow">{{ tenant?.name ?? 'Organisation workspace' }}</p>
        <h1>{{ title }}</h1>
        <p>Sales, collections and inventory within your authorized scope.</p>
      </div>
      <small v-if="overview" class="text-body-secondary">
        Updated {{ new Date(overview.asOfUtc).toLocaleTimeString() }} · Refreshes every minute
      </small>
    </div>

    <DashboardFilters v-if="capabilities" :filter="filter" :capabilities="capabilities"
      :busy="busy" @apply="apply" @refresh="refresh()" />
    <small v-if="capabilities" class="text-body-secondary">
      Reporting timezone: {{ capabilities.timeZone }}. Stock and receivables are current balances, not historical snapshots.
    </small>
    <div v-if="error" class="alert alert-danger" role="alert">{{ error }}
      <button class="btn btn-sm btn-outline-danger ms-2" @click="refresh()">Retry</button>
    </div>
    <p v-if="busy && !overview" role="status">Loading dashboard…</p>

    <template v-if="overview">
      <div class="row g-3">
        <div class="col-6 col-xl-3">
          <DashboardMetricCard label="Fulfilled orders" :value="overview.orders.fulfilled" description="Selected period" />
        </div>
        <div class="col-6 col-xl-3">
          <DashboardMetricCard label="Awaiting dispatch" :value="overview.orders.awaitingDispatch" description="Current" />
        </div>
        <div class="col-6 col-xl-3">
          <DashboardMetricCard label="Available stock" :value="overview.stock.available.toLocaleString()" description="Packages · current" />
        </div>
        <div class="col-6 col-xl-3">
          <DashboardMetricCard label="Awaiting invoice" :value="overview.orders.missingInvoices" description="Fulfilled in selected period" />
        </div>
      </div>

      <div v-if="availableCurrencies.length" class="d-flex align-items-center gap-2 flex-wrap">
        <label for="dashboard-currency" class="form-label mb-0">Reporting currency</label>
        <select id="dashboard-currency" v-model="currency" class="form-select w-auto">
          <option v-for="code in availableCurrencies" :key="code" :value="code">{{ code }}</option>
        </select>
      </div>
      <div v-if="money" class="row g-3">
        <div class="col-6 col-xl-3">
          <DashboardMetricCard label="Gross fulfilled sales" :value="format(money.grossSales)" description="Before credit notes · period" />
        </div>
        <div class="col-6 col-xl-3">
          <DashboardMetricCard label="Net collections" :value="format(money.netCollections)" description="Receipts less refunds · period" />
        </div>
        <div class="col-6 col-xl-3">
          <DashboardMetricCard label="Outstanding" :value="format(money.outstanding)" description="Current balance" />
        </div>
        <div class="col-6 col-xl-3">
          <DashboardMetricCard label="Overdue" :value="format(money.overdue)" description="Current past-due balance" />
        </div>
      </div>
      <p v-else-if="capabilities?.canViewCollections" class="text-body-secondary">No monetary activity in this scope.</p>

      <div class="row g-3">
        <div v-if="money" class="col-12 col-xl-6">
          <DashboardWidget title="Sales and collections" description="Selected reporting period; not a cash balance.">
            <DashboardBarTable :rows="collections" :format="format" />
          </DashboardWidget>
        </div>
        <div v-if="money" class="col-12 col-xl-6">
          <DashboardWidget title="Receivables" description="Current balances across all dates.">
            <DashboardBarTable :rows="[
              { label: 'Outstanding', value: money.outstanding },
              { label: 'Overdue (part of outstanding)', value: money.overdue },
              { label: 'Refund liability', value: money.refundLiability },
            ]" :format="format" />
          </DashboardWidget>
        </div>
        <div class="col-12 col-xl-6">
          <DashboardWidget title="Order pipeline" description="Current dispatch queue and period fulfilments.">
            <DashboardBarTable :rows="orders" />
          </DashboardWidget>
        </div>
        <div class="col-12 col-xl-6">
          <DashboardWidget title="Inventory" description="Current quantities; available and reserved are parts of on-hand stock.">
            <DashboardBarTable :rows="stock" />
          </DashboardWidget>
        </div>
      </div>
      <div v-if="overview.orders.missingInvoices > 0" class="alert alert-warning">
        {{ overview.orders.missingInvoices }} fulfilled order(s) in this period are awaiting invoice registration.
        Refresh later or contact Finance if they remain outstanding.
      </div>
      <div v-if="warehouseError" class="alert alert-warning" role="alert">{{ warehouseError }}</div>
      <WarehouseDashboard v-if="warehouseData && tenant && capabilities"
        :data="warehouseData" :currency="currency" :tenant-id="tenant.tenantId" :time-zone="capabilities.timeZone" />
      <div v-if="operationsError" class="alert alert-warning" role="alert">{{ operationsError }}</div>
      <OperationsDashboard v-if="operations && capabilities?.canViewOperations && tenant"
        :data="operations" :currency="currency" :from="overview.from" :to="overview.to"
        :tenant-id="tenant.tenantId" :time-zone="capabilities.timeZone" />
    </template>
  </section>
</template>
