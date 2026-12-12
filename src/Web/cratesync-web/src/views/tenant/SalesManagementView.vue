<script setup lang="ts">
import { computed, onMounted, reactive, ref, watch } from 'vue'
import { CButton, CModal, CModalHeader, CModalTitle, CModalBody, CModalFooter } from '@coreui/vue'
import { apiFetch, apiReference } from '@/services/api'
import SalesOrderInvoicePanel from './SalesOrderInvoicePanel.vue'
import { useAuthStore } from '@/stores/auth'
interface Warehouse {
  id: string
  name: string
}
interface Customer {
  id: string
  name: string
  isActive?: boolean
  status?: string
}
interface Stock {
  id: string
  productVarietyId: string
  productName: string
  varietyName: string
  batchId: string
  batchCode: string | null
  originCountry: string
  fruitsPerPack: number | null
  packWeightKg: number | null
  available: number
  sellingPrice: number | null
  sellingCurrency: string | null
  originalReceivedAtUtc: string | null
}
interface Order {
  id: string
  orderNumber: string
  customerId: string
  warehouseId: string
  status: string | number
  totalAmount: number
  currency: string | null
  reservationFailureReason: string | null
}
interface Line {
  id: string
  productVarietyId: string
  batchId: string
  batchCode: string | null
  quantity: number
  packSize: number
  fruitsPerPack: number | null
  unitPrice: number
  currency: string
  lineTotal: number
  originCountry: string
}
interface Detail extends Order {
  updatedAtUtc: string
  lines: Line[]
  addressLine1: string
  city: string
  country: string
}
const auth = useAuthStore()
const tenant = computed(() => auth.me?.currentTenant)
const canOverrideCredit = computed(
  () => tenant.value?.accessMode === 'SuperAdmin' || tenant.value?.roles.includes('TenantOwner')
)
const overrideOpen = ref(false),
  overrideReason = ref(''),
  overrideOrder = ref<{ id: string; total: number; currency: string; updatedAtUtc: string } | null>(
    null
  )
const canAdmin = (id: string) =>
  tenant.value?.accessMode === 'SuperAdmin' ||
  tenant.value?.roles.includes('TenantOwner') ||
  tenant.value?.roles.includes('TenantAdmin') ||
  tenant.value?.warehouses.some((w) => w.warehouseId === id && w.role === 'WarehouseAdmin')
const warehouses = ref<Warehouse[]>([]),
  customers = ref<Customer[]>([]),
  orders = ref<Order[]>([]),
  stock = ref<Stock[]>([])
const selected = ref<Detail | null>(null),
  creating = ref(false),
  busy = ref(false),
  error = ref(''),
  filter = ref('')
const form = reactive({
  customerId: '',
  warehouseId: '',
  orderNumber: '',
  addressLine1: '',
  addressLine2: '',
  city: '',
  province: '',
  postalCode: '',
  country: 'India',
})
const stockId = ref(''),
  quantity = ref<number | string>(1)
const status = (v: string | number) =>
  typeof v === 'number'
    ? ['', 'Draft', 'Confirmed', 'Allocated', 'Dispatched', 'Fulfilled', 'Cancelled'][v] ??
      String(v)
    : v
const search = ref(''),
  warehouseFilter = ref(''),
  page = ref(1),
  pageSize = ref(10)
const detailTab = ref<'Overview' | 'Order lines' | 'Delivery' | 'Invoice'>('Overview')
const mobileDetail = ref(false),
  picker = ref(false),
  productSearch = ref(''),
  confirmCancel = ref(false)
const filtered = computed(() =>
  orders.value.filter(
    (o) =>
      (!filter.value || status(o.status) === filter.value) &&
      (!warehouseFilter.value || o.warehouseId === warehouseFilter.value) &&
      [o.orderNumber, customerName(o.customerId), warehouseName(o.warehouseId)].some((v) =>
        v.toLowerCase().includes(search.value.trim().toLowerCase())
      )
  )
)
const pages = computed(() => Math.max(1, Math.ceil(filtered.value.length / pageSize.value)))
const visibleOrders = computed(() =>
  filtered.value.slice((page.value - 1) * pageSize.value, page.value * pageSize.value)
)
watch([search, warehouseFilter, filter, pageSize], () => (page.value = 1))
watch(pages, (value) => {
  if (page.value > value) page.value = value
})
const tabs = computed(() => {
  const result: Array<'Overview' | 'Order lines' | 'Delivery' | 'Invoice'> = ['Overview', 'Order lines', 'Delivery']
  const order = selected.value
  if (order && (canAdmin(order.warehouseId) || tenant.value?.roles.includes('Finance')))
    result.push('Invoice')
  return result
})
const canEdit = computed(
  () =>
    !!selected.value &&
    status(selected.value.status) === 'Draft' &&
    canAdmin(selected.value.warehouseId)
)
const matches = computed(() =>
  eligible.value.filter((s) =>
    [s.productName, s.varietyName, s.batchCode, s.originCountry]
      .join(' ')
      .toLowerCase()
      .includes(productSearch.value.trim().toLowerCase())
  )
)
const validQuantity = computed(
  () =>
    !!chosen.value &&
    Number.isInteger(Number(quantity.value)) &&
    Number(quantity.value) > 0 &&
    Number(quantity.value) <= chosen.value.available
)
interface FifoSelection {
  productVarietyId: string
  originCountry: string
  quantity: number
  packWeightKg: number | null
  fruitsPerPack: number | null
  currency: string
}
interface FifoLine {
  balanceId: string
  batchId: string
  batchCode: string
  originalReceivedAtUtc: string
  quantity: number
  sellingPrice: number
  currency: string
}
interface FifoPlan {
  requested: number
  allocated: number
  shortfall: number
  lines: FifoLine[]
}
const pickerMode = ref<'manual' | 'fifo'>('manual')
const fifoKey = ref(''),
  fifoQuantity = ref<number | string>(1),
  fifoPlan = ref<FifoPlan | null>(null),
  fifoSelection = ref<FifoSelection | null>(null)
