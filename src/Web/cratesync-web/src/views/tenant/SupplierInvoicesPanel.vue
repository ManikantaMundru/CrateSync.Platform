<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { CButton, CModal, CModalHeader, CModalTitle, CModalBody, CModalFooter } from '@coreui/vue'
import { apiFetch } from '@/services/api'
interface Invoice {
  id: string
  supplierId: string
  shipmentId: string
  invoiceNumber: string
  currency: string
  status: string | number
  totalAmount: number
  amountPaid: number
  outstandingAmount: number
  invoiceDateUtc: string
}
interface Payment {
  id: string
  amount: number
  reference: string
  paidAtUtc: string
  method: string | null
  notes: string | null
  recordedBy: string | null
  recordedAtUtc: string | null
}
interface Detail extends Invoice {
  payments: Payment[]
  lines: {
    id: string
    quantity: number
    unitCost: number
    lineTotal: number
    productVarietyId: string | null
    description: string
  }[]
}
const invoices = ref<Invoice[]>([]),
  suppliers = ref(new Map<string, string>()),
  selected = ref<Detail | null>(null),
  busy = ref(false),
  error = ref(''),
  filter = ref(''),
  search = ref(''),
  currency = ref('')
interface Shipment {
  id: string
  supplierId: string
  trackingNumber: string
  status: string
}
const shipments = ref<Shipment[]>([]),
  createOpen = ref(false),
  shipmentId = ref(''),
  invoiceNumber = ref(''),
  invoiceCurrency = ref('USD'),
  invoiceDate = ref(new Date().toISOString().slice(0, 10))
const draftLines = ref([{ description: '', quantity: 1, unitCost: 0 }])
const shipmentLabel = (id: string) => shipments.value.find((s) => s.id === id)?.trackingNumber ?? id
const chosenShipment = computed(() => shipments.value.find((s) => s.id === shipmentId.value))
const draftTotal = computed(() =>
  draftLines.value.reduce((a, l) => a + Number(l.quantity) * Number(l.unitCost), 0)
)
const validCreate = computed(
  () =>
    !!chosenShipment.value &&
    !!invoiceNumber.value.trim() &&
    /^[A-Z]{3}$/.test(invoiceCurrency.value) &&
    !!invoiceDate.value &&
    draftLines.value.length > 0 &&
    draftTotal.value > 0 &&
    draftLines.value.every(
      (l) =>
        !!l.description.trim() &&
        Number.isInteger(Number(l.quantity)) &&
        Number(l.quantity) > 0 &&
        Number(l.unitCost) >= 0 &&
        Math.abs(Number(l.unitCost) * 100 - Math.round(Number(l.unitCost) * 100)) < 0.000001
    )
)
async function openCreate() {
  await run(async () => {
    shipments.value = await apiFetch<Shipment[]>('/api/InboundShipment')
    shipmentId.value = ''
    invoiceNumber.value = ''
    invoiceDate.value = new Date().toISOString().slice(0, 10)
    draftLines.value = [{ description: '', quantity: 1, unitCost: 0 }]
    createOpen.value = true
  })
}
async function createInvoice() {
  if (!validCreate.value || !chosenShipment.value) return
  await run(async () => {
    const id = await apiFetch<string>('/api/finance/supplier-invoices', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({
        supplierId: chosenShipment.value!.supplierId,
        shipmentId: shipmentId.value,
        invoiceNumber: invoiceNumber.value.trim(),
        currency: invoiceCurrency.value,
        invoiceDateUtc: new Date(invoiceDate.value + 'T00:00:00').toISOString(),
        lines: draftLines.value.map((l) => ({
          description: l.description.trim(),
          quantity: Number(l.quantity),
          unitCost: Number(l.unitCost),
          productVarietyId: null,
        })),
      }),
    })
    createOpen.value = false
    search.value = ''
    filter.value = ''
    currency.value = ''
    page.value = 1
    await refresh()
    await detail(id)
    mobileDetail.value = true
  })
}
async function voidInvoice() {
  const id = selected.value?.id
  if (!id || !confirm('Void this unpaid supplier invoice?')) return
  await run(async () => {
    await apiFetch('/api/finance/supplier-invoices/' + id + '/void', { method: 'PATCH' })
    await refresh()
    await detail(id)
  })
}
const paymentOpen = ref(false),
  amount = ref<number | string>(''),
  reference = ref(''),
  method = ref('BankTransfer'),
  notes = ref(''),
  paidAt = ref('')
