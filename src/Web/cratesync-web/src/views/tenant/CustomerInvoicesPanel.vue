<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { CButton, CModal, CModalHeader, CModalTitle, CModalBody, CModalFooter } from '@coreui/vue'
import { useAuthStore } from '@/stores/auth'
import { apiFetch, apiResponse } from '@/services/api'
interface Invoice {
  id: string
  customerId: string
  salesOrderId: string
  invoiceNumber: string
  currency: string
  status: string | number
  totalAmount: number
  amountPaid: number
  outstandingAmount: number
  invoiceDateUtc: string
  creditedAmount: number
  netAmount: number
  refundLiability: number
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
interface CreditNote {
  id: string
  salesOrderLineId: string
  returnedQuantity: number
  restockedQuantity: number
  amount: number
  reason: string
  reference: string
  issuedBy: string
  issuedAtUtc: string
  documentNumber: string | null
}
interface CreditLine {
  id: string
  productName: string
  varietyName: string
  batchCode: string | null
  quantity: number
  unitPrice: number
  returnedQuantity: number
  creditedAmount: number
}
interface Detail extends Invoice {
  creditNotes: CreditNote[]
  creditEligibleLines: CreditLine[]
  payments: Payment[]
  lines: {
    id: string
    quantity: number
    unitPrice: number
    lineTotal: number
    productVarietyId: string
  }[]
}
const invoices = ref<Invoice[]>([]),
  customers = ref(new Map<string, string>()),
  selected = ref<Detail | null>(null),
  busy = ref(false),
  error = ref(''),
  filter = ref(''),
  search = ref(''),
  currency = ref('')
const auth = useAuthStore()
const canRestock = computed(
  () =>
    auth.me?.currentTenant?.accessMode === 'SuperAdmin' ||
    auth.me?.currentTenant?.roles.includes('TenantOwner')
)
const creditOpen = ref(false),
  creditLine = ref(''),
  creditQty = ref<number | string>(0),
  restockQty = ref<number | string>(0),
  creditAmount = ref<number | string>(''),
  creditReason = ref(''),
  creditReference = ref('')
const chosenCreditLine = computed(() =>
  selected.value?.creditEligibleLines.find((l) => l.id === creditLine.value)
)
const creditMax = computed(() => {
  const l = chosenCreditLine.value
  if (!l) return 0
  const remaining = Math.max(0, l.quantity * l.unitPrice - l.creditedAmount)
  return Number(creditQty.value) > 0
    ? Math.min(remaining, Number(creditQty.value) * l.unitPrice)
    : remaining
})
const creditValid = computed(
  () =>
    !!chosenCreditLine.value &&
    Number.isInteger(Number(creditQty.value)) &&
    Number(creditQty.value) >= 0 &&
    Number(creditQty.value) <=
      chosenCreditLine.value.quantity - chosenCreditLine.value.returnedQuantity &&
    Number.isInteger(Number(restockQty.value)) &&
    Number(restockQty.value) >= 0 &&
    Number(restockQty.value) <= Number(creditQty.value) &&
    (Number(restockQty.value) === 0 || canRestock.value) &&
    Number(creditAmount.value) > 0 &&
    Number(creditAmount.value) <= creditMax.value &&
    !!creditReason.value.trim() &&
    !!creditReference.value.trim()
)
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
const name = (id: string) => customers.value.get(id) ?? id
const visible = computed(() =>
  invoices.value.filter(
    (i) =>
      (!filter.value || status(i.status) === filter.value) &&
      (!currency.value || i.currency === currency.value) &&
      [i.invoiceNumber, name(i.customerId)]
        .join(' ')
        .toLowerCase()
        .includes(search.value.trim().toLowerCase())
  )
)
const page = ref(1),
  pageSize = ref(10),
  mobileDetail = ref(false)
const tabs = ['Overview', 'Invoice lines', 'Payment history', 'Credit notes'] as const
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
      total: items.reduce((a, i) => a + i.netAmount, 0),
      credited: items.reduce((a, i) => a + i.creditedAmount, 0),
      refund: items.reduce((a, i) => a + i.refundLiability, 0),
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
  invoices.value = await apiFetch<Invoice[]>('/api/finance/customer-invoices')
}
async function detail(id: string) {
  const next = await apiFetch<Detail>('/api/finance/customer-invoices/' + id)
  if (selected.value?.id !== id) detailTab.value = 'Overview'
  selected.value = next
}
onMounted(
  () =>
    void run(async () => {
      await refresh()
      for (let page = 1; page <= 100; page++) {
        const res = await apiFetch<{ items: { id: string; name: string }[]; totalCount: number }>(
          '/api/Customer?page=' + page + '&pageSize=50'
        )
        for (const c of res.items) customers.value.set(c.id, c.name)
        if (!res.items.length || customers.value.size >= res.totalCount) break
      }
      if (window.matchMedia('(min-width:1200px)').matches && visible.value[0])
        await detail(visible.value[0].id)
    })
)
function openCredit() {
  if (!selected.value) return
  creditLine.value = ''
  creditQty.value = 0
  restockQty.value = 0
  creditAmount.value = ''
  creditReason.value = ''
  creditReference.value = ''
  error.value = ''
  creditOpen.value = true
}
function resetCreditLine() {
  creditQty.value = 0
  restockQty.value = 0
  creditAmount.value = ''
}
async function issueCredit() {
  const id = selected.value?.id
  if (!id || !creditValid.value) return
  await run(async () => {
    await apiFetch('/api/finance/customer-invoices/' + id + '/credit-notes', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({
        salesOrderLineId: creditLine.value,
        returnedQuantity: Number(creditQty.value),
        restockedQuantity: Number(restockQty.value),
        amount: Number(creditAmount.value),
        reason: creditReason.value.trim(),
        reference: creditReference.value.trim(),
      }),
    })
    creditOpen.value = false
    await refresh()
    await detail(id)
    detailTab.value = 'Credit notes'
    mobileDetail.value = true
  })
}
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
    await apiFetch('/api/finance/customer-invoices/' + id + '/payments', {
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
    mobileDetail.value = true
  })
}
function clearFilters() {
  search.value = ''
  filter.value = ''
  currency.value = ''
}
const documentBusy = ref(false)