const groupKey = (s: Stock) =>
  JSON.stringify([
    s.productVarietyId,
    s.originCountry,
    s.packWeightKg,
    s.fruitsPerPack,
    s.sellingCurrency,
  ])
const fifoGroups = computed(() => {
  const groups = new Map<string, { key: string; stock: Stock; available: number }>()
  for (const s of eligible.value.filter((s) => s.originalReceivedAtUtc)) {
    const key = groupKey(s),
      group = groups.get(key)
    if (group) group.available += s.available
    else groups.set(key, { key, stock: s, available: s.available })
  }
  return [...groups.values()]
})
const fifoGroup = computed(() => fifoGroups.value.find((g) => g.key === fifoKey.value))
const fifoTotal = computed(
  () => fifoPlan.value?.lines.reduce((sum, l) => sum + l.quantity * l.sellingPrice, 0) ?? 0
)
watch([fifoKey, fifoQuantity, pickerMode], () => {
  fifoPlan.value = null
  fifoSelection.value = null
})
async function previewFifo() {
  const o = selected.value,
    g = fifoGroup.value,
    q = Number(fifoQuantity.value)
  if (!o || !canEdit.value || !g || !Number.isInteger(q) || q <= 0) return
  const selection: FifoSelection = {
    productVarietyId: g.stock.productVarietyId,
    originCountry: g.stock.originCountry,
    quantity: q,
    packWeightKg: g.stock.packWeightKg,
    fruitsPerPack: g.stock.fruitsPerPack,
    currency: g.stock.sellingCurrency!,
  }
  fifoPlan.value = null
  fifoSelection.value = null
  await run(async () => {
    fifoPlan.value = await apiFetch<FifoPlan>(`/api/sales-orders/${o.id}/fifo-preview`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(selection),
    })
    fifoSelection.value = selection
  })
}
async function applyFifo() {
  const o = selected.value,
    plan = fifoPlan.value,
    selection = fifoSelection.value
  if (!o || !canEdit.value || !plan || !selection || plan.shortfall !== 0 || !plan.lines.length)
    return
  await run(async () => {
    try {
      await apiFetch(`/api/sales-orders/${o.id}/fifo-lines`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ selection, expectedLines: plan.lines }),
      })
    } catch (e) {
      fifoPlan.value = null
      fifoSelection.value = null
      throw e
    }
    picker.value = false
    fifoPlan.value = null
    fifoSelection.value = null
    await loadOrders()
    await selectOrder(o.id)
  })
}
const editingLine = ref<Line | null>(null),
  editedQuantity = ref<number | string>(1)
const editAvailable = computed(
  () =>
    stock.value.find(
      (s) =>
        s.batchId === editingLine.value?.batchId &&
        s.productVarietyId === editingLine.value?.productVarietyId &&
        s.originCountry === editingLine.value?.originCountry
    )?.available
)
const validEdit = computed(
  () =>
    Number.isInteger(Number(editedQuantity.value)) &&
    Number(editedQuantity.value) > 0 &&
    (editAvailable.value === undefined || Number(editedQuantity.value) <= editAvailable.value)
)
function openEdit(line: Line) {
  editingLine.value = line
  editedQuantity.value = line.quantity
  error.value = ''
}
async function saveQuantity() {
  const o = selected.value,
    l = editingLine.value
  if (!o || !l || !validEdit.value || !canEdit.value) return
  await run(async () => {
    await apiFetch(`/api/sales-orders/${o.id}/lines/${l.id}/quantity`, {
      method: 'PATCH',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ quantity: Number(editedQuantity.value) }),
    })
    editingLine.value = null
    await loadOrders()
    await selectOrder(o.id)
  })
}
function openPicker() {
  pickerMode.value = 'manual'
  fifoKey.value = ''
  fifoQuantity.value = 1
  fifoPlan.value = null
  fifoSelection.value = null
  stockId.value = ''
  quantity.value = 1
  productSearch.value = ''
  picker.value = true
}
function backToList() {
  if (busy.value) return
  mobileDetail.value = false
  creating.value = false
  selected.value = null
  picker.value = false
}
function badgeClass(v: string | number) {
  return 'sales-status sales-status--' + status(v).toLowerCase()
}

const eligible = computed(() =>
  stock.value
    .filter(
      (s) =>
        s.available > 0 &&
        s.batchCode &&
        s.sellingPrice != null &&
        s.sellingPrice > 0 &&
        s.sellingCurrency &&
        (s.fruitsPerPack != null || s.packWeightKg != null) &&
        (!selected.value?.currency || selected.value.currency === s.sellingCurrency) &&
        !selected.value?.lines.some(
          (l) =>
            l.batchId === s.batchId &&
            l.productVarietyId === s.productVarietyId &&
            l.originCountry === s.originCountry
        )
    )
    .sort(
      (a, b) =>
        (a.originalReceivedAtUtc ?? '9999').localeCompare(b.originalReceivedAtUtc ?? '9999') ||
        a.id.localeCompare(b.id)
    )
)
const chosen = computed(() => eligible.value.find((s) => s.id === stockId.value))
const money = (n: number, c: string | null) =>
  (c ?? '') +
  ' ' +
  n.toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 })
