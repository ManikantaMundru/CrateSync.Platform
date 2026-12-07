<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { CButton, CModal, CModalHeader, CModalTitle, CModalBody, CModalFooter } from '@coreui/vue'
import { apiFetch } from '@/services/api'
interface Policy {
  customerId: string
  currency: string
  creditLimit: number | null
  paymentTermsDays: number
}
interface Exposure {
  customerId: string
  currency: string
  creditLimit: number | null
  outstandingInvoices: number
  openOrders: number
  totalExposure: number
  availableCredit: number | null
}
interface Invoice {
  invoiceId: string
  customerId: string
  customerName: string
  invoiceNumber: string
  currency: string
  invoiceDateUtc: string
  dueAtUtc: string | null
  outstanding: number
  daysOverdue: number | null
  bucket: string
}
interface Override {
  id: string
  customerId: string
  salesOrderId: string
  orderNumber: string
  currency: string
  creditLimit: number
  exposureBefore: number
  orderAmount: number
  approvedBy: string
  reason: string
  approvedAtUtc: string
}
interface Report {
  policies: Policy[]
  exposures: Exposure[]
  invoices: Invoice[]
  overrides: Override[]
}
const report = ref<Report | null>(null),
  customers = ref<{ id: string; name: string }[]>([]),
  busy = ref(false),
  error = ref('')
const search = ref(''),
  currencyFilter = ref(''),
  bucketFilter = ref(''),
  tab = ref('Credit limits')
const editOpen = ref(false),
  customerId = ref(''),
  currency = ref('INR'),
  limit = ref<number | string>(''),
  terms = ref<number | string>(15)
const name = (id: string) =>
  customers.value.find((c) => c.id === id)?.name ??
  report.value?.invoices.find((i) => i.customerId === id)?.customerName ??
  id
const money = (n: number | null, c: string) =>
  n === null
    ? 'Unlimited'
    : c + ' ' + n.toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 })
const buckets = [
  { key: 'NotDue', label: 'Not yet due' },
  { key: '1-30', label: '1–30 days' },
  { key: '31-60', label: '31–60 days' },
  { key: '61-90', label: '61–90 days' },
  { key: '90+', label: 'Over 90 days' },
  { key: 'UnknownTerms', label: 'Due date unknown' },
]
const matches = (id: string, c: string) =>
  (!currencyFilter.value || currencyFilter.value === c) &&
  name(id).toLowerCase().includes(search.value.trim().toLowerCase())
