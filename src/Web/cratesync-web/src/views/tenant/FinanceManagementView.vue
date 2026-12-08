<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import FinanceSettingsPanel from './FinanceSettingsPanel.vue'
import CustomerCreditPanel from './CustomerCreditPanel.vue'
import CashFlowPanel from './CashFlowPanel.vue'
import SupplierInvoicesPanel from './SupplierInvoicesPanel.vue'
import CustomerInvoicesPanel from './CustomerInvoicesPanel.vue'
import { CButton } from '@coreui/vue'
import { apiFetch } from '@/services/api'
import { useAuthStore } from '@/stores/auth'

interface Sale {
  lineId: string
  orderId: string
  orderNumber: string
  fulfilledAtUtc: string
  customerId: string
  customerName: string
  warehouseId: string
  warehouseName: string
  productName: string
  varietyName: string
  batchId: string
  batchCode: string | null
  shipmentId: string | null
  quantity: number
  unitPrice: number
  currency: string
  invoiceId: string | null
  invoiceNumber: string | null
  invoiceTotal: number | null
  invoiceCurrency: string | null
  amountPaid: number
  paidInPeriod: number
  fullyPaidAtUtc: string | null
  orderTotal: number
  invoiceCredits: number
  lineCredits: number
  restockedQuantity: number
  netInvoiceTotal: number
}
interface Row {
  sale: Sale
  revenue: number
  landedCostPerPackage: number | null
  costOfGoods: number | null
  grossProfit: number | null
  grossMarginPercent: number | null
  pendingReason: string | null
  collectionStatus: string
  collectedGrossProfit: number | null
  pendingCollectionProfit: number | null
}
const section = ref<'profitability' | 'invoices' | 'suppliers' | 'cashflow' | 'credit' | 'settings'>('invoices')
const auth = useAuthStore()
const allowed = computed(() => {
  const t = auth.me?.currentTenant
  return (
    t?.accessMode === 'SuperAdmin' ||
    t?.roles.includes('TenantOwner') ||
    t?.roles.includes('Finance')
  )
})
const day = (d: Date) =>
  [
    d.getFullYear(),
    String(d.getMonth() + 1).padStart(2, '0'),
    String(d.getDate()).padStart(2, '0'),
  ].join('-')
const now = new Date()
const from = ref(day(new Date(now.getFullYear(), now.getMonth(), 1))),
  to = ref(day(now))
const rows = ref<Row[]>([]),
  busy = ref(false),
  error = ref(''),
  warehouse = ref(''),
  customer = ref(''),
  currency = ref(''),
  search = ref(''),
  pendingOnly = ref(false)
const groupBy = ref<'order' | 'batch' | 'shipment' | 'warehouse' | 'customer'>('batch')
const loaded = ref(false)
const dateBasis = ref('Sales'),
  appliedBasis = ref('Sales'),
  appliedFrom = ref(''),
  appliedTo = ref(''),
  collectionFilter = ref('')
const statusLabels: Record<string, string> = {
  Paid: 'Fully paid',
  Partial: 'Partially paid',
  Pending: 'Unpaid',
  MissingInvoice: 'Missing invoice',
  Void: 'Void invoice',
  ReconciliationRequired: 'Needs reconciliation',
}
const statusLabel = (s: string) => statusLabels[s] ?? s
const settledInPeriod = (r: Row) =>
  r.collectionStatus === 'Paid' &&
  !!r.sale.fullyPaidAtUtc &&
  +new Date(r.sale.fullyPaidAtUtc) >= +new Date(appliedFrom.value) &&
  +new Date(r.sale.fullyPaidAtUtc) < +new Date(appliedTo.value)
const options = (key: 'warehouseName' | 'customerName' | 'currency') =>
  [...new Set(rows.value.map((r) => r.sale[key]))].sort()