const status = (s: string | number) =>
  typeof s === 'number' ? ['', 'Pending', 'Partial', 'Paid', 'Void'][s] ?? String(s) : s
const money = (n: number, c: string) =>
  c + ' ' + n.toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 })
const name = (id: string) => suppliers.value.get(id) ?? id
const visible = computed(() =>
  invoices.value.filter(
    (i) =>
      (!filter.value || status(i.status) === filter.value) &&
      (!currency.value || i.currency === currency.value) &&
      [i.invoiceNumber, name(i.supplierId), shipmentLabel(i.shipmentId)]
        .join(' ')
        .toLowerCase()
        .includes(search.value.trim().toLowerCase())
  )
)
const page = ref(1),
  pageSize = ref(10),
  mobileDetail = ref(false)
const tabs = ['Overview', 'Invoice lines', 'Payment history'] as const
const detailTab = ref<(typeof tabs)[number]>('Overview')
const pages = computed(() => Math.max(1, Math.ceil(visible.value.length / pageSize.value)))
const paged = computed(() =>
  visible.value.slice((page.value - 1) * pageSize.value, page.value * pageSize.value)
)
watch([search, filter, currency, pageSize], () => {
  page.value = 1
  if (selected.value && !visible.value.some((i) => i.id === selected.value?.id)) {
    selected.value = null
    mobileDetail.value = false
  }
})
watch(pages, (n) => {
  page.value = Math.min(page.value, n)
})
const statusLabel = (s: string | number) => (status(s) === 'Partial' ? 'Partially paid' : status(s))
const badgeClass = (s: string | number) =>
  'collection-status collection-status-' + status(s).toLowerCase()
