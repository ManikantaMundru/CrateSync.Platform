<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { CButton } from '@coreui/vue'
import { apiFetch } from '@/services/api'
interface Summary {
  currency: string
  received: number
  paid: number
  netMovement: number
  receiptCount: number
  paymentCount: number
}
interface Day {
  currency: string
  dayUtc: string
  received: number
  paid: number
  netMovement: number
}
interface Transaction {
  paymentId: string
  direction: 'Receipt' | 'Payment'
  invoiceId: string
  invoiceNumber: string
  partnerId: string
  partnerName: string
  relatedId: string
  paidAtUtc: string
  amount: number
  currency: string
  reference: string
  method: string | null
  notes: string | null
}
interface Report {
  summaries: Summary[]
  days: Day[]
  transactions: Transaction[]
  totalCount: number
  page: number
  pageSize: number
  excludedPaymentCount: number
}
const day = (d: Date) =>
  [
    d.getFullYear(),
    String(d.getMonth() + 1).padStart(2, '0'),
    String(d.getDate()).padStart(2, '0'),
  ].join('-')
const now = new Date(),
  from = ref(day(new Date(now.getFullYear(), now.getMonth(), 1))),
  to = ref(day(now))
const currency = ref(''),
  direction = ref(''),
  search = ref(''),
  report = ref<Report | null>(null),
  error = ref(''),
  busy = ref(false)
const pageSize = ref(25),
  applied = ref<{
    fromUtc: string
    toUtc: string
    currency: string
    direction: string
    search: string
  } | null>(null)
const trendCurrency = ref(''),
  selected = ref<Transaction | null>(null),
  tab = ref<'Transactions' | 'Daily movement'>('Transactions')
const pages = computed(() =>
  Math.max(1, Math.ceil((report.value?.totalCount ?? 0) / (report.value?.pageSize ?? 25)))
)
const days = computed(
  () => report.value?.days.filter((d) => d.currency === trendCurrency.value) ?? []
)
const maxDay = computed(() => Math.max(1, ...days.value.map((d) => Math.max(d.received, d.paid))))
const money = (n: number, c: string) =>
  c + ' ' + n.toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 })