const visible = computed(() =>
  rows.value.filter(
    (r) =>
      (!warehouse.value || r.sale.warehouseName === warehouse.value) &&
      (!customer.value || r.sale.customerName === customer.value) &&
      (!currency.value || r.sale.currency === currency.value) &&
      (!pendingOnly.value || !!r.pendingReason) &&
      (!collectionFilter.value || r.collectionStatus === collectionFilter.value) &&
      [
        r.sale.orderNumber,
        r.sale.productName,
        r.sale.varietyName,
        r.sale.batchCode,
        r.sale.customerName,
      ]
        .join(' ')
        .toLowerCase()
        .includes(search.value.trim().toLowerCase())
  )
)
function aggregate(items: Row[]) {
  const known = items.filter((r) => r.grossProfit !== null)
  const revenue = items.reduce((a, r) => a + r.revenue, 0),
    knownRevenue = known.reduce((a, r) => a + r.revenue, 0)
  const cost = known.reduce((a, r) => a + (r.costOfGoods ?? 0), 0),
    profit = known.reduce((a, r) => a + (r.grossProfit ?? 0), 0)
  const collected = items.filter(
    (r) => r.collectionStatus === 'Paid' && (appliedBasis.value === 'Sales' || settledInPeriod(r))
  )
  const collectedKnown = collected.filter((r) => r.collectedGrossProfit !== null)
  const pendingCollection = items.filter(
    (r) => r.collectionStatus === 'Pending' || r.collectionStatus === 'Partial'
  )
  const reconciliation = items.filter(
    (r) => !['Paid', 'Pending', 'Partial'].includes(r.collectionStatus)
  )
  return {
    revenue,
    knownRevenue,
    cost,
    profit,
    collected: collectedKnown.reduce((a, r) => a + (r.collectedGrossProfit ?? 0), 0),
    collectedUnknown: collected.length - collectedKnown.length,
    pendingCollection: pendingCollection.reduce((a, r) => a + (r.pendingCollectionProfit ?? 0), 0),
    pendingCollectionUnknown: pendingCollection.filter((r) => r.pendingCollectionProfit === null)
      .length,
    reconciliation: reconciliation.length,
    pending: items.length - known.length,
    known: known.length,
    margin: knownRevenue > 0 ? (profit / knownRevenue) * 100 : null,
  }
}
const totals = computed(() =>
  [...new Set(visible.value.map((r) => r.sale.currency))].map((c) => ({
    currency: c,
    ...aggregate(visible.value.filter((r) => r.sale.currency === c)),
  }))
)
// Payment balances are invoice-level, not batch-level. Deduplicate before summing.
const invoiceTotals = computed(() => {
  const orders = new Map<string, Row>()
  for (const r of visible.value) orders.set(r.sale.orderId, r)
  const result = new Map<
    string,
    {
      currency: string
      invoiced: number
      received: number
      inPeriod: number
      outstanding: number
      credits: number
      refund: number
      exceptions: number
      paid: number
      partial: number
      pending: number
    }
  >()
  for (const r of orders.values()) {
    const s = r.sale,
      c = s.currency
    let t = result.get(c)
    if (!t) {
      t = {
        currency: c,
        invoiced: 0,
        received: 0,
        inPeriod: 0,
        outstanding: 0,
        credits: 0,
        refund: 0,
        exceptions: 0,
        paid: 0,
        partial: 0,
        pending: 0,
      }
      result.set(c, t)
    }
    if (!['Paid', 'Pending', 'Partial'].includes(r.collectionStatus)) {
      t.exceptions++
      continue
    }
    t.invoiced += s.netInvoiceTotal
    t.received += s.amountPaid
    t.inPeriod += s.paidInPeriod
    t.outstanding += Math.max(0, s.netInvoiceTotal - s.amountPaid)
    t.credits += s.invoiceCredits
    t.refund += Math.max(0, s.amountPaid - s.netInvoiceTotal)
    if (r.collectionStatus === 'Paid') t.paid++
    else if (r.collectionStatus === 'Partial') t.partial++
    else t.pending++
  }
  return [...result.values()]
})
const groups = computed(() => {
  const map = new Map<string, { label: string; currency: string; rows: Row[] }>()
  for (const row of visible.value) {
    const s = row.sale
    const label =
      groupBy.value === 'order'
        ? s.orderNumber
        : groupBy.value === 'batch'
        ? [s.productName, s.varietyName, s.batchCode ?? 'Unclassified'].join(' · ')
        : groupBy.value === 'shipment'
        ? s.shipmentId ?? 'Unknown shipment'
        : groupBy.value === 'warehouse'
        ? s.warehouseName
        : s.customerName
    const identity =
      groupBy.value === 'order'
        ? s.orderId
        : groupBy.value === 'batch'
        ? s.batchId + '|' + s.varietyName + '|' + (s.shipmentId ?? 'unknown')
        : groupBy.value === 'shipment'
        ? s.shipmentId
        : groupBy.value === 'warehouse'
        ? s.warehouseId
        : s.customerId
    const key = JSON.stringify([s.currency, identity])
    const g = map.get(key)
    if (g) g.rows.push(row)
    else map.set(key, { label, currency: s.currency, rows: [row] })
  }
  return [...map.entries()].map(([key, g]) => ({ key, ...g, ...aggregate(g.rows) }))
})
const money = (v: number | null, c: string) =>
  v === null
    ? 'Pending'
    : c + ' ' + v.toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 })