async function invoicePdf(preview: boolean) {
  const invoice = selected.value
  if (!invoice || documentBusy.value)
    return

  const popup = preview ? window.open('', '_blank') : null
  if (preview && !popup) {
    error.value = 'Allow popups to open the printable invoice.'
    return
  }

  if (popup)
    popup.opener = null

  documentBusy.value = true
  error.value = ''
  try {
    const response = await apiResponse('/api/finance/customer-invoices/' + invoice.id + '/pdf', {
      headers: { Accept: 'application/pdf' },
    })
    const blob = await response.blob()
    if (selected.value?.id !== invoice.id) {
      popup?.close()
      return
    }

    const url = URL.createObjectURL(blob)
    if (popup) {
      popup.location.replace(url)
      window.setTimeout(() => URL.revokeObjectURL(url), 120000)
    } else {
      const link = document.createElement('a')
      link.href = url
      link.download = invoice.invoiceNumber.replace(/[^A-Za-z0-9-]/g, '_') + '.pdf'
      document.body.appendChild(link)
      link.click()
      link.remove()
      window.setTimeout(() => URL.revokeObjectURL(url), 30000)
    }
  } catch (exception) {
    popup?.close()
    error.value = exception instanceof Error ? exception.message : 'Unable to generate invoice PDF.'
  } finally {
    documentBusy.value = false
  }
}
</script>
<template>
  <section class="collection-stack">
    <div class="page-heading catalog-page-heading">
      <!-- Finance workspace -->
      <div>
        <p class="eyebrow catalog-page-eyebrow">Finance</p>
        <h1>Customer invoices</h1>
        <p>Record received payments and track outstanding balances.</p>
      </div>
      <CButton color="primary" variant="outline" :disabled="busy" @click="refreshView"
        >Refresh</CButton
      >
    </div>
    <div v-if="error" class="status-message status-error" role="alert">{{ error }}</div>
    <div v-for="t in totals" :key="t.currency" class="collection-filters">
      <article class="collection-card">
        <small>Net invoiced</small><strong>{{ money(t.total, t.currency) }}</strong>
      </article>
      <article class="collection-card">
        <small>Payments received</small><strong>{{ money(t.paid, t.currency) }}</strong>
      </article>
      <article class="collection-card">
        <small>Outstanding</small><strong>{{ money(t.outstanding, t.currency) }}</strong>
      </article>
      <article class="collection-card">
        <small>Credits issued</small><strong>{{ money(t.credited, t.currency) }}</strong>
      </article>
      <article class="collection-card">
        <small>Refund liability</small><strong>{{ money(t.refund, t.currency) }}</strong>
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
              placeholder="Invoice or customer" /></label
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
                <th>Invoice / customer</th>
                <th>Status</th>
                <th>Net total</th>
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
                  ><small>{{ name(i.customerId) }}</small
                  ><small>{{ new Date(i.invoiceDateUtc).toLocaleDateString() }}</small>
                </td>
                <td>
                  <span :class="badgeClass(i.status)">{{ statusLabel(i.status) }}</span>
                </td>
                <td>{{ money(i.netAmount, i.currency) }}</td>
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
            <strong>{{ name(i.customerId) }}</strong
            ><small>{{ new Date(i.invoiceDateUtc).toLocaleDateString() }}</small>
            <div class="collection-row">
              <span>{{ money(i.netAmount, i.currency) }}</span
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
              : 'No customer invoices yet'
          }}</strong>
          <p v-if="!busy">
            {{
              invoices.length
                ? 'Try changing the search or filters.'
                : 'Invoices are generated when sales orders are fulfilled.'
            }}
          </p>
          <CButton
            v-if="!busy && invoices.length"
            color="secondary"
            variant="outline"
            size="sm"
            @click="clearFilters"
            >Clear filters</CButton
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
          >← Customer invoices</CButton
        >
        <template v-if="selected">
          <div class="collection-row collection-detail-title">
            <div>
              <p class="eyebrow">Invoice detail</p>
              <h2>{{ selected.invoiceNumber }}</h2>
              <small>{{ name(selected.customerId) }}</small>
            </div>
            <span :class="badgeClass(selected.status)">{{ statusLabel(selected.status) }}</span>
          </div>
          <div class="d-flex flex-wrap gap-2">
            <CButton color="primary" variant="outline" :disabled="documentBusy" @click="invoicePdf(true)">
              View / Print invoice
            </CButton>
            <CButton color="primary" :disabled="documentBusy" @click="invoicePdf(false)">
              {{ documentBusy ? 'Generating…' : 'Download PDF' }}
            </CButton>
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
                <small>Original invoice total</small
                ><strong>{{ money(selected.totalAmount, selected.currency) }}</strong>
              </article>
              <article>
                <small>Received</small
                ><strong>{{ money(selected.amountPaid, selected.currency) }}</strong>
              </article>
              <article>
                <small>Credits</small
                ><strong>{{ money(selected.creditedAmount, selected.currency) }}</strong>
              </article>
              <article>
                <small>Net invoice</small
                ><strong>{{ money(selected.netAmount, selected.currency) }}</strong>
              </article>
              <article>
                <small>Refund liability</small
                ><strong>{{ money(selected.refundLiability, selected.currency) }}</strong>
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
              <small>Sales order reference</small
              ><strong class="d-block collection-wrap">{{ selected.salesOrderId }}</strong>
            </div>
            <div>
              <small>Payments recorded</small
              ><strong class="d-block">{{ selected.payments.length }}</strong>
            </div>
          </section>
          <section v-else-if="detailTab === 'Invoice lines'" class="collection-stack">
            <h3>Invoice lines</h3>
            <div v-for="l in selected.lines" :key="l.id" class="collection-card">
              <span>{{ l.quantity }} packages × {{ money(l.unitPrice, selected.currency) }}</span
              ><strong>{{ money(l.lineTotal, selected.currency) }}</strong>
            </div>
          </section>
          <section v-else-if="detailTab === 'Payment history'" class="collection-stack">
            <h3>Payment history</h3>
            <p v-if="!selected.payments.length">No payments received.</p>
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
          <section v-else class="collection-stack">
            <h3>Credit notes</h3>
            <p v-if="!selected.creditNotes.length">No credit notes issued.</p>
            <div v-for="n in selected.creditNotes" :key="n.id" class="collection-card">
              <strong>{{ money(n.amount, selected.currency) }} · {{ n.documentNumber ?? n.reference }}</strong
              ><small
                >{{ new Date(n.issuedAtUtc).toLocaleString() }} · {{ n.returnedQuantity }} returned,
                {{ n.restockedQuantity }} restocked</small
              >
              <p>{{ n.reason }}</p>
              <small>Issued by {{ n.issuedBy }}</small>
            </div>
            <p v-if="selected.refundLiability > 0">
              Refund liability is not a recorded cash refund.
            </p>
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
              ><CButton
                v-if="
                  status(selected.status) !== 'Void' &&
                  selected.netAmount > 0 &&
                  selected.creditEligibleLines.length
                "
                color="warning"
                variant="outline"
                :disabled="busy"
                @click="openCredit"
                >Issue credit note</CButton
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
    <CModal :visible="creditOpen" @close="!busy && (creditOpen = false)"
      ><CModalHeader><CModalTitle>Issue credit note</CModalTitle></CModalHeader
      ><CModalBody class="collection-stack"
        ><div v-if="error" class="status-message status-error">{{ error }}</div>
        <p>
          Use zero returned packages for a price adjustment. Only physically received and inspected
          saleable packages can be restocked. Credit notes do not record cash refunds.
        </p>
        <label class="form-field"
          ><span>Original sales line</span
          ><select v-model="creditLine" class="form-select" @change="resetCreditLine">
            <option value="">Choose line</option>
            <option v-for="l in selected?.creditEligibleLines" :key="l.id" :value="l.id">
              {{ l.productName }} {{ l.varietyName }} · {{ l.batchCode ?? 'Unclassified' }} ·
              {{ l.quantity - l.returnedQuantity }} remaining
            </option>
          </select></label
        ><label class="form-field"
          ><span>Returned packages</span
          ><input
            v-model.number="creditQty"
            type="number"
            min="0"
            :max="
              chosenCreditLine ? chosenCreditLine.quantity - chosenCreditLine.returnedQuantity : 0
            "
            class="form-control" /></label
        ><label v-if="canRestock" class="form-field"
          ><span>Inspected saleable packages (restore to original warehouse)</span
          ><input
            v-model.number="restockQty"
            type="number"
            min="0"
            :max="Number(creditQty)"
            class="form-control" /></label
        ><label class="form-field"
          ><span>Credit amount (maximum {{ money(creditMax, selected?.currency ?? '') }})</span
          ><input
            v-model.number="creditAmount"
            type="number"
            min="0.01"
            step="0.01"
            :max="creditMax"
            class="form-control" /></label
        ><label class="form-field"
          ><span>Unique credit note reference</span
          ><input v-model="creditReference" maxlength="100" class="form-control" /></label
        ><label class="form-field"
          ><span>Reason / inspection details</span
          ><textarea
            v-model="creditReason"
            maxlength="500"
            class="form-control"
          /></label></CModalBody
      ><CModalFooter
        ><CButton color="secondary" variant="outline" :disabled="busy" @click="creditOpen = false"
          >Cancel</CButton
        ><CButton color="warning" :disabled="busy || !creditValid" @click="issueCredit"
          >Issue credit note</CButton
        ></CModalFooter
      ></CModal
    >
    <CModal :visible="paymentOpen" @close="!busy && (paymentOpen = false)"
      ><CModalHeader><CModalTitle>Record received payment</CModalTitle></CModalHeader
      ><CModalBody class="collection-stack"
        ><div v-if="error" class="status-message status-error">{{ error }}</div>
        <p>
          Record only funds actually received and cleared. Leave payment date blank for the current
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
