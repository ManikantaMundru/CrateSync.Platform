<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { apiFetch, apiResponse } from '@/services/api'
import { useAuthStore } from '@/stores/auth'
import ReportSchedulesPanel from './ReportSchedulesPanel.vue'
import ReportRecipientsPanel from './ReportRecipientsPanel.vue'

interface Column { key: string; label: string; type: string }
interface Definition {
  id: string; title: string; category: string; description: string
  usesDateRange: boolean; usesWarehouse: boolean; columns: Column[]
}
type Cell = string | number | null
interface ReportResult { report: Definition; asOfUtc: string; rows: Cell[][]; totals?: { label: string; currency: string | null; value: number }[] }
interface Warehouse { id: string; name: string }

const auth = useAuthStore()
const canManageRecipients = computed(() => auth.isAuthenticated && !!auth.me?.currentTenant &&
  (auth.isSuperAdmin || auth.me.currentTenant.roles.some(role => ['TenantOwner', 'TenantAdmin', 'Finance'].includes(role))))
const activeTab = ref<'reports' | 'recipients' | 'schedules'>('reports')
const definitions = ref<Definition[]>([])
const warehouses = ref<Warehouse[]>([])
const reportId = ref('')
const search = ref('')
const warehouseId = ref('')
const today = () => new Date().toISOString().slice(0, 10)
const from = ref(today().slice(0, 8) + '01')
const to = ref(today())
const result = ref<ReportResult | null>(null)
const loading = ref(false)
const exporting = ref(false)
const error = ref('')
const page = ref(1)
const sortIndex = ref(-1)
const descending = ref(false)
const definition = computed(() => definitions.value.find(item => item.id === reportId.value))
const pageSize = 50
const sortedRows = computed(() => {
  const rows = [...(result.value?.rows ?? [])]
  const index = sortIndex.value
  if (index < 0) return rows
  return rows.sort((a, b) => {
    const x = a[index]
    const y = b[index]
    if (x == null) return y == null ? 0 : 1
    if (y == null) return -1
    const comparison = typeof x === 'number' && typeof y === 'number'
      ? x - y : String(x).localeCompare(String(y))
    return descending.value ? -comparison : comparison
  })
})
const pageCount = computed(() => Math.max(1, Math.ceil(sortedRows.value.length / pageSize)))
const visibleRows = computed(() => sortedRows.value.slice((page.value - 1) * pageSize, page.value * pageSize))
let request: AbortController | undefined
let catalogueRequest: AbortController | undefined
let exportRequest: AbortController | undefined

function invalidate() {
  request?.abort()
  exportRequest?.abort()
  loading.value = false
  exporting.value = false
  result.value = null
  page.value = 1
  sortIndex.value = -1
  error.value = ''
}

async function loadCatalogue() {
  catalogueRequest?.abort()
  activeTab.value = 'reports'
  invalidate()
  definitions.value = []
  warehouses.value = []
  reportId.value = ''
  warehouseId.value = ''
  search.value = ''
  if (!auth.isAuthenticated || !auth.me?.currentTenant) return
  const controller = new AbortController()
  catalogueRequest = controller
  try {
    const items = await apiFetch<Definition[]>('/api/reports', { signal: controller.signal })
    if (controller.signal.aborted) return
    definitions.value = items
    reportId.value = items[0]?.id ?? ''
    const capabilities = await apiFetch<{ warehouses: Warehouse[] }>('/api/dashboard/capabilities', { signal: controller.signal })
    if (!controller.signal.aborted) warehouses.value = capabilities.warehouses
  } catch (exception) {
    if (!controller.signal.aborted) error.value = exception instanceof Error ? exception.message : 'Unable to load reports.'
  }
}

function queryPath(excel = false) {
  const selected = definition.value
  if (!selected) throw new Error('Select a report.')
  const query = new URLSearchParams()
  if (selected.usesDateRange) {
    if (from.value) query.set('from', from.value)
    if (to.value) query.set('to', to.value)
  }
  if (selected.usesWarehouse && warehouseId.value) query.set('warehouseId', warehouseId.value)
  if (search.value.trim()) query.set('search', search.value.trim())
  return `/api/reports/${encodeURIComponent(selected.id)}${excel ? '/excel' : ''}?${query}`
}