async function load() {
  if (!allowed.value || busy.value) return
  error.value = ''
  busy.value = true
  loaded.value = false
  rows.value = []
  try {
    const start = new Date(from.value + 'T00:00:00'),
      end = new Date(to.value + 'T00:00:00')
    end.setDate(end.getDate() + 1)
    if (!Number.isFinite(+start) || !Number.isFinite(+end) || end <= start)
      throw new Error('Choose a valid date range.')
    const q = new URLSearchParams({
      fromUtc: start.toISOString(),
      toUtc: end.toISOString(),
      dateBasis: dateBasis.value,
    })
    appliedBasis.value = dateBasis.value
    appliedFrom.value = start.toISOString()
    appliedTo.value = end.toISOString()
    rows.value = await apiFetch<Row[]>('/api/finance/profitability?' + q.toString())
    warehouse.value = ''
    customer.value = ''
    currency.value = ''
    collectionFilter.value = ''
    loaded.value = true
  } catch (e) {
    error.value = e instanceof Error ? e.message : 'Unable to load profitability.'
  } finally {
    busy.value = false
  }
}
onMounted(() => void load())
function openProfitability() {
  section.value = 'profitability'
  void load()
}
</script>

<template>
  <section v-if="allowed" class="page-stack finance-page">
    <nav class="d-flex gap-2 flex-wrap" aria-label="Finance sections">
      <CButton
        :color="section === 'invoices' ? 'primary' : 'secondary'"
        :variant="section === 'invoices' ? undefined : 'outline'"
        @click="section = 'invoices'"
        >Customer invoices</CButton
      ><CButton
        :color="section === 'suppliers' ? 'primary' : 'secondary'"
        :variant="section === 'suppliers' ? undefined : 'outline'"
        @click="section = 'suppliers'"
        >Supplier invoices</CButton
      ><CButton
        :color="section === 'profitability' ? 'primary' : 'secondary'"
        :variant="section === 'profitability' ? undefined : 'outline'"
        @click="openProfitability"
        >Profitability</CButton
      ><CButton
        :color="section === 'cashflow' ? 'primary' : 'secondary'"
        :variant="section === 'cashflow' ? undefined : 'outline'"
        @click="section = 'cashflow'"
        >Cash flow</CButton
      ><CButton
        :color="section === 'credit' ? 'primary' : 'secondary'"
        :variant="section === 'credit' ? undefined : 'outline'"
        @click="section = 'credit'"
        >Credit &amp; ageing</CButton
      >
      <CButton
        :color="section === 'settings' ? 'primary' : 'secondary'"
        :variant="section === 'settings' ? undefined : 'outline'"
        @click="section = 'settings'"
      >Finance settings</CButton>
    </nav>
    <FinanceSettingsPanel v-if="section === 'settings'" />
    <CustomerInvoicesPanel v-else-if="section === 'invoices'" />
    <SupplierInvoicesPanel v-else-if="section === 'suppliers'" />
    <CashFlowPanel v-else-if="section === 'cashflow'" />
    <CustomerCreditPanel v-else-if="section === 'credit'" />
    <template v-else>
      <div class="page-heading catalog-page-heading">
        <div>
          <p class="eyebrow catalog-page-eyebrow">Finance</p>
          <h1>Sales profitability</h1>
          <p>
            Expected gross profit and profit on fully settled customer invoices, adjusted for issued
            credits and restored stock.
          </p>
        </div>
      </div>
      <div class="finance-panel finance-stack">
        <div class="finance-filters">
          <label class="form-field"
            ><span>Date basis</span
            ><select v-model="dateBasis" class="form-select" :disabled="busy">
              <option value="Sales">Sale fulfilment date</option>
              <option value="Payments">Payment / credit activity date</option>
            </select></label
          >
          <label class="form-field"
            ><span>From</span
            ><input v-model="from" type="date" class="form-control" :disabled="busy"
          /></label>
          <label class="form-field"
            ><span>Through (inclusive)</span
            ><input v-model="to" type="date" class="form-control" :disabled="busy"
          /></label>
          <CButton color="primary" :disabled="busy" @click="load">{{
            busy ? 'Loading…' : 'Apply dates'
          }}</CButton>
        </div>
        <p class="finance-note">
          Sales basis shows current collection status of sales fulfilled in the period. Payment
          basis includes orders with payments in the period, including older sales; collected profit
          counts only invoices fully settled in the period. Live estimate, not a locked accounting
          valuation. Includes fulfilled orders only. Later cost corrections can change historical
          margins. Warehouse-to-warehouse costs, overhead, taxes and returns are not included.
          Different currencies are never combined.
        </p>
      </div>
      <div v-if="error" class="status-message status-error" role="alert">{{ error }}</div>
      <template v-if="loaded">
        <div class="finance-panel finance-filters">
          <label class="form-field"
            ><span>Warehouse</span
            ><select v-model="warehouse" class="form-select">
              <option value="">All warehouses</option>
              <option v-for="w in options('warehouseName')" :key="w">{{ w }}</option>
            </select></label
          >
          <label class="form-field"
            ><span>Customer</span
            ><select v-model="customer" class="form-select">
              <option value="">All customers</option>
              <option v-for="c in options('customerName')" :key="c">{{ c }}</option>
            </select></label
          >
          <label class="form-field"
            ><span>Currency</span
            ><select v-model="currency" class="form-select">
              <option value="">All currencies</option>
              <option v-for="c in options('currency')" :key="c">{{ c }}</option>
            </select></label
          >
          <label class="form-field"
            ><span>Search</span
            ><input v-model="search" class="form-control" placeholder="Order, product or batch"
          /></label>
          <label class="form-field"
            ><span>Group by</span
            ><select v-model="groupBy" class="form-select">
              <option value="batch">Batch</option>
              <option value="order">Sales order</option>
              <option value="shipment">Shipment</option>
              <option value="warehouse">Warehouse</option>
              <option value="customer">Customer</option>
            </select></label
          >
          <label class="form-field"
            ><span>Invoice status</span
            ><select v-model="collectionFilter" class="form-select">
              <option value="">All statuses</option>
              <option
                v-for="s in [
                  'Paid',
                  'Partial',
                  'Pending',
                  'MissingInvoice',
                  'Void',
                  'ReconciliationRequired',
                ]"
                :key="s"
                :value="s"
              >
                {{ statusLabel(s) }}
              </option>
            </select></label
          >
          <label class="finance-check"
            ><input v-model="pendingOnly" type="checkbox" /> Pending costs only</label
          >
        </div>
        <section
          v-for="i in invoiceTotals"
          :key="'invoice-' + i.currency"
          class="finance-panel finance-stack"
        >
          <h2>{{ i.currency }} · Customer collections</h2>
          <p class="finance-note">
            Whole invoice balances for matching orders, counted once per order. Excludes invoices
            requiring reconciliation. Not allocated to individual batches.
          </p>
          <div class="finance-kpis">
            <article>
              <small>Net invoiced</small><strong>{{ money(i.invoiced, i.currency) }}</strong>
            </article>
            <article>
              <small>Received to date</small><strong>{{ money(i.received, i.currency) }}</strong>
            </article>
            <article>
              <small>Received in selected period</small
              ><strong>{{ money(i.inPeriod, i.currency) }}</strong>
            </article>
            <article>
              <small>Credits issued</small><strong>{{ money(i.credits, i.currency) }}</strong>
            </article>
            <article>
              <small>Refund liability</small><strong>{{ money(i.refund, i.currency) }}</strong>
            </article>
            <article>
              <small>Outstanding to date</small
              ><strong>{{ money(i.outstanding, i.currency) }}</strong>
            </article>
            <article>
              <small>Collection rate to date</small
              ><strong>{{
                i.invoiced > 0
                  ? ((Math.min(i.received - i.refund, i.invoiced) / i.invoiced) * 100).toFixed(2) +
                    '%'
                  : '—'
              }}</strong>
            </article>
          </div>
          <small
            >{{ i.paid }} paid · {{ i.partial }} partial · {{ i.pending }} unpaid ·
            {{ i.exceptions }} missing, void or inconsistent</small
          >
        </section>
        <section v-for="t in totals" :key="t.currency" class="finance-panel finance-stack">
          <h2>{{ t.currency }} summary</h2>
          <div class="finance-kpis">
            <article>
              <small>{{
                appliedBasis === 'Payments' ? 'Sales value of matching orders' : 'Fulfilled revenue'
              }}</small
              ><strong>{{ money(t.revenue, t.currency) }}</strong>
            </article>
            <article>
              <small>Cost of goods (known lines)</small
              ><strong>{{ t.known ? money(t.cost, t.currency) : 'Pending' }}</strong>
            </article>
            <article>
              <small>Expected gross profit (known lines)</small
              ><strong :class="t.profit < 0 ? 'text-danger' : ''">{{
                t.known ? money(t.profit, t.currency) : 'Pending'
              }}</strong>
            </article>
            <article>
              <small
                >{{
                  appliedBasis === 'Payments'
                    ? 'Profit on invoices settled in period'
                    : 'Collected gross profit'
                }}
                (known lines)</small
              ><strong>{{ money(t.collected, t.currency) }}</strong>
            </article>
            <article>
              <small>Profit pending collection (known lines)</small
              ><strong>{{ money(t.pendingCollection, t.currency) }}</strong>
            </article>
            <article>
              <small>Gross margin (known lines)</small
              ><strong>{{ t.margin === null ? 'Pending' : t.margin.toFixed(2) + '%' }}</strong>
            </article>
          </div>
          <p
            v-if="t.collectedUnknown || t.pendingCollectionUnknown || t.reconciliation"
            class="finance-note"
          >
            {{ t.collectedUnknown }} collected-profit lines and
            {{ t.pendingCollectionUnknown }} pending-profit lines have unknown costs;
            {{ t.reconciliation }} lines have invoice reconciliation issues. Known subtotals are not
            complete profit totals.
          </p>
          <p v-if="t.pending" class="finance-note">
            {{ t.pending }} lines pending cost verification. Known-cost revenue:
            {{ money(t.knownRevenue, t.currency) }}. Total profit is not yet known.
          </p>
        </section>
        <p v-if="!visible.length" class="finance-panel finance-note">
          No fulfilled sales match these filters.
        </p>
        <section v-for="g in groups" :key="g.key" class="finance-panel finance-stack">
          <div class="finance-heading">
            <h2>{{ g.label }}</h2>
            <strong>{{ money(g.revenue, g.currency) }}</strong>
          </div>
          <small
            >{{ g.rows.length }} lines · {{ g.pending }} pending · Expected profit (known):
            {{ g.known ? money(g.profit, g.currency) : 'Pending' }} · Collected (known):
            {{ money(g.collected, g.currency) }} · Pending collection (known):
            {{ money(g.pendingCollection, g.currency) }}</small
          >
          <details v-for="r in g.rows" :key="r.sale.lineId" class="finance-line">
            <summary>
              {{ r.sale.orderNumber }} · {{ r.sale.varietyName }} · {{ r.sale.quantity }} packages —
              {{ money(r.revenue, r.sale.currency) }}
            </summary>
            <div class="finance-line-content">
              <span
                >{{ r.sale.customerName }} · {{ r.sale.warehouseName }} ·
                {{ r.sale.batchCode ?? 'Unclassified' }}</span
              ><span>Sale price / package: {{ money(r.sale.unitPrice, r.sale.currency) }}</span
              ><span
                >Landed cost / package: {{ money(r.landedCostPerPackage, r.sale.currency) }}</span
              ><span v-if="r.sale.lineCredits"
                >Credits: {{ money(r.sale.lineCredits, r.sale.currency) }} · Restocked:
                {{ r.sale.restockedQuantity }}</span
              ><span>Cost of goods: {{ money(r.costOfGoods, r.sale.currency) }}</span
              ><span>Expected gross profit: {{ money(r.grossProfit, r.sale.currency) }}</span
              ><span
                >Invoice: {{ r.sale.invoiceNumber ?? 'Not generated' }} ·
                {{ statusLabel(r.collectionStatus) }}</span
              ><span v-if="r.sale.fullyPaidAtUtc"
                >Fully settled: {{ new Date(r.sale.fullyPaidAtUtc).toLocaleString() }}</span
              ><span
                >Collected profit{{ appliedBasis === 'Payments' ? ' in period' : '' }}:
                {{
                  money(
                    appliedBasis === 'Payments' &&
                      r.collectionStatus === 'Paid' &&
                      !settledInPeriod(r)
                      ? 0
                      : r.collectedGrossProfit,
                    r.sale.currency
                  )
                }}</span
              ><span
                >Profit pending collection:
                {{ money(r.pendingCollectionProfit, r.sale.currency) }}</span
              ><span
                >Margin:
                {{ r.grossMarginPercent === null ? 'Pending' : r.grossMarginPercent + '%' }}</span
              >
              <p v-if="r.pendingReason" class="finance-note">{{ r.pendingReason }}</p>
            </div>
          </details>
        </section>
      </template>
    </template>
  </section>
  <p v-else class="status-message status-error">Finance access is required.</p>