const exposures = computed(
  () => report.value?.exposures.filter((e) => matches(e.customerId, e.currency)) ?? []
)
const invoices = computed(
  () =>
    report.value?.invoices.filter(
      (i) =>
        matches(i.customerId, i.currency) &&
        (!bucketFilter.value || i.bucket === bucketFilter.value)
    ) ?? []
)
const overrides = computed(
  () => report.value?.overrides.filter((o) => matches(o.customerId, o.currency)) ?? []
)
const currencies = computed(() =>
  [
    ...new Set([
      ...(report.value?.exposures.map((e) => e.currency) ?? []),
      ...(report.value?.invoices.map((i) => i.currency) ?? []),
    ]),
  ].sort()
)
const totals = computed(() =>
  [...new Set(invoices.value.map((i) => i.currency))].map((c) => ({
    currency: c,
    amount: invoices.value.filter((i) => i.currency === c).reduce((a, i) => a + i.outstanding, 0),
    buckets: buckets.map((b) => ({
      ...b,
      amount: invoices.value
        .filter((i) => i.currency === c && i.bucket === b.key)
        .reduce((a, i) => a + i.outstanding, 0),
    })),
  }))
)
const valid = computed(
  () =>
    !!customerId.value &&
    /^[A-Z]{3}$/.test(currency.value) &&
    Number.isInteger(Number(terms.value)) &&
    String(terms.value).trim() !== '' &&
    Number(terms.value) >= 0 &&
    Number(terms.value) <= 365 &&
    (limit.value === '' ||
      (Number.isFinite(Number(limit.value)) &&
        Number(limit.value) >= 0 &&
        Math.abs(Number(limit.value) * 100 - Math.round(Number(limit.value) * 100)) < 0.000001))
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
  report.value = await apiFetch<Report>('/api/finance/credit')
}
onMounted(
  () =>
    void run(async () => {
      await refresh()
      for (let page = 1; page <= 100; page++) {
        const res = await apiFetch<{ items: { id: string; name: string }[]; totalCount: number }>(
          '/api/Customer?page=' + page + '&pageSize=50'
        )
        customers.value.push(...res.items)
        if (!res.items.length || customers.value.length >= res.totalCount) break
      }
    })
)
function openPolicy(e?: Exposure) {
  customerId.value = e?.customerId ?? ''
  currency.value = e?.currency ?? 'INR'
  const p = report.value?.policies.find(
    (p) => p.customerId === customerId.value && p.currency === currency.value
  )
  limit.value = p?.creditLimit ?? ''
  terms.value = p?.paymentTermsDays ?? 15
  editOpen.value = true
}
function selectPolicy() {
  const p = report.value?.policies.find(
    (p) => p.customerId === customerId.value && p.currency === currency.value
  )
  limit.value = p?.creditLimit ?? ''
  terms.value = p?.paymentTermsDays ?? 15
}
async function save() {
  if (!valid.value) return
  await run(async () => {
    await apiFetch('/api/finance/credit/' + customerId.value, {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({
        currency: currency.value,
        creditLimit: limit.value === '' ? null : Number(limit.value),
        paymentTermsDays: Number(terms.value),
      }),
    })
    editOpen.value = false
    await refresh()
  })
}
</script>
<template>
  <section class="collection-stack">
    <div class="page-heading catalog-page-heading">
      <div>
        <p class="eyebrow catalog-page-eyebrow">Finance</p>
        <h1>Customer credit &amp; ageing</h1>
        <p>Manage customer credit exposure and outstanding receivables.</p>
      </div>
      <div class="collection-actions">
        <CButton color="primary" :disabled="busy" @click="openPolicy()">Configure credit</CButton
        ><CButton color="secondary" variant="outline" :disabled="busy" @click="run(refresh)"
          >Refresh</CButton
        >
      </div>
    </div>
    <div v-if="error" class="status-message status-error" role="alert">{{ error }}</div>
    <div class="collection-card">
      <div class="collection-filters">
        <label class="form-field"
          ><span>Customer</span
          ><input v-model="search" class="form-control" placeholder="Search customer" /></label
        ><label class="form-field"
          ><span>Currency</span
          ><select v-model="currencyFilter" class="form-select">
            <option value="">All currencies</option>
            <option v-for="c in currencies" :key="c">{{ c }}</option>
          </select></label
        >
      </div>
      <small
        >Credit exposure includes outstanding invoices and committed orders without active invoices.
        Limits are checked when confirming a draft order. No configured limit means unlimited
        credit.</small
      >
    </div>
    <nav class="collection-actions" aria-label="Credit views">
      <CButton
        v-for="t in ['Credit limits', 'Receivables ageing', 'Override history']"
        :key="t"
        :color="tab === t ? 'primary' : 'secondary'"
        :variant="tab === t ? undefined : 'outline'"
        @click="tab = t"
        >{{ t }}</CButton
      >
    </nav>
    <section v-if="tab === 'Credit limits'" class="collection-stack">
      <div v-for="e in exposures" :key="e.customerId + e.currency" class="collection-card">
        <div class="collection-row">
          <strong>{{ name(e.customerId) }} · {{ e.currency }}</strong
          ><CButton
            size="sm"
            color="secondary"
            variant="outline"
            :disabled="busy"
            @click="openPolicy(e)"
            >Edit policy</CButton
          >
        </div>
        <div class="collection-kpis">
          <article>
            <small>Credit limit</small><strong>{{ money(e.creditLimit, e.currency) }}</strong>
          </article>
          <article>
            <small>Outstanding invoices</small
            ><strong>{{ money(e.outstandingInvoices, e.currency) }}</strong>
          </article>
          <article>
            <small>Committed orders</small><strong>{{ money(e.openOrders, e.currency) }}</strong>
          </article>
          <article>
            <small>Total exposure</small><strong>{{ money(e.totalExposure, e.currency) }}</strong>
          </article>
          <article>
            <small>Available credit</small
            ><strong
              :class="e.availableCredit !== null && e.availableCredit < 0 ? 'text-danger' : ''"
              >{{ money(e.availableCredit, e.currency) }}</strong
            >
          </article>
        </div>
        <small
          >Payment terms:
          {{
            report?.policies.find((p) => p.customerId === e.customerId && p.currency === e.currency)
              ?.paymentTermsDays ?? 'Not configured'
          }}
          days</small
        >
      </div>
      <p v-if="!exposures.length" class="collection-card collection-empty">
        No matching credit accounts. Configure a customer credit policy to get started.
      </p>
    </section>
    <section v-else-if="tab === 'Receivables ageing'" class="collection-stack">
      <div class="collection-card">
        <label class="form-field"
          ><span>Ageing bucket</span
          ><select v-model="bucketFilter" class="form-select">
            <option value="">All buckets</option>
            <option v-for="b in buckets" :key="b.key" :value="b.key">{{ b.label }}</option>
          </select></label
        ><small
          >Ageing is based on each invoice's saved due date, not today's credit policy. Existing
          invoices without due dates are shown separately.</small
        >
      </div>
      <div v-for="t in totals" :key="t.currency" class="collection-card">
        <div class="collection-row">
          <strong>{{ t.currency }} outstanding</strong
          ><strong>{{ money(t.amount, t.currency) }}</strong>
        </div>
        <div class="collection-kpis">
          <article v-for="b in t.buckets" :key="b.key">
            <small>{{ b.label }}</small
            ><strong>{{ money(b.amount, t.currency) }}</strong>
          </article>
        </div>
      </div>
      <div v-for="i in invoices" :key="i.invoiceId" class="collection-card">
        <div class="collection-row">
          <strong>{{ i.customerName }}</strong
          ><strong>{{ money(i.outstanding, i.currency) }}</strong>
        </div>
        <small class="collection-wrap">{{ i.invoiceNumber }}</small
        ><span
          >Due: {{ i.dueAtUtc ? new Date(i.dueAtUtc).toLocaleDateString() : 'Unknown' }} ·
          {{ buckets.find((b) => b.key === i.bucket)?.label }}</span
        >
      </div>
      <p v-if="!invoices.length" class="collection-card collection-empty">
        No outstanding invoices match these filters.
      </p>
    </section>
    <section v-else class="collection-stack">
      <div v-for="o in overrides" :key="o.id" class="collection-card">
        <div class="collection-row">
          <strong>{{ name(o.customerId) }} · {{ o.orderNumber }}</strong
          ><strong>{{ money(o.orderAmount, o.currency) }}</strong>
        </div>
        <small
          >{{ new Date(o.approvedAtUtc).toLocaleString() }} · Approved by {{ o.approvedBy }}</small
        >
        <div class="collection-kpis">
          <article>
            <small>Credit limit at approval</small
            ><strong>{{ money(o.creditLimit, o.currency) }}</strong>
          </article>
          <article>
            <small>Exposure before approval</small
            ><strong>{{ money(o.exposureBefore, o.currency) }}</strong>
          </article>
          <article>
            <small>Amount above limit</small
            ><strong>{{
              money(o.exposureBefore + o.orderAmount - o.creditLimit, o.currency)
            }}</strong>
          </article>
        </div>
        <p class="mb-0 collection-wrap">{{ o.reason }}</p>
      </div>
      <p v-if="!overrides.length" class="collection-card collection-empty">
        No credit exceptions match these filters.
      </p>
    </section>
    <CModal :visible="editOpen" @close="!busy && (editOpen = false)"
      ><CModalHeader><CModalTitle>Customer credit policy</CModalTitle></CModalHeader
      ><CModalBody class="collection-stack"
        ><div v-if="error" class="status-message status-error">{{ error }}</div>
        <label class="form-field"
          ><span>Customer</span
          ><select v-model="customerId" class="form-select" @change="selectPolicy">
            <option value="">Select customer</option>
            <option v-for="c in customers" :key="c.id" :value="c.id">{{ c.name }}</option>
          </select></label
        ><label class="form-field"
          ><span>Currency</span
          ><input
            v-model="currency"
            maxlength="3"
            class="form-control"
            @input="currency = currency.toUpperCase()"
            @change="selectPolicy" /></label
        ><label class="form-field"
          ><span>Credit limit (blank = unlimited)</span
          ><input
            v-model.number="limit"
            type="number"
            min="0"
            step="0.01"
            class="form-control" /></label
        ><label class="form-field"
          ><span>Payment terms (days)</span
          ><input
            v-model.number="terms"
            type="number"
            min="0"
            max="365"
            step="1"
            class="form-control" /></label
        ><small
          >Zero limit blocks positive credit exposure. Terms apply to newly issued invoices
          only.</small
        ></CModalBody
      ><CModalFooter
        ><CButton color="secondary" variant="outline" :disabled="busy" @click="editOpen = false"
          >Cancel</CButton
        ><CButton color="primary" :disabled="busy || !valid" @click="save"
          >Save policy</CButton
        ></CModalFooter
      ></CModal
    >
  </section>
</template>
<style scoped src="./invoice-collection.css"></style>