async function run() {
  invalidate()
  const controller = new AbortController()
  request = controller
  loading.value = true
  try {
    const response = await apiFetch<ReportResult>(queryPath(), { signal: controller.signal })
    if (!controller.signal.aborted) result.value = response
  } catch (exception) {
    if (!controller.signal.aborted) error.value = exception instanceof Error ? exception.message : 'Report failed.'
  } finally {
    if (request === controller) loading.value = false
  }
}

async function download() {
  const controller = new AbortController()
  exportRequest = controller
  exporting.value = true
  error.value = ''
  try {
    const response = await apiResponse(queryPath(true), { signal: controller.signal })
    const blob = await response.blob()
    if (controller.signal.aborted) return
    const url = URL.createObjectURL(blob)
    const anchor = document.createElement('a')
    anchor.href = url
    anchor.download = `${reportId.value}-${today()}.xlsx`
    document.body.appendChild(anchor)
    anchor.click()
    anchor.remove()
    setTimeout(() => URL.revokeObjectURL(url), 1000)
  } catch (exception) {
    if (!controller.signal.aborted) error.value = exception instanceof Error ? exception.message : 'Export failed.'
  } finally {
    if (exportRequest === controller) exporting.value = false
  }
}

function sort(index: number) {
  descending.value = sortIndex.value === index ? !descending.value : false
  sortIndex.value = index
  page.value = 1
}

function format(value: Cell | undefined, type: string) {
  if (value == null) return '—'
  if (type === 'datetime') return String(value).replace('T', ' ').slice(0, 16)
  return typeof value === 'number' ? value.toLocaleString(undefined, { maximumFractionDigits: 4 }) : value
}

watch(() => [auth.isAuthenticated, auth.me?.userId, auth.me?.currentTenant?.tenantId, auth.me?.currentTenant?.roles.join(',')], loadCatalogue, { immediate: true, flush: 'sync' })
watch([reportId, warehouseId, from, to, search], invalidate, { flush: 'sync' })
onBeforeUnmount(() => { catalogueRequest?.abort(); invalidate() })
</script>