async function load(page = 1, apply = false) {
  if (busy.value) return
  busy.value = true
  error.value = ''
  try {
    let filters = applied.value
    if (apply || !filters) {
      const start = new Date(from.value + 'T00:00:00'),
        end = new Date(to.value + 'T00:00:00')
      end.setDate(end.getDate() + 1)
      if (!Number.isFinite(+start) || !Number.isFinite(+end) || end <= start)
        throw new Error('Select a valid date range.')
      filters = {
        fromUtc: start.toISOString(),
        toUtc: end.toISOString(),
        currency: currency.value.trim().toUpperCase(),
        direction: direction.value,
        search: search.value.trim(),
      }
    }
    const q = new URLSearchParams({
      fromUtc: filters.fromUtc,
      toUtc: filters.toUtc,
      page: String(page),
      pageSize: String(pageSize.value),
    })
    if (filters.currency) q.set('currency', filters.currency)
    if (filters.direction) q.set('direction', filters.direction)
    if (filters.search) q.set('search', filters.search)
    const next = await apiFetch<Report>('/api/finance/cash-flow?' + q.toString())
    report.value = next
    applied.value = filters
    selected.value = null
    if (!next.summaries.some((s) => s.currency === trendCurrency.value))
      trendCurrency.value = next.summaries[0]?.currency ?? ''
  } catch (e) {
    error.value = e instanceof Error ? e.message : 'Unable to load cash flow.'
  } finally {
    busy.value = false
  }
}
function clear() {
  currency.value = ''
  direction.value = ''
  search.value = ''
  void load(1, true)
}
onMounted(() => void load(1, true))
</script>
<template>
  <section class="collection-stack cash-page">
    <div class="page-heading catalog-page-heading">
      <div>
        <p class="eyebrow catalog-page-eyebrow">Finance</p>
        <h1>Cash flow</h1>
        <p>Actual recorded customer receipts and supplier payments.</p>
      </div>
    </div>
    <div class="collection-card">
      <div class="collection-filters">
        <label class="form-field"
          ><span>Payment date from</span
          ><input v-model="from" type="date" class="form-control" :disabled="busy"
        /></label>
        <label class="form-field"
          ><span>Through (inclusive)</span
          ><input v-model="to" type="date" class="form-control" :disabled="busy"
        /></label>
        <label class="form-field"
          ><span>Currency code</span
          ><input
            v-model="currency"
            maxlength="3"
            class="form-control"
            placeholder="All currencies"
            :disabled="busy"
        /></label>
        <label class="form-field"
          ><span>Direction</span
          ><select v-model="direction" class="form-select" :disabled="busy">
            <option value="">All movements</option>
            <option value="Receipt">Customer receipts</option>
            <option value="Payment">Outgoing payments (including refunds)</option>
          </select></label
        >
        <label class="form-field"
          ><span>Search</span
          ><input
            v-model="search"
            maxlength="100"
            class="form-control"
            placeholder="Partner, invoice or reference"
            :disabled="busy"
        /></label>
        <div class="collection-actions">
          <CButton color="primary" :disabled="busy" @click="load(1, true)">{{
            busy ? 'Loading…' : 'Apply filters'
          }}</CButton
          ><CButton color="secondary" variant="outline" :disabled="busy" @click="clear"
            >Clear</CButton
          >
        </div>
      </div>
      <small
        >Recorded payment movements only, not a bank balance or complete business cash flow. No
        opening balance, operating expenses, transfers, FX conversion or bank reconciliation. Date
        filters use your local time; daily movement buckets use UTC. Totals reflect applied
        filters.</small
      >
    </div>
    <div v-if="error" class="status-message status-error" role="alert">{{ error }}</div>
    <template v-if="report">
      <div v-if="report.excludedPaymentCount" class="alert alert-warning">
        {{ report.excludedPaymentCount }} payment records excluded because invoice status, amount or
        currency requires reconciliation.
      </div>
      <section v-for="s in report.summaries" :key="s.currency" class="collection-card">
        <h2 class="cash-heading">{{ s.currency }} · Recorded movements</h2>
        <div class="collection-kpis">
          <article>
            <small>Customer receipts</small
            ><strong class="text-success">{{ money(s.received, s.currency) }}</strong
            ><small>{{ s.receiptCount }} receipts</small>
          </article>
          <article>
            <small>Outgoing payments (including refunds)</small><strong>{{ money(s.paid, s.currency) }}</strong
            ><small>{{ s.paymentCount }} payments</small>
          </article>
          <article>
            <small>Net recorded movement</small
            ><strong :class="s.netMovement < 0 ? 'text-danger' : 'text-success'">{{
              money(s.netMovement, s.currency)
            }}</strong>
          </article>
        </div>
      </section>
      <div v-if="!report.totalCount" class="collection-card collection-empty">
        <strong>No matching payment movements</strong>
        <p>Record customer or supplier payments, or change the selected filters.</p>
      </div>
      <template v-else>
        <nav class="collection-actions" aria-label="Cash flow views">
          <CButton
            v-for="t in (['Transactions','Daily movement'] as const)"
            :key="t"
            :color="tab === t ? 'primary' : 'secondary'"
            :variant="tab === t ? undefined : 'outline'"
            @click="tab = t"
            >{{ t }}</CButton
          >
        </nav>
        <section v-if="tab === 'Daily movement'" class="collection-card">
          <label class="form-field"
            ><span>Currency</span
            ><select v-model="trendCurrency" class="form-select">
              <option v-for="s in report.summaries" :key="s.currency">{{ s.currency }}</option>
            </select></label
          >
          <small
            >Daily recorded receipts and payments (UTC). Days without payments are omitted.</small
          >
          <div v-for="d in days" :key="d.dayUtc" class="cash-day">
            <strong>{{ d.dayUtc.slice(0, 10) }}</strong>
            <div>
              <small>Received {{ money(d.received, d.currency) }}</small>
              <div class="cash-track">
                <div class="cash-in" :style="{ width: (d.received / maxDay) * 100 + '%' }"></div>
              </div>
              <small>Paid {{ money(d.paid, d.currency) }}</small>
              <div class="cash-track">
                <div class="cash-out" :style="{ width: (d.paid / maxDay) * 100 + '%' }"></div>
              </div>
            </div>
            <strong>{{ money(d.netMovement, d.currency) }}</strong>
          </div>
        </section>
        <div v-else class="collection-workspace" :class="{ 'show-detail': !!selected }">
          <section class="collection-shell collection-list">
            <div class="collection-desktop table-responsive">
              <table class="collection-table">
                <thead>
                  <tr>
                    <th>Payment / partner</th>
                    <th>Direction</th>
                    <th>Date</th>
                    <th>Amount</th>
                  </tr>
                </thead>
                <tbody>
                  <tr
                    v-for="t in report.transactions"
                    :key="t.direction + t.paymentId"
                    :class="{
                      selected:
                        selected?.paymentId === t.paymentId && selected?.direction === t.direction,
                    }"
                  >
                    <td>
                      <button class="collection-link" @click="selected = t">
                        {{ t.partnerName }}</button
                      ><small>{{ t.reference }}</small>
                    </td>
                    <td>
                      <span
                        :class="
                          'collection-status ' +
                          (t.direction === 'Receipt'
                            ? 'collection-status-paid'
                            : 'collection-status-partial')
                        "
                        >{{ t.direction === 'Receipt' ? 'Received' : 'Paid' }}</span
                      >
                    </td>
                    <td>{{ new Date(t.paidAtUtc).toLocaleDateString() }}</td>
                    <td>
                      {{ t.direction === 'Receipt' ? '+' : '−' }} {{ money(t.amount, t.currency) }}
                    </td>
                  </tr>
                </tbody>
              </table>
            </div>
            <div class="collection-mobile">
              <button
                v-for="t in report.transactions"
                :key="t.direction + t.paymentId"
                class="collection-card collection-order"
                @click="selected = t"
              >
                <div class="collection-row">
                  <strong>{{ t.partnerName }}</strong
                  ><span>{{ t.direction === 'Receipt' ? 'Received' : 'Paid' }}</span>
                </div>
                <small>{{ t.reference }} · {{ new Date(t.paidAtUtc).toLocaleDateString() }}</small
                ><strong>{{ money(t.amount, t.currency) }} ›</strong>
              </button>
            </div>
            <div class="collection-pagination">
              <small
                >{{ report.transactions.length ? (report.page - 1) * report.pageSize + 1 : 0 }}–{{
                  Math.min(report.page * report.pageSize, report.totalCount)
                }}
                of {{ report.totalCount }}</small
              ><label class="collection-row"
                >Rows
                <select
                  v-model.number="pageSize"
                  class="form-select form-select-sm"
                  :disabled="busy"
                  @change="load(1)"
                >
                  <option :value="10">10</option>
                  <option :value="25">25</option>
                  <option :value="50">50</option>
                </select></label
              ><CButton
                size="sm"
                color="secondary"
                variant="outline"
                :disabled="busy || report.page <= 1"
                @click="load(report.page - 1)"
                >Previous</CButton
              ><CButton
                size="sm"
                color="secondary"
                variant="outline"
                :disabled="busy || report.page >= pages"
                @click="load(report.page + 1)"
                >Next</CButton
              >
            </div>
          </section>
          <section class="collection-shell collection-detail">
            <CButton
              class="collection-back"
              color="secondary"
              variant="outline"
              @click="selected = null"
              >← Transactions</CButton
            >
            <template v-if="selected"
              ><div>
                <p class="eyebrow">Payment detail</p>
                <h2>{{ selected.partnerName }}</h2>
              </div>
              <strong
                >{{ selected.direction === 'Receipt' ? 'Received' : 'Paid' }} ·
                {{ money(selected.amount, selected.currency) }}</strong
              >
              <div>
                <small>Invoice</small
                ><strong class="d-block collection-wrap">{{ selected.invoiceNumber }}</strong>
              </div>
              <div>
                <small>Payment date</small
                ><strong class="d-block">{{
                  new Date(selected.paidAtUtc).toLocaleString()
                }}</strong>
              </div>
              <div>
                <small>Method / reference</small
                ><strong class="d-block collection-wrap"
                  >{{ selected.method ?? 'Not recorded' }} · {{ selected.reference }}</strong
                >
              </div>
              <div v-if="selected.notes">
                <small>Notes</small>
                <p>{{ selected.notes }}</p>
              </div></template
            >
            <div v-else class="collection-empty">Select a payment to view its details.</div>
          </section>
        </div>
      </template>
    </template>
  </section>
</template>
<style scoped src="./invoice-collection.css"></style>
<style scoped>
.cash-heading {
  font-size: 1rem;
  margin: 0;
}
.cash-day {
  display: grid;
  grid-template-columns: minmax(100px, 1fr) minmax(0, 3fr) minmax(100px, 1fr);
  gap: 0.75rem;
  align-items: center;
  padding: 0.6rem 0;
  border-top: 1px solid var(--cui-border-color, #dfe7ee);
  font-size: 0.83rem;
}
.cash-track {
  height: 9px;
  background: var(--cui-tertiary-bg, #f3f5f7);
  border-radius: 4px;
  overflow: hidden;
  margin-bottom: 0.35rem;
}
.cash-in,
.cash-out {
  height: 100%;
}
.cash-in {
  background: var(--cui-success, #198754);
}
.cash-out {
  background: var(--cui-info, #0dcaf0);
}
.cash-page .collection-mobile {
  padding-top: 0.75rem;
}
@media (max-width: 575px) {
  .cash-day {
    grid-template-columns: minmax(0, 1fr);
  }
}
</style>