const customerName = (id: string) => customers.value.find((c) => c.id === id)?.name ?? id
const warehouseName = (id: string) => warehouses.value.find((w) => w.id === id)?.name ?? id
async function loadOrders() {
  orders.value = await apiFetch<Order[]>('/api/sales-orders')
}
async function selectOrder(id: string) {
  const detail = await apiFetch<Detail>(`/api/sales-orders/${id}`)
  if (selected.value?.id !== detail.id) detailTab.value = 'Order lines'
  selected.value = detail
  mobileDetail.value = true
  creating.value = false
  stockId.value = ''
  quantity.value = 1
  stock.value =
    status(detail.status) === 'Draft' && canAdmin(detail.warehouseId)
      ? await apiFetch<Stock[]>(`/api/inventory?warehouseId=${detail.warehouseId}`)
      : []
}
async function run(work: () => Promise<void>) {
  if (busy.value) return
  busy.value = true
  error.value = ''
  try {
    await work()
  } catch (e) {
    error.value = e instanceof Error ? e.message : 'Unable to complete request.'
  } finally {
    busy.value = false
  }
}
onMounted(
  () =>
    void run(async () => {
      warehouses.value = await apiReference<Warehouse[]>('/api/Warehouse')
      const all: Customer[] = []
      for (let page = 1; page <= 100; page++) {
        const result = await apiFetch<{ items: Customer[]; totalCount: number }>(
          `/api/Customer?page=${page}&pageSize=50`
        )
        all.push(...result.items)
        if (!result.items.length || all.length >= result.totalCount) break
      }
      customers.value = all
      await loadOrders()
    })
)
function newOrder() {
  mobileDetail.value = true
  selected.value = null
  creating.value = true
  Object.assign(form, {
    customerId: '',
    warehouseId: '',
    orderNumber:
      'SO-' + new Date().getFullYear() + '-' + crypto.randomUUID().slice(0, 8).toUpperCase(),
    addressLine1: '',
    addressLine2: '',
    city: '',
    province: '',
    postalCode: '',
    country: 'India',
  })
}
async function create() {
  await run(async () => {
    const result = await apiFetch<string>('/api/sales-orders', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(form),
    })
    await loadOrders()
    await selectOrder(result)
  })
}
async function addLine() {
  const s = chosen.value
  const o = selected.value
  const q = Number(quantity.value)
  if (!s || !o || !Number.isInteger(q) || q <= 0 || q > s.available) return
  await run(async () => {
    await apiFetch(`/api/sales-orders/${o.id}/batch-lines`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({
        productVarietyId: s.productVarietyId,
        originCountry: s.originCountry,
        batchId: s.batchId,
        quantity: q,
      }),
    })
    picker.value = false
    await loadOrders()
    await selectOrder(o.id)
  })
}
async function removeLine(line: Line) {
  const id = selected.value?.id
  if (!id) return
  await run(async () => {
    await apiFetch(`/api/sales-orders/${id}/lines/${line.id}`, { method: 'DELETE' })
    await loadOrders()
    await selectOrder(id)
  })
}
function openCreditOverride() {
  const o = selected.value
  if (!o || !o.currency || !canOverrideCredit.value || status(o.status) !== 'Draft') return
  overrideOrder.value = {
    id: o.id,
    total: o.totalAmount,
    currency: o.currency,
    updatedAtUtc: o.updatedAtUtc,
  }
  overrideReason.value = ''
  overrideOpen.value = true
}
async function confirmOverride() {
  const o = overrideOrder.value
  if (!o || !canOverrideCredit.value || !overrideReason.value.trim()) return
  await run(async () => {
    await apiFetch('/api/sales-orders/' + o.id + '/confirm-credit-override', {
      method: 'PATCH',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({
        reason: overrideReason.value.trim(),
        orderTotal: o.total,
        currency: o.currency,
        orderUpdatedAtUtc: o.updatedAtUtc,
      }),
    })
    overrideOpen.value = false
    await loadOrders()
    await selectOrder(o.id)
  })
}
async function transition(operation: string) {
  confirmCancel.value = false
  const id = selected.value?.id
  if (!id) return
  await run(async () => {
    await apiFetch(`/api/sales-orders/${id}/${operation}`, { method: 'PATCH' })
    await loadOrders()
    await selectOrder(id)
  })
}
function selectStock(id: string) {
  stockId.value = id
  quantity.value = 1
}
</script>
<template>
  <section class="page-stack sales-page">
    <div class="page-heading catalog-page-heading sales-heading">
      <div>
        <p class="eyebrow catalog-page-eyebrow">Sales</p>
        <h1>Sales orders</h1>
        <p>Customer orders, batch allocation and dispatch.</p>
      </div>
      <CButton
        v-if="warehouses.some((w) => canAdmin(w.id))"
        color="primary"
        :disabled="busy"
        @click="newOrder"
        >+ New order</CButton
      >
    </div>
    <div v-if="error" class="status-message status-error" role="alert">{{ error }}</div>
    <div class="sales-workspace" :class="{ 'show-detail': mobileDetail }">
      <section class="sales-shell sales-list">
        <div class="sales-filters">
          <label class="form-field sales-search"
            ><span>Search orders</span
            ><input
              v-model="search"
              class="form-control"
              placeholder="Order number, customer or warehouse"
          /></label>
          <label class="form-field"
            ><span>Warehouse</span
            ><select v-model="warehouseFilter" class="form-select">
              <option value="">All warehouses</option>
              <option v-for="w in warehouses" :key="w.id" :value="w.id">{{ w.name }}</option>
            </select></label
          >
          <label class="form-field"
            ><span>Status</span
            ><select v-model="filter" class="form-select">
              <option value="">All statuses</option>
              <option
                v-for="s in [
                  'Draft',
                  'Confirmed',
                  'Allocated',
                  'Dispatched',
                  'Fulfilled',
                  'Cancelled',
                ]"
                :key="s"
              >
                {{ s }}
              </option>
            </select></label
          >
        </div>
        <div class="sales-desktop table-responsive">
          <table class="sales-table">
            <thead>
              <tr>
                <th>Order / customer</th>
                <th>Warehouse</th>
                <th>Status</th>
                <th>Total</th>
              </tr>
            </thead>
            <tbody>
              <tr
                v-for="o in visibleOrders"
                :key="o.id"
                :class="{ selected: selected?.id === o.id }"
              >
                <td>
                  <button
                    class="sales-order-link"
                    :disabled="busy"
                    @click="run(() => selectOrder(o.id))"
                  >
                    {{ o.orderNumber }}</button
                  ><small>{{ customerName(o.customerId) }}</small>
                </td>
                <td>{{ warehouseName(o.warehouseId) }}</td>
                <td>
                  <span :class="badgeClass(o.status)">{{ status(o.status) }}</span>
                </td>
                <td>{{ money(o.totalAmount, o.currency) }}</td>
              </tr>
            </tbody>
          </table>
        </div>
        <div class="sales-mobile">
          <button
            v-for="o in visibleOrders"
            :key="o.id"
            class="sales-order-card"
            :disabled="busy"
            @click="run(() => selectOrder(o.id))"
          >
            <div class="sales-row">
              <strong>{{ o.orderNumber }}</strong
              ><span :class="badgeClass(o.status)">{{ status(o.status) }}</span>
            </div>
            <strong>{{ customerName(o.customerId) }}</strong
            ><small>{{ warehouseName(o.warehouseId) }}</small>
            <div class="sales-row">
              <strong>{{ money(o.totalAmount, o.currency) }}</strong
              ><span aria-hidden="true">›</span>
            </div>
          </button>
        </div>
        <p v-if="!filtered.length" class="sales-empty">No orders found.</p>
        <div class="sales-pagination">
          <small
            >{{ filtered.length ? (page - 1) * pageSize + 1 : 0 }}–{{
              Math.min(page * pageSize, filtered.length)
            }}
            of {{ filtered.length }}</small
          ><label class="sales-row"
            >Rows
            <select
              v-model.number="pageSize"
              aria-label="Rows per page"
              class="form-select form-select-sm"
            >
              <option :value="10">10</option>
              <option :value="25">25</option>
              <option :value="50">50</option>
            </select></label
          ><CButton
            color="secondary"
            variant="outline"
            size="sm"
            :disabled="page <= 1"
            @click="page--"
            >Previous</CButton
          ><CButton
            color="secondary"
            variant="outline"
            size="sm"
            :disabled="page >= pages"
            @click="page++"
            >Next</CButton
          >
        </div>
      </section>
      <section class="sales-shell sales-detail">
        <CButton
          class="sales-back"
          color="secondary"
          variant="outline"
          :disabled="busy"
          @click="backToList"
          >← Sales orders</CButton
        >
        <form v-if="creating" class="sales-stack" @submit.prevent="create">
          <div>
            <p class="eyebrow">New order</p>
            <h2>Create draft</h2>
          </div>
          <div class="sales-form">
            <label class="form-field"
              ><span>Customer</span
              ><select v-model="form.customerId" required class="form-select">
                <option value="">Select customer</option>
                <option
                  v-for="c in customers.filter(
                    (c) => c.isActive !== false && c.status !== 'Inactive'
                  )"
                  :key="c.id"
                  :value="c.id"
                >
                  {{ c.name }}
                </option>
              </select></label
            >
            <label class="form-field"
              ><span>Warehouse</span
              ><select v-model="form.warehouseId" required class="form-select">
                <option value="">Select warehouse</option>
                <option
                  v-for="w in warehouses.filter((w) => canAdmin(w.id))"
                  :key="w.id"
                  :value="w.id"
                >
                  {{ w.name }}
                </option>
              </select></label
            >
            <label class="form-field sales-wide"
              ><span>Order number</span
              ><input v-model="form.orderNumber" required maxlength="50" class="form-control"
            /></label>
            <label class="form-field sales-wide"
              ><span>Delivery address</span
              ><input v-model="form.addressLine1" required maxlength="200" class="form-control"
            /></label>
            <label class="form-field sales-wide"
              ><span>Address line 2</span
              ><input v-model="form.addressLine2" maxlength="200" class="form-control"
            /></label>
            <label class="form-field"
              ><span>City</span
              ><input v-model="form.city" required maxlength="100" class="form-control"
            /></label>
            <label class="form-field"
              ><span>Province</span
              ><input v-model="form.province" maxlength="100" class="form-control"
            /></label>
            <label class="form-field"
              ><span>Postal code</span
              ><input v-model="form.postalCode" maxlength="20" class="form-control"
            /></label>
            <label class="form-field"
              ><span>Country</span
              ><input v-model="form.country" required maxlength="100" class="form-control"
            /></label>
          </div>
          <div class="sales-actions">
            <CButton type="submit" color="primary" :disabled="busy">Create draft</CButton
            ><CButton
              type="button"
              color="secondary"
              variant="outline"
              :disabled="busy"
              @click="backToList"
              >Cancel</CButton
            >
          </div>
        </form>
        <template v-else-if="selected">
          <div class="sales-row sales-title">
            <div>
              <p class="eyebrow">Sales order detail</p>
              <h2>{{ selected.orderNumber }}</h2>
              <small
                >{{ customerName(selected.customerId) }} ·
                {{ warehouseName(selected.warehouseId) }}</small
              >
            </div>
            <span :class="badgeClass(selected.status)">{{ status(selected.status) }}</span>
          </div>
          <nav class="sales-tabs" aria-label="Order sections">
            <CButton
              v-for="t in tabs"
              :key="t"
              size="sm"
              :color="detailTab === t ? 'primary' : 'secondary'"
              :variant="detailTab === t ? undefined : 'outline'"
              :aria-current="detailTab === t ? 'page' : undefined"
              @click="detailTab = t"
              >{{ t }}</CButton
            >
          </nav>
          <div v-if="selected.reservationFailureReason" class="status-message status-error">
            {{ selected.reservationFailureReason }}
          </div>
          <section v-if="detailTab === 'Overview'" class="sales-stack">
            <div class="sales-kpis">
              <article>
                <small>Packages</small
                ><strong>{{ selected.lines.reduce((sum, l) => sum + l.quantity, 0) }}</strong>
              </article>
              <article>
                <small>Order lines</small><strong>{{ selected.lines.length }}</strong>
              </article>
            </div>
            <div>
              <small>Customer</small
              ><strong class="d-block">{{ customerName(selected.customerId) }}</strong>
            </div>
            <div>
              <small>Warehouse</small
              ><strong class="d-block">{{ warehouseName(selected.warehouseId) }}</strong>
            </div>
          </section>
          <section v-else-if="detailTab === 'Order lines'" class="sales-stack">
            <div class="sales-row">
              <h3>Order lines ({{ selected.lines.length }})</h3>
              <CButton
                v-if="canEdit"
                color="primary"
                variant="outline"
                size="sm"
                :disabled="busy"
                @click="openPicker"
                >+ Add products</CButton
              >
            </div>
            <div v-for="l in selected.lines" :key="l.id" class="sales-line">
              <div class="sales-row">
                <strong>{{
                  stock.find(
                    (s) => s.productVarietyId === l.productVarietyId && s.batchId === l.batchId
                  )?.varietyName ||
                  l.batchCode ||
                  'Legacy batch'
                }}</strong
                ><strong>{{ money(l.lineTotal, l.currency) }}</strong>
              </div>
              <small
                >{{ l.batchCode || 'Legacy' }} · {{ l.originCountry }} ·
                {{
                  l.fruitsPerPack != null
                    ? l.fruitsPerPack + ' fruits/pack'
                    : l.packSize + ' kg/pack'
                }}</small
              >
              <div class="sales-row">
                <span>{{ l.quantity }} × {{ money(l.unitPrice, l.currency) }}</span>
                <div v-if="canEdit" class="sales-actions">
                  <CButton
                    color="primary"
                    variant="outline"
                    size="sm"
                    :disabled="busy"
                    @click="openEdit(l)"
                    >Edit quantity</CButton
                  ><CButton
                    color="danger"
                    variant="outline"
                    size="sm"
                    :disabled="busy"
                    @click="removeLine(l)"
                    >Remove</CButton
                  >
                </div>
              </div>
            </div>
            <p v-if="!selected.lines.length" class="sales-empty">No products added yet.</p>
            <div v-if="canEdit && !eligible.length" class="alert alert-warning mb-0" role="status">
              <strong>No additional eligible batches.</strong>
              <div v-if="!stock.length">No inventory positions were returned.</div>
              <div v-else>
                {{
                  stock.filter(
                    (s) =>
                      s.available > 0 &&
                      (!s.batchCode || (s.fruitsPerPack == null && s.packWeightKg == null))
                  ).length
                }}
                available positions need batch reconciliation.
                {{
                  stock.filter(
                    (s) =>
                      s.available > 0 &&
                      (s.sellingPrice == null || s.sellingPrice <= 0 || !s.sellingCurrency)
                  ).length
                }}
                need selling prices. Batches already on the order can be increased using Edit
                quantity. Other stock may use another currency.
              </div>
              <router-link :to="{ name: 'inventory', params: { tenantId: tenant?.tenantId } }"
                >Review warehouse inventory</router-link
              >
            </div>
          </section>
          <SalesOrderInvoicePanel
            v-else-if="detailTab === 'Invoice' && tabs.includes('Invoice')"
            :key="selected.id"
            :order-id="selected.id"
            :order-status="status(selected.status)"
          />
          <section v-else class="sales-stack">
            <h3>Delivery address</h3>
            <p>{{ selected.addressLine1 }}, {{ selected.city }}, {{ selected.country }}</p>
          </section>
          <footer class="sales-stack sales-footer">
            <div class="sales-row">
              <span>Order total</span
              ><strong class="sales-total">{{
                money(selected.totalAmount, selected.currency)
              }}</strong>
            </div>
            <div v-if="canAdmin(selected.warehouseId)" class="sales-actions">
              <CButton
                v-if="status(selected.status) === 'Draft'"
                color="primary"
                :disabled="busy || !selected.lines.length"
                @click="transition('confirm')"
                >Confirm &amp; reserve</CButton
              ><CButton
                v-if="
                  canOverrideCredit && status(selected.status) === 'Draft' && selected.lines.length
                "
                color="warning"
                variant="outline"
                :disabled="busy"
                @click="openCreditOverride"
                >Approve credit exception</CButton
              >
              <CButton
                v-if="status(selected.status) === 'Confirmed'"
                color="primary"
                :disabled="busy"
                @click="transition('confirm')"
                >Retry reservation</CButton
              >
              <CButton
                v-if="status(selected.status) === 'Allocated'"
                color="primary"
                :disabled="busy"
                @click="transition('dispatch')"
                >Dispatch order</CButton
              >
              <CButton
                v-if="status(selected.status) === 'Dispatched'"
                color="success"
                :disabled="busy"
                @click="transition('fulfil')"
                >Complete order</CButton
              >
              <CButton
                v-if="['Draft', 'Confirmed', 'Allocated'].includes(status(selected.status))"
                color="danger"
                variant="outline"
                :disabled="busy"
                @click="confirmCancel = true"
                >Cancel order</CButton
              >
            </div>
          </footer>
        </template>
        <p v-else class="sales-empty">Select an order or create a new draft.</p>
      </section>
    </div>
    <CModal :visible="overrideOpen" @close="!busy && (overrideOpen = false)"
      ><CModalHeader><CModalTitle>Approve credit exception</CModalTitle></CModalHeader
      ><CModalBody class="sales-stack"
        ><div v-if="error" class="status-message status-error">{{ error }}</div>
        <p>
          Confirm this specific order even if the customer's credit limit would be exceeded. This
          does not change their credit limit. The approval is recorded if an exception is needed.
        </p>
        <strong v-if="overrideOrder">{{
          money(overrideOrder.total, overrideOrder.currency)
        }}</strong
        ><label class="form-field"
          ><span>Approval reason (required)</span
          ><textarea
            v-model="overrideReason"
            maxlength="500"
            class="form-control"
            :disabled="busy"
          ></textarea></label></CModalBody
      ><CModalFooter
        ><CButton color="secondary" variant="outline" :disabled="busy" @click="overrideOpen = false"
          >Cancel</CButton
        ><CButton
          color="warning"
          :disabled="busy || !overrideReason.trim()"
          @click="confirmOverride"
          >Approve &amp; confirm</CButton
        ></CModalFooter
      ></CModal
    >
    <CModal :visible="picker" size="lg" fullscreen="sm" @close="!busy && (picker = false)">
      <CModalHeader><CModalTitle>Add products</CModalTitle></CModalHeader>
      <CModalBody class="sales-stack">
        <small
          >{{ selected ? warehouseName(selected.warehouseId) : '' }} · Oldest known stock
          first</small
        >
        <div v-if="error" class="status-message status-error" role="alert">{{ error }}</div>
        <nav class="sales-tabs" aria-label="Allocation method">
          <CButton
            size="sm"
            :color="pickerMode === 'manual' ? 'primary' : 'secondary'"
            :variant="pickerMode === 'manual' ? undefined : 'outline'"
            :disabled="busy"
            @click="pickerMode = 'manual'"
            >Manual batch</CButton
          >
          <CButton
            size="sm"
            :color="pickerMode === 'fifo' ? 'primary' : 'secondary'"
            :variant="pickerMode === 'fifo' ? undefined : 'outline'"
            :disabled="busy"
            @click="pickerMode = 'fifo'"
            >Automatic FIFO</CButton
          >
        </nav>
        <template v-if="pickerMode === 'manual'">
          <label class="form-field"
            ><span>Search inventory</span
            ><input
              v-model="productSearch"
              class="form-control"
              placeholder="Product, variety, batch or origin"
          /></label>
          <div class="sales-picker-list">
            <button
              v-for="s in matches"
              :key="s.id"
              type="button"
              class="sales-order-card"
              :class="{ chosen: stockId === s.id }"
              :aria-pressed="stockId === s.id"
              :disabled="busy"
              @click="selectStock(s.id)"
            >
              <strong>{{ s.productName }} / {{ s.varietyName }}</strong
              ><small
                >{{ s.batchCode }} · {{ s.originCountry }} ·
                {{ s.fruitsPerPack != null ? s.fruitsPerPack + ' fruits' : s.packWeightKg + ' kg' }}
                / pack</small
              >
              <div class="sales-row">
                <span>{{ s.available }} available</span
                ><strong>{{ money(s.sellingPrice!, s.sellingCurrency) }} / pack</strong>
              </div>
            </button>
          </div>
          <p v-if="!matches.length" class="sales-empty">No matching batches.</p>
          <template v-if="chosen"
            ><label class="form-field"
              ><span>Packages (max {{ chosen.available }})</span
              ><input
                v-model.number="quantity"
                type="number"
                min="1"
                :max="chosen.available"
                step="1"
                class="form-control"
            /></label>
            <div class="sales-row">
              <strong>Line total</strong
              ><strong>{{
                validQuantity
                  ? money(Number(quantity) * chosen.sellingPrice!, chosen.sellingCurrency)
                  : '—'
              }}</strong>
            </div></template
          >
        </template>
        <template v-else>
          <p>
            Choose a matching product specification. Oldest eligible stock is selected first. No
            reservation is made until the order is confirmed.
          </p>
          <label class="form-field"
            ><span>Product, origin and packaging</span
            ><select v-model="fifoKey" class="form-select" :disabled="busy">
              <option value="">Select specification</option>
              <option v-for="g in fifoGroups" :key="g.key" :value="g.key">
                {{ g.stock.productName }} / {{ g.stock.varietyName }} ·
                {{ g.stock.originCountry }} ·
                {{
                  g.stock.fruitsPerPack != null
                    ? g.stock.fruitsPerPack + ' fruits'
                    : g.stock.packWeightKg + ' kg'
                }}
                · {{ g.stock.sellingCurrency }}
              </option>
            </select></label
          >
          <small v-if="fifoGroup"
            >{{ fifoGroup.available }} eligible packages across remaining batches</small
          >
          <p v-if="!fifoGroups.length" class="sales-empty">
            No priced batches with known receipt dates are eligible for automatic FIFO. Manual
            selection remains available.
          </p>
          <label class="form-field"
            ><span>Requested packages</span
            ><input
              v-model.number="fifoQuantity"
              type="number"
              min="1"
              step="1"
              class="form-control"
              :disabled="busy"
          /></label>
          <CButton
            color="primary"
            variant="outline"
            :disabled="
              busy ||
              !fifoGroup ||
              !Number.isInteger(Number(fifoQuantity)) ||
              Number(fifoQuantity) <= 0
            "
            @click="previewFifo"
            >Preview allocation</CButton
          >
          <template v-if="fifoPlan">
            <div class="sales-kpis">
              <article>
                <small>Requested</small><strong>{{ fifoPlan.requested }}</strong>
              </article>
              <article>
                <small>Allocated in preview</small><strong>{{ fifoPlan.allocated }}</strong>
              </article>
            </div>
            <div v-if="fifoPlan.shortfall" class="alert alert-warning">
              Shortfall: {{ fifoPlan.shortfall }} packages. Reduce the requested quantity or select
              other stock.
            </div>
            <div v-for="line in fifoPlan.lines" :key="line.balanceId" class="sales-line">
              <div class="sales-row">
                <strong>{{ line.batchCode }}</strong
                ><strong>{{ money(line.quantity * line.sellingPrice, line.currency) }}</strong>
              </div>
              <small
                >{{ line.quantity }} × {{ money(line.sellingPrice, line.currency) }} · Received
                {{ new Date(line.originalReceivedAtUtc).toLocaleDateString() }}</small
              >
            </div>
            <div class="sales-row">
              <strong>Total</strong
              ><strong>{{ money(fifoTotal, fifoSelection?.currency ?? null) }}</strong>
            </div>
          </template>
        </template>
      </CModalBody>
      <CModalFooter
        ><CButton color="secondary" variant="outline" :disabled="busy" @click="picker = false"
          >Back</CButton
        ><CButton
          v-if="pickerMode === 'manual'"
          color="primary"
          :disabled="busy || !validQuantity"
          @click="addLine"
          >Add to order</CButton
        ><CButton
          v-else
          color="primary"
          :disabled="busy || !fifoPlan || fifoPlan.shortfall !== 0 || !fifoPlan.lines.length"
          @click="applyFifo"
          >Add allocated batches</CButton
        ></CModalFooter
      >
    </CModal>
    <CModal :visible="!!editingLine" @close="!busy && (editingLine = null)">
      <CModalHeader><CModalTitle>Edit quantity</CModalTitle></CModalHeader>
      <CModalBody v-if="editingLine" class="sales-stack">
        <strong>{{ editingLine.batchCode || 'Legacy batch' }}</strong>
        <div v-if="error" class="status-message status-error" role="alert">{{ error }}</div>
        <small
          >Original selling price: {{ money(editingLine.unitPrice, editingLine.currency) }} /
          package</small
        >
        <label class="form-field"
          ><span
            >Packages{{ editAvailable !== undefined ? ' (max ' + editAvailable + ')' : '' }}</span
          ><input
            v-model.number="editedQuantity"
            type="number"
            min="1"
            :max="editAvailable"
            step="1"
            class="form-control"
            :disabled="busy"
        /></label>
        <div class="sales-row">
          <strong>Line total</strong
          ><strong>{{
            validEdit
              ? money(Number(editedQuantity) * editingLine.unitPrice, editingLine.currency)
              : '—'
          }}</strong>
        </div>
      </CModalBody>
      <CModalFooter
        ><CButton color="secondary" variant="outline" :disabled="busy" @click="editingLine = null"
          >Cancel</CButton
        ><CButton color="primary" :disabled="busy || !validEdit" @click="saveQuantity"
          >Save quantity</CButton
        ></CModalFooter
      >
    </CModal>
    <CModal :visible="confirmCancel" @close="confirmCancel = false"
      ><CModalHeader><CModalTitle>Cancel order?</CModalTitle></CModalHeader
      ><CModalBody
        >This cancels the order and releases any existing reservation. Continue?</CModalBody
      ><CModalFooter
        ><CButton color="secondary" variant="outline" @click="confirmCancel = false"
          >Keep order</CButton
        ><CButton color="danger" :disabled="busy" @click="transition('cancel')"
          >Cancel order</CButton
        ></CModalFooter
      ></CModal
    >
  </section>