<template>
  <section class="page-stack">
    <div class="page-heading">
      <div>
        <p class="eyebrow">Business intelligence</p>
        <h1>Reports</h1>
        <p>Analyse operational and financial records and export a complete filtered workbook.</p>
      </div>
    </div>
    <div v-if="canManageRecipients" class="d-flex gap-2 mb-3">
      <button type="button" class="btn" :class="activeTab === 'reports' ? 'btn-primary' : 'btn-outline-primary'" @click="activeTab = 'reports'">Reports</button>
      <button type="button" class="btn" :class="activeTab === 'recipients' ? 'btn-primary' : 'btn-outline-primary'" @click="invalidate(); activeTab = 'recipients'">Email recipients</button>
      <button type="button" class="btn" :class="activeTab === 'schedules' ? 'btn-primary' : 'btn-outline-primary'" @click="invalidate(); activeTab = 'schedules'">Scheduled reports</button>
    </div>
    <ReportSchedulesPanel v-if="activeTab === 'schedules' && canManageRecipients" :key="auth.me?.currentTenant?.tenantId + ':' + auth.me?.userId" />
    <ReportRecipientsPanel v-else-if="activeTab === 'recipients' && canManageRecipients"
      :key="auth.me?.currentTenant?.tenantId + ':' + auth.me?.userId" />
    <section v-else class="section-block">
      <form class="row g-3 align-items-end mb-3" @submit.prevent="run">
        <div class="col-12 col-lg-4">
          <label for="report" class="form-label">Report</label>
          <select id="report" v-model="reportId" class="form-select">
            <option v-for="item in definitions" :key="item.id" :value="item.id">
              {{ item.category }} — {{ item.title }}
            </option>
          </select>
        </div>
        <div v-if="definition?.usesDateRange" class="col-6 col-lg-2">
          <label for="report-from" class="form-label">From (UTC)</label>
          <input id="report-from" v-model="from" type="date" class="form-control" required>
        </div>
        <div v-if="definition?.usesDateRange" class="col-6 col-lg-2">
          <label for="report-to" class="form-label">To (UTC)</label>
          <input id="report-to" v-model="to" type="date" class="form-control" required>
        </div>
        <div v-if="definition?.usesWarehouse" class="col-12 col-lg-4">
          <label for="report-warehouse" class="form-label">Warehouse</label>
          <select id="report-warehouse" v-model="warehouseId" class="form-select">
            <option value="">All warehouses</option>
            <option v-for="warehouse in warehouses" :key="warehouse.id" :value="warehouse.id">{{ warehouse.name }}</option>
          </select>
        </div>
        <div class="col-12 col-lg-4">
          <label for="report-search" class="form-label">Search report text</label>
          <input id="report-search" v-model="search" class="form-control" maxlength="100"
                 placeholder="Customer, product, batch, status…">
        </div>
        <div class="col-12 d-flex flex-wrap gap-2">
          <button class="btn btn-primary" :disabled="!definition || loading || exporting">Run report</button>
          <button type="button" class="btn btn-outline-success" :disabled="!result || loading || exporting" @click="download">
            {{ exporting ? 'Preparing workbook…' : 'Download Excel' }}
          </button>
        </div>
      </form>
      <p v-if="definition" class="text-body-secondary">{{ definition.description }}</p>
      <div v-if="error" class="alert alert-danger" role="alert">{{ error }}</div>
      <p v-if="loading" role="status">Generating report…</p>
      <div v-if="result" class="card">
        <div class="card-body">
          <h2 class="h5">{{ result.report.title }}</h2>
          <p class="text-body-secondary small">{{ result.rows.length.toLocaleString() }} rows · Generated {{ format(result.asOfUtc, 'datetime') }} UTC</p>
          <div v-if="result.totals?.length" class="row g-2 mb-3">
            <div v-for="metric in result.totals" :key="metric.label + ':' + metric.currency" class="col-6 col-lg-3">
              <div class="border rounded p-3 h-100">
                <div class="small text-body-secondary">{{ metric.label }}</div>
                <div class="h5 mb-0">{{ metric.currency ?? '' }} {{ format(metric.value, 'number') }}</div>
              </div>
            </div>
          </div>
          <p v-if="!result.rows.length">No matching records.</p>
          <div v-else class="table-responsive">
            <table class="table table-striped table-hover align-middle">
              <thead>
                <tr>
                  <th v-for="(column, index) in result.report.columns" :key="column.key" scope="col"
                      :aria-sort="sortIndex === index ? (descending ? 'descending' : 'ascending') : 'none'">
                    <button type="button" class="btn btn-sm text-nowrap fw-semibold" @click="sort(index)">
                      {{ column.label }} {{ sortIndex === index ? (descending ? '↓' : '↑') : '' }}
                    </button>
                  </th>
                </tr>
              </thead>
              <tbody>
                <tr v-for="(row, rowIndex) in visibleRows" :key="rowIndex">
                  <td v-for="(column, index) in result.report.columns" :key="column.key"
                      :class="column.type === 'number' ? 'text-end text-nowrap' : 'text-nowrap'">
                    {{ format(row[index], column.type) }}
                  </td>
                </tr>
              </tbody>
            </table>
          </div>
          <div class="d-flex justify-content-between align-items-center mt-3">
            <button class="btn btn-sm btn-outline-secondary" :disabled="page <= 1" @click="page--">Previous</button>
            <span>Page {{ page }} of {{ pageCount }}</span>
            <button class="btn btn-sm btn-outline-secondary" :disabled="page >= pageCount" @click="page++">Next</button>
          </div>
          <p class="small text-body-secondary mt-2 mb-0">Excel contains all matching rows, not only the current page. Export reads fresh data. Monetary amounts are not combined across currencies.</p>
        </div>
      </div>
    </section>
  </section>
</template>
