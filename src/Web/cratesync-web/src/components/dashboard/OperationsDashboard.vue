<script setup lang="ts">
import { computed, ref } from 'vue'
import DashboardWidget from './DashboardWidget.vue'
import DashboardBarTable from './DashboardBarTable.vue'
import DashboardTrend from './DashboardTrend.vue'
import type { DashboardOperations, DashboardPerformanceRow } from '@/services/dashboard'
import { formatDashboardMoney } from '@/services/dashboard'

const props = defineProps<{
  data: DashboardOperations
  currency: string
  from: string
  to: string
  tenantId: string
  timeZone: string
  report: string
}>()
const ranking = ref<'grossSales' | 'packages' | 'orders'>('grossSales')
const currencyRows = (rows: DashboardPerformanceRow[]) =>
  rows.filter(row => row.currency === props.currency)
const format = (amount: number) => formatDashboardMoney(amount, props.currency)
const rankFormat = (amount: number) => ranking.value === 'grossSales' ? format(amount) : amount.toLocaleString()
const rankRows = (rows: DashboardPerformanceRow[]) =>
  currencyRows(rows).map(row => ({ label: row.name + ' · ' + row.id.slice(0, 8), value: row[ranking.value] }))
    .sort((a, b) => b.value - a.value)
const trend = computed(() => {
  const points = new Map(props.data.trend.filter(row => row.currency === props.currency).map(row => [row.day, row]))
  const result: { label: string; grossSales: number; netCollections: number }[] = []
  const day = new Date(props.from + 'T00:00:00Z')
  const end = new Date(props.to + 'T00:00:00Z')
  while (day <= end && result.length < 366) {
    const label = day.toISOString().slice(0, 10)
    const point = points.get(label)
    result.push({ label, grossSales: point?.grossSales ?? 0, netCollections: point?.netCollections ?? 0 })
    day.setUTCDate(day.getUTCDate() + 1)
  }
  return result
})
const statuses: Record<number, string> = {
  1: 'Draft', 2: 'Shipped', 3: 'Arrived', 4: 'Receiving', 5: 'Partially received',
  6: 'Received', 7: 'Cancelled', 8: 'Received with discrepancies',
}
const shipmentRows = computed(() => props.data.shipments.map(row => ({
  label: statuses[row.status] ?? 'Unknown status ' + row.status,
  value: row.count,
})))
function date(value: string) {
  try {
    return new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short', timeZone: props.timeZone }).format(new Date(value))
  } catch {
    return new Date(value).toISOString()
  }
}
</script>

<template>
  <section class="d-flex flex-column gap-2">
    <div v-if="currency && report !== 'logistics'" class="row g-2">
      <div v-if="report === 'trend'" class="col-12">
        <DashboardWidget title="Sales and collections trend" description="Daily fulfilled sales before credits and net cash collections by transaction date.">
          <DashboardTrend :rows="trend" :format="format" />
        </DashboardWidget>
      </div>
      <div v-if="report === 'warehouse-sales'" class="col-12">
        <DashboardWidget title="Sales by warehouse" description="Gross sales in the selected currency and period.">
          <DashboardBarTable :rows="currencyRows(data.warehouses).map(row => ({ label: row.name + ' · ' + row.id.slice(0, 8), value: row.grossSales }))" :format="format" />
        </DashboardWidget>
      </div>
      <div v-if="report === 'warehouse-collections'" class="col-12">
        <DashboardWidget title="Collections by warehouse" description="Receipts less completed refunds, attributed to original sale warehouse.">
          <DashboardBarTable :rows="currencyRows(data.warehouses).map(row => ({ label: row.name + ' · ' + row.id.slice(0, 8), value: row.netCollections }))" :format="format" />
        </DashboardWidget>
      </div>
      <div v-if="report === 'products' || report === 'customers'" class="col-12">
        <label :for="'operations-ranking-' + report" class="form-label">Rank top-ten sales results by</label>
        <select  :id="'operations-ranking-' + report" v-model="ranking" class="form-select w-auto">
          <option value="grossSales">Gross sales</option>
          <option value="packages">Packages sold</option>
          <option value="orders">Orders</option>
        </select>
        <small class="text-body-secondary">Top ten are selected by gross sales before changing display metric.</small>
      </div>
      <div v-if="report === 'products'" class="col-12">
        <DashboardWidget title="Top-selling products" description="Top ten by gross sales.">
          <DashboardBarTable :rows="rankRows(data.products)" :format="rankFormat" />
        </DashboardWidget>
      </div>
      <div v-if="report === 'customers'" class="col-12">
        <DashboardWidget title="Top customers" description="Top ten by gross sales.">
          <DashboardBarTable :rows="rankRows(data.customers)" :format="rankFormat" />
        </DashboardWidget>
      </div>
    </div>
    <p v-else-if="report !== 'logistics'" class="text-body-secondary">No monetary activity in the selected scope.</p>

    <template v-if="report === 'logistics' && data.includesTenantLogistics">
      <div class="row g-3">
        <div class="col-12">
          <DashboardWidget title="Shipment pipeline" description="Tenant-wide current shipment statuses, independent of sales date filter.">
            <DashboardBarTable :rows="shipmentRows" />
            <RouterLink :to="{ name: 'inbound-shipments', params: { tenantId } }">Open inbound shipments</RouterLink>
          </DashboardWidget>
        </div>
        <div class="col-12">
          <DashboardWidget title="Expected arrivals" description="Up to ten shipped containers ordered by expected arrival.">
            <p v-if="!data.arrivals.length" class="text-body-secondary">No shipments in transit.</p>
            <article v-for="arrival in data.arrivals" :key="arrival.id" class="border rounded p-2">
              <strong>{{ arrival.containerNumber ?? arrival.trackingNumber }}</strong>
              <div class="small">{{ arrival.originCountry }} · {{ date(arrival.expectedArrivalAtUtc) }}</div>
              <span v-if="arrival.overdue" class="text-danger small">Expected arrival passed</span>
            </article>
          </DashboardWidget>
        </div>
      </div>
      <DashboardWidget title="Operational exceptions" description="Current tenant-wide shipment exceptions.">
        <div class="d-flex justify-content-between"><span>Overdue arrivals</span><strong>{{ data.overdueArrivals }}</strong></div>
        <div class="d-flex justify-content-between"><span>Received with discrepancies</span><strong>{{ data.shipmentsWithDiscrepancies }}</strong></div>
        <RouterLink :to="{ name: 'inbound-shipments', params: { tenantId } }">Review shipments</RouterLink>
      </DashboardWidget>
    </template>
    <p v-else-if="report === 'logistics'" class="small text-body-secondary">Select all warehouses to view tenant-wide shipment information.</p>
  </section>
</template>