</template>

<style scoped>
.sales-page {
  gap: 1rem;
}
.sales-workspace {
  display: grid;
  grid-template-columns: minmax(0, 1.4fr) minmax(340px, 1fr);
  gap: 1rem;
  align-items: start;
}
.sales-shell {
  min-width: 0;
  border: 1px solid var(--cui-border-color, #dfe7ee);
  border-radius: 14px;
  background: var(--cui-body-bg, #fff);
  color: var(--cui-body-color, #172033);
  overflow: hidden;
}
.sales-detail,
.sales-stack {
  display: grid;
  gap: 0.85rem;
}
.sales-detail {
  padding: 1rem;
}
.sales-detail h2 {
  font-size: 1.08rem;
  margin: 0.2rem 0;
  overflow-wrap: anywhere;
}
.sales-detail h3 {
  font-size: 0.9rem;
  margin: 0;
}
.sales-detail p {
  margin: 0;
}
.sales-row {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 0.6rem;
  min-width: 0;
}
.sales-row > * {
  min-width: 0;
}
.sales-title {
  align-items: flex-start;
}
.sales-title > div {
  overflow-wrap: anywhere;
}
.sales-filters {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: 0.65rem;
  padding: 0.85rem;
}
.sales-search,
.sales-wide {
  grid-column: 1/-1;
}
.sales-table {
  width: 100%;
  border-collapse: collapse;
  font-size: 0.82rem;
}
.sales-table th,
.sales-table td {
  padding: 0.7rem 0.65rem;
  border-bottom: 1px solid var(--cui-border-color, #e8edf2);
  text-align: left;
  overflow-wrap: anywhere;
}
.sales-table th {
  font-size: 0.69rem;
  text-transform: uppercase;
  color: var(--cui-secondary-color, #65758b);
  background: var(--cui-tertiary-bg, #f8fafc);
}
.sales-table td:last-child,
.sales-table th:last-child {
  text-align: right;
}
.sales-table tr.selected {
  box-shadow: inset 3px 0 0 var(--cui-primary, #5751d5);
  background: var(--cui-tertiary-bg, #f6f6ff);
}
.sales-order-link {
  border: 0;
  background: none;
  color: inherit;
  padding: 0;
  text-align: left;
  font-weight: 700;
  overflow-wrap: anywhere;
}
.sales-order-link:hover {
  text-decoration: underline;
}
.sales-table small,
.sales-order-card small,
.sales-detail small {
  display: block;
  color: var(--cui-secondary-color, #65758b);
  font-size: 0.75rem;
}
.sales-status {
  display: inline-block;
  border: 1px solid var(--cui-border-color, #dfe7ee);
  border-radius: 99px;
  padding: 0.25rem 0.5rem;
  font-size: 0.7rem;
  font-weight: 700;
  background: var(--cui-tertiary-bg, #f5f7fa);
  white-space: nowrap;
}
.sales-status--allocated,
.sales-status--confirmed {
  color: var(--cui-info-text-emphasis, #08758b);
  background: var(--cui-info-bg-subtle, #e6f6fa);
}
.sales-status--fulfilled {
  color: var(--cui-success-text-emphasis, #18794e);
  background: var(--cui-success-bg-subtle, #ecfdf3);
}
.sales-status--dispatched {
  color: var(--cui-warning-text-emphasis, #875500);
  background: var(--cui-warning-bg-subtle, #fff8db);
}
.sales-status--cancelled {
  color: var(--cui-danger-text-emphasis, #b42318);
  background: var(--cui-danger-bg-subtle, #fef3f2);
}
.sales-mobile,
.sales-back {
  display: none;
}
.sales-order-card,
.sales-line,
.sales-kpis article {
  border: 1px solid var(--cui-border-color, #dfe7ee);
  border-radius: 10px;
  padding: 0.8rem;
  display: grid;
  gap: 0.35rem;
  min-width: 0;
  overflow-wrap: anywhere;
}
.sales-order-card {
  width: 100%;
  text-align: left;
  background: var(--cui-body-bg, #fff);
  color: var(--cui-body-color, #172033);
  font: inherit;
}
.sales-order-card.chosen {
  border-color: var(--cui-primary, #5751d5);
  box-shadow: inset 3px 0 0 var(--cui-primary, #5751d5);
}
.sales-picker-list {
  display: grid;
  gap: 0.5rem;
  max-height: 45vh;
  overflow: auto;
}
.sales-pagination,
.sales-actions,
.sales-tabs {
  display: flex;
  gap: 0.5rem;
  align-items: center;
  flex-wrap: wrap;
}
.sales-pagination {
  padding: 0.75rem;
  justify-content: flex-end;
  font-size: 0.75rem;
}
.sales-pagination small {
  margin-right: auto;
}
.sales-pagination select {
  width: auto;
}
.sales-tabs {
  border-bottom: 1px solid var(--cui-border-color, #dfe7ee);
  padding-bottom: 0.65rem;
}
.sales-kpis,
.sales-form {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 0.65rem;
}
.sales-kpis article {
  background: var(--cui-tertiary-bg, #f8fafc);
}
.sales-footer {
  border-top: 1px solid var(--cui-border-color, #dfe7ee);
  padding-top: 0.85rem;
}
.sales-total {
  font-size: 1.25rem;
  overflow-wrap: anywhere;
}
.sales-empty {
  padding: 0.8rem;
  color: var(--cui-secondary-color, #65758b);
  font-size: 0.85rem;
}
@media (max-width: 1199.98px) {
  .sales-workspace {
    grid-template-columns: minmax(0, 1fr);
  }
  .sales-desktop {
    display: none;
  }
  .sales-mobile {
    display: grid;
    gap: 0.65rem;
    padding: 0.75rem;
  }
  .sales-detail {
    display: none;
  }
  .show-detail .sales-list {
    display: none;
  }
  .show-detail .sales-detail {
    display: grid;
  }
  .sales-back {
    display: inline-flex;
    justify-self: start;
  }
  .sales-actions .btn {
    flex: 1 1 auto;
    min-height: 44px;
  }
  .sales-order-card {
    min-height: 44px;
  }
}
@media (max-width: 575.98px) {
  .sales-heading {
    flex-wrap: wrap;
  }
  .sales-heading > .btn {
    width: 100%;
  }
  .sales-form {
    grid-template-columns: minmax(0, 1fr);
  }
  .sales-tabs .btn {
    flex: 1 1 auto;
    min-height: 40px;
  }
  .sales-picker-list {
    max-height: 45vh;
  }
  .sales-pagination {
    justify-content: flex-start;
  }
}
</style>