const shortNumber = (n: string) => (/^INV-[a-f0-9]{32}$/i.test(n) ? n.slice(0, 12) + '…' : n)
async function choose(id: string) {
  await run(async () => {
    await detail(id)
    mobileDetail.value = true
  })
}
function backToList() {
  mobileDetail.value = false
}
async function refreshView() {
  await run(async () => {
    await refresh()
    if (selected.value && visible.value.some((i) => i.id === selected.value?.id))
      await detail(selected.value.id)
    else {
      selected.value = null
      mobileDetail.value = false
      if (window.matchMedia('(min-width:1200px)').matches && visible.value[0])
        await detail(visible.value[0].id)
    }
  })
}
const currencies = computed(() => [...new Set(invoices.value.map((i) => i.currency))].sort())
const totals = computed(() =>
  currencies.value.map((c) => {
    const items = visible.value.filter((i) => i.currency === c && status(i.status) !== 'Void')
    return {
      currency: c,
      total: items.reduce((a, i) => a + i.totalAmount, 0),
      paid: items.reduce((a, i) => a + i.amountPaid, 0),
      outstanding: items.reduce((a, i) => a + i.outstandingAmount, 0),
    }
  })
)
const valid = computed(
  () =>
    !!selected.value &&
    Number(amount.value) > 0 &&
    Number(amount.value) <= selected.value.outstandingAmount &&
    Math.abs(Number(amount.value) * 100 - Math.round(Number(amount.value) * 100)) < 0.000001 &&
    !!reference.value.trim() &&
    !!method.value
)
async function run(fn: () => Promise<void>) {
  if (busy.value) return
  busy.value = true
  error.value = ''
  try {
    await fn()
  } catch (e) {
    error.value = e instanceof Error ? e.message : 'Unable to complete request.'
  } finally {
    busy.value = false
  }
}
async function refresh() {
  invoices.value = await apiFetch<Invoice[]>('/api/finance/supplier-invoices')
}
async function detail(id: string) {
  const next = await apiFetch<Detail>('/api/finance/supplier-invoices/' + id)
  if (selected.value?.id !== id) detailTab.value = 'Overview'
  selected.value = next
}
onMounted(
  () =>
    void run(async () => {
      await refresh()
      shipments.value = await apiFetch<Shipment[]>('/api/InboundShipment')
      for (let page = 1; page <= 100; page++) {
        const res = await apiFetch<{ items: { id: string; name: string }[]; totalCount: number }>(
          '/api/Supplier?page=' + page + '&pageSize=50'
        )
        for (const c of res.items) suppliers.value.set(c.id, c.name)
        if (!res.items.length || suppliers.value.size >= res.totalCount) break
      }
      if (window.matchMedia('(min-width:1200px)').matches && visible.value[0])
        await detail(visible.value[0].id)
    })
)
function openPayment() {
  if (!selected.value) return
  amount.value = selected.value.outstandingAmount
  reference.value = ''
  method.value = 'BankTransfer'
  notes.value = ''
  paidAt.value = ''
  error.value = ''
  paymentOpen.value = true
}
async function record() {
  const id = selected.value?.id
  if (!id || !valid.value) return
  await run(async () => {
    await apiFetch('/api/finance/supplier-invoices/' + id + '/payments', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({
        amount: Number(amount.value),
        reference: reference.value.trim(),
        method: method.value,
        notes: notes.value.trim() || null,
        paidAtUtc: paidAt.value ? new Date(paidAt.value).toISOString() : null,
      }),
    })
    paymentOpen.value = false
    await refresh()
    await detail(id)
  })
}
function clearFilters() {
  search.value = ''
  filter.value = ''
  currency.value = ''
}
</script>
<template>
  <section class="collection-stack">
    <div class="page-heading catalog-page-heading">
      <!-- Finance workspace -->
      <div>
        <p class="eyebrow catalog-page-eyebrow">Finance</p>
        <h1>Supplier invoices</h1>
        <p>Register supplier bills, record outgoing payments and track outstanding balances.</p>
      </div>
      <div class="d-flex gap-2 flex-wrap">
        <CButton color="primary" :disabled="busy" @click="openCreate">Register invoice</CButton
        ><CButton color="secondary" variant="outline" :disabled="busy" @click="refreshView"
          >Refresh</CButton
        >
      </div>
    </div>
    <div v-if="error" class="status-message status-error" role="alert">{{ error }}</div>
    <div v-for="t in totals" :key="t.currency" class="collection-filters">
      <article class="collection-card">
        <small>Invoiced</small><strong>{{ money(t.total, t.currency) }}</strong>
      </article>
      <article class="collection-card">
        <small>Payments made</small><strong>{{ money(t.paid, t.currency) }}</strong>
      </article>
      <article class="collection-card">
        <small>Outstanding</small><strong>{{ money(t.outstanding, t.currency) }}</strong>
      </article>
    </div>
    <div class="collection-workspace" :class="{ 'show-detail': mobileDetail }">
      <section class="collection-shell collection-list">
        <div class="collection-filters">
          <label class="form-field"
            ><span>Search</span
            ><input
              v-model="search"
              :disabled="busy"
              class="form-control"
              placeholder="Invoice or supplier" /></label
          ><label class="form-field"
            ><span>Status</span
            ><select v-model="filter" :disabled="busy" class="form-select">
              <option value="">All statuses</option>
              <option value="Pending">Pending</option>
              <option value="Partial">Partially paid</option>
              <option value="Paid">Paid</option>
              <option value="Void">Void</option>
            </select></label
          ><label class="form-field"
            ><span>Currency</span
            ><select v-model="currency" :disabled="busy" class="form-select">
              <option value="">All currencies</option>
              <option v-for="c in currencies" :key="c">{{ c }}</option>
            </select></label
          >
        </div>
        <div class="collection-desktop table-responsive">
          <table class="collection-table">
            <thead>
              <tr>
                <th>Invoice / supplier</th>
                <th>Status</th>
                <th>Total</th>
                <th>Outstanding</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="i in paged" :key="i.id" :class="{ selected: selected?.id === i.id }">
                <td>
                  <button
                    class="collection-link"
                    :title="i.invoiceNumber"
                    :disabled="busy"
                    @click="choose(i.id)"
                  >
                    {{ shortNumber(i.invoiceNumber) }}</button
                  ><small>{{ name(i.supplierId) }}</small
                  ><small>{{ shipmentLabel(i.shipmentId) }}</small
                  ><small>{{ new Date(i.invoiceDateUtc).toLocaleDateString() }}</small>
                </td>
                <td>
                  <span :class="badgeClass(i.status)">{{ statusLabel(i.status) }}</span>
                </td>
                <td>{{ money(i.totalAmount, i.currency) }}</td>
                <td>
                  {{ status(i.status) === 'Void' ? '—' : money(i.outstandingAmount, i.currency) }}
                </td>
              </tr>
            </tbody>
          </table>
        </div>
        <div class="collection-mobile">
          <button
            v-for="i in paged"
            :key="i.id"
            class="collection-order collection-card"
            :disabled="busy"
            @click="choose(i.id)"
          >
            <div class="collection-row">
              <strong :title="i.invoiceNumber">{{ shortNumber(i.invoiceNumber) }}</strong
              ><span :class="badgeClass(i.status)">{{ statusLabel(i.status) }}</span>
            </div>
            <strong>{{ name(i.supplierId) }}</strong
            ><small
              >{{ new Date(i.invoiceDateUtc).toLocaleDateString() }} ·
              {{ shipmentLabel(i.shipmentId) }}</small
            >
            <div class="collection-row">
              <span>{{ money(i.totalAmount, i.currency) }}</span
              ><span
                >Outstanding:
                {{ status(i.status) === 'Void' ? '—' : money(i.outstandingAmount, i.currency) }}
                ›</span
              >
            </div>
          </button>
        </div>
        <div v-if="!visible.length" class="collection-empty">
          <strong>{{
            busy
              ? 'Loading invoices…'
              : invoices.length
              ? 'No matching invoices'
              : 'No supplier invoices yet'
          }}</strong>
          <p v-if="!busy">
            {{
              invoices.length
                ? 'Try changing the search or filters.'
                : 'Register an invoice against an existing shipment.'
            }}
          </p>
          <CButton
            v-if="!busy && invoices.length"
            color="secondary"
            variant="outline"
            size="sm"
            @click="clearFilters"
            >Clear filters</CButton
          ><CButton v-if="!busy && !invoices.length" color="primary" size="sm" @click="openCreate"
            >Register invoice</CButton
          >
        </div>
        <div class="collection-pagination">
          <small
            >{{ visible.length ? (page - 1) * pageSize + 1 : 0 }}–{{
              Math.min(page * pageSize, visible.length)
            }}
            of {{ visible.length }}</small
          ><label class="collection-row"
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
      <section class="collection-shell collection-detail">
        <CButton
          class="collection-back"
          color="secondary"
          variant="outline"
          :disabled="busy"
          @click="backToList"
          >← Supplier invoices</CButton
        >
        <template v-if="selected">
          <div class="collection-row collection-detail-title">
            <div>
              <p class="eyebrow">Invoice detail</p>
              <h2>{{ selected.invoiceNumber }}</h2>
              <small
                >{{ name(selected.supplierId) }} · {{ shipmentLabel(selected.shipmentId) }}</small
              >
            </div>
            <span :class="badgeClass(selected.status)">{{ statusLabel(selected.status) }}</span>
          </div>
          <nav class="collection-tabs" aria-label="Invoice sections">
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
          <section v-if="detailTab === 'Overview'" class="collection-stack">
            <div class="collection-kpis">
              <article>
                <small>Invoice total</small
                ><strong>{{ money(selected.totalAmount, selected.currency) }}</strong>
              </article>
              <article>
                <small>Paid</small
                ><strong>{{ money(selected.amountPaid, selected.currency) }}</strong>
              </article>
              <article>
                <small>Outstanding</small
                ><strong>{{
                  status(selected.status) === 'Void'
                    ? '—'
                    : money(selected.outstandingAmount, selected.currency)
                }}</strong>
              </article>
            </div>
            <div>
              <small>Invoice date</small
              ><strong class="d-block">{{
                new Date(selected.invoiceDateUtc).toLocaleDateString()
              }}</strong>
            </div>
            <div>
              <small>Shipment</small
              ><strong class="d-block collection-wrap">{{
                shipmentLabel(selected.shipmentId)
              }}</strong>
            </div>
            <div>
              <small>Payments recorded</small
              ><strong class="d-block">{{ selected.payments.length }}</strong>
            </div>
          </section>
          <section v-else-if="detailTab === 'Invoice lines'" class="collection-stack">
            <h3>Invoice lines</h3>
            <div v-for="l in selected.lines" :key="l.id" class="collection-card">
              <span
                >{{ l.description }} · {{ l.quantity }} units ×
                {{ money(l.unitCost, selected.currency) }}</span
              ><strong>{{ money(l.lineTotal, selected.currency) }}</strong>
            </div>
          </section>
          <section v-else class="collection-stack">
            <h3>Payment history</h3>
            <p v-if="!selected.payments.length">No payments recorded.</p>
            <div v-for="p in selected.payments" :key="p.id" class="collection-card">
              <strong
                >{{ money(p.amount, selected.currency) }} · {{ p.method ?? 'Not recorded' }}</strong
              ><span>{{ new Date(p.paidAtUtc).toLocaleString() }} · {{ p.reference }}</span
              ><small v-if="p.notes">{{ p.notes }}</small
              ><small v-if="p.recordedBy"
                >Recorded by {{ p.recordedBy }} ·
                {{ p.recordedAtUtc ? new Date(p.recordedAtUtc).toLocaleString() : '' }}</small
              >
            </div>
          </section>
          <footer class="collection-footer">
            <div class="collection-row">
              <span>Outstanding balance</span
              ><strong>{{
                status(selected.status) === 'Void'
                  ? '—'
                  : money(selected.outstandingAmount, selected.currency)
              }}</strong>
            </div>
            <div class="collection-actions">
              <CButton
                v-if="
                  ['Pending', 'Partial'].includes(status(selected.status)) &&
                  selected.outstandingAmount > 0
                "
                color="primary"
                :disabled="busy"
                @click="openPayment"
                >Record payment</CButton
              >
              <CButton
                v-if="status(selected.status) === 'Pending' && selected.amountPaid === 0"
                color="danger"
                variant="outline"
                :disabled="busy"
                @click="voidInvoice"
                >Void unpaid invoice</CButton
              >
            </div>
          </footer>
        </template>
        <div v-else class="collection-empty">
          <strong>Select an invoice</strong>
          <p>Choose an invoice to review its lines and payment history.</p>
        </div>
      </section>
    </div>
    <CModal :visible="createOpen" @close="!busy && (createOpen = false)"
      ><CModalHeader><CModalTitle>Register supplier invoice</CModalTitle></CModalHeader
      ><CModalBody class="collection-stack"
        ><div v-if="error" class="status-message status-error">{{ error }}</div>
        <p>
          Register the actual supplier document. This does not change shipment landed costs or
          create stock.
        </p>
        <label class="form-field"
          ><span>Shipment</span
          ><select v-model="shipmentId" class="form-select">
            <option value="">Select shipment</option>
            <option v-for="s in shipments" :key="s.id" :value="s.id">
              {{ s.trackingNumber }} · {{ name(s.supplierId) }}
            </option>
          </select></label
        ><label class="form-field"
          ><span>Supplier invoice number</span
          ><input v-model="invoiceNumber" maxlength="80" class="form-control" /></label
        ><label class="form-field"
          ><span>Currency (3-letter code)</span
          ><input
            v-model="invoiceCurrency"
            maxlength="3"
            class="form-control"
            @input="invoiceCurrency = invoiceCurrency.toUpperCase()" /></label
        ><label class="form-field"
          ><span>Invoice date</span><input v-model="invoiceDate" type="date" class="form-control"
        /></label>
        <div v-for="(l, i) in draftLines" :key="i" class="collection-card">
          <label class="form-field"
            ><span>Description</span
            ><input v-model="l.description" maxlength="250" class="form-control" /></label
          ><label class="form-field"
            ><span>Quantity</span
            ><input
              v-model.number="l.quantity"
              type="number"
              min="1"
              step="1"
              class="form-control" /></label
          ><label class="form-field"
            ><span>Unit cost</span
            ><input
              v-model.number="l.unitCost"
              type="number"
              min="0"
              step="0.01"
              class="form-control" /></label
          ><strong>{{ money(Number(l.quantity) * Number(l.unitCost), invoiceCurrency) }}</strong
          ><CButton
            v-if="draftLines.length > 1"
            color="danger"
            variant="outline"
            @click="draftLines.splice(i, 1)"
            >Remove line</CButton
          >
        </div>
        <CButton
          color="secondary"
          variant="outline"
          @click="draftLines.push({ description: '', quantity: 1, unitCost: 0 })"
          >Add invoice line</CButton
        ><strong>Total: {{ money(draftTotal, invoiceCurrency) }}</strong></CModalBody
      ><CModalFooter
        ><CButton color="secondary" variant="outline" :disabled="busy" @click="createOpen = false"
          >Cancel</CButton
        ><CButton color="primary" :disabled="busy || !validCreate" @click="createInvoice"
          >Register invoice</CButton
        ></CModalFooter
      ></CModal
    >
    <CModal :visible="paymentOpen" @close="!busy && (paymentOpen = false)"
      ><CModalHeader><CModalTitle>Record supplier payment</CModalTitle></CModalHeader
      ><CModalBody class="collection-stack"
        ><div v-if="error" class="status-message status-error">{{ error }}</div>
        <p>
          Record only payments actually sent and cleared. Leave payment date blank for the current
          time.
        </p>
        <label class="form-field"
          ><span>Amount ({{ selected?.currency }})</span
          ><input
            v-model.number="amount"
            type="number"
            min="0.01"
            step="0.01"
            :max="selected?.outstandingAmount"
            class="form-control" /></label
        ><label class="form-field"
          ><span>Method</span
          ><select v-model="method" class="form-select">
            <option v-for="m in ['Cash', 'BankTransfer', 'UPI', 'Cheque', 'Other']" :key="m">
              {{ m }}
            </option>
          </select></label
        ><label class="form-field"
          ><span>Payment reference / receipt number</span
          ><input v-model="reference" maxlength="100" class="form-control" /></label
        ><label class="form-field"
          ><span>Payment date and time (local)</span
          ><input v-model="paidAt" type="datetime-local" class="form-control" /></label
        ><label class="form-field"
          ><span>Notes</span
          ><textarea v-model="notes" maxlength="500" class="form-control" /></label></CModalBody
      ><CModalFooter
        ><CButton color="secondary" variant="outline" :disabled="busy" @click="paymentOpen = false"
          >Cancel</CButton
        ><CButton color="primary" :disabled="busy || !valid" @click="record"
          >Record payment</CButton
        ></CModalFooter
      ></CModal
    >
  </section>
</template>
<style scoped src="./invoice-collection.css"></style>