</template>
<style scoped>
.finance-page {
  gap: 1rem;
}
.finance-panel {
  min-width: 0;
  border: 1px solid var(--cui-border-color, #dfe7ee);
  border-radius: 14px;
  padding: 1rem;
  background: var(--cui-body-bg, #fff);
  color: var(--cui-body-color, #172033);
}
.finance-stack {
  display: grid;
  gap: 0.75rem;
}
.finance-filters {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(min(100%, 180px), 1fr));
  gap: 0.75rem;
  align-items: end;
}
.finance-filters > .btn {
  justify-self: start;
}
.finance-check {
  display: flex;
  gap: 0.5rem;
  align-items: center;
  min-height: 36px;
  font-size: 0.85rem;
}
.finance-kpis {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(min(100%, 170px), 1fr));
  gap: 0.65rem;
}
.finance-kpis article {
  display: grid;
  gap: 0.25rem;
  padding: 0.75rem;
  border: 1px solid var(--cui-border-color, #dfe7ee);
  border-radius: 10px;
  background: var(--cui-tertiary-bg, #f8fafc);
  overflow-wrap: anywhere;
}
.finance-kpis strong {
  font-size: 1.15rem;
}
.finance-heading {
  display: flex;
  justify-content: space-between;
  gap: 0.75rem;
  flex-wrap: wrap;
}
.finance-panel h2 {
  font-size: 1rem;
  margin: 0;
  overflow-wrap: anywhere;
}
.finance-note {
  font-size: 0.83rem;
  color: var(--cui-secondary-color, #65758b);
  margin: 0;
}
.finance-line {
  border: 1px solid var(--cui-border-color, #dfe7ee);
  border-radius: 9px;
  padding: 0.7rem;
  overflow-wrap: anywhere;
  font-size: 0.83rem;
}
.finance-line summary {
  cursor: pointer;
  font-weight: 600;
}
.finance-line-content {
  display: grid;
  gap: 0.35rem;
  padding-top: 0.75rem;
}
.finance-line-content span {
  display: block;
}
@media (max-width: 575px) {
  .finance-filters > .btn {
    width: 100%;
    min-height: 44px;
  }
  .finance-kpis {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }
  .finance-kpis strong {
    font-size: 0.95rem;
  }
}
</style>
