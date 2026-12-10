<script setup lang="ts">
import { computed } from 'vue'
import DashboardWidget from './DashboardWidget.vue'
import DashboardMetricCard from './DashboardMetricCard.vue'
import DashboardBarTable from './DashboardBarTable.vue'
import DashboardDonutTable from './DashboardDonutTable.vue'
import { formatDashboardMoney, type WarehouseDashboardData } from '@/services/dashboard'

const props = defineProps<{
  data: WarehouseDashboardData
  currency: string
  tenantId: string
  timeZone: string
  report: string
}>()
const format = (value: number) => formatDashboardMoney(value, props.currency)
const methodRows = computed(() => props.data.paymentMethods.filter(row => row.currency === props.currency)
  .map(row => ({ label: row.method, value: row.amount })))
const cash = computed(() => methodRows.value.filter(row => row.label === 'Cash').reduce((sum, row) => sum + row.value, 0))
const ageing = computed(() => props.data.stockAge.map(row => ({ label: row.bucket, value: row.packages })))
const oldStock = computed(() => props.data.stockAge.find(row => row.bucket === 'Over 30 days')?.packages ?? 0)
const deliveries = computed(() => props.data.deliveryCounts.map(row => ({ label: status(row.status), value: row.count })))
const waiting = computed(() => props.data.deliveryCounts.find(row => row.status === 5)?.count ?? 0)
const invoices = computed(() => props.data.outstandingInvoices.filter(row => row.currency === props.currency))
function status(value: number) {
  return ({ 1: 'Planned', 2: 'In transit', 3: 'Received', 4: 'Cancelled', 5: 'Delivered to warehouse' } as Record<number, string>)[value] ?? 'Unknown'
}
function age(value: string | null) {
  if (!value) return 'Unknown'
  const days = (Date.parse(props.data.asOfUtc) - Date.parse(value)) / 86_400_000
  return !Number.isFinite(days) || days < 0 ? 'Unknown' : Math.ceil(days) + ' days'
}
function date(value: string | null) {
  if (!value) return 'Not specified'
  try {
    return new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeZone: props.timeZone }).format(new Date(value))
  } catch {
    return new Date(value).toISOString().slice(0, 10)
  }
}
function overdue(value: string | null) {
  return value !== null && Date.parse(value) < Date.parse(props.data.asOfUtc)
}
</script>

<template>
  <section class="d-flex flex-column gap-2">
    <div>
      <h2 class="h4 mb-1">Warehouse operations</h2>
      <p class="small text-body-secondary mb-0">Only warehouses you administer. Stock, deliveries and outstanding invoices are current snapshots.</p>
    </div>
    <div v-if="report === 'warehouse-summary'" class="row g-2">
      <div v-if="currency" class="col-12 col-sm-6">
        <DashboardMetricCard label="Cash receipts" :value="format(cash)"
          description="Selected period; not physical cash on hand" />
      </div>
      <div class="col-12 col-sm-6">
        <DashboardMetricCard label="Available stock over 30 days" :value="oldStock.toLocaleString()"
          description="Packages requiring inspection" />
      </div>
      <div class="col-12 col-sm-6">
        <DashboardMetricCard label="Delivered awaiting receipt" :value="waiting" description="Current warehouse deliveries" />
      </div>
    </div>
    <div v-if="report === 'payment-methods' || report === 'stock-age'" class="row g-2">
      <div v-if="currency && report === 'payment-methods'" class="col-12">
        <DashboardWidget title="Collections by payment method" description="Gross receipts in the selected period, attributed to the original sale warehouse.">
          <DashboardDonutTable :rows="methodRows" :format="format" />
          <RouterLink :to="{ name: 'sales', params: { tenantId } }">Open sales to record payments</RouterLink>
        </DashboardWidget>
      </div>
      <div v-if="report === 'stock-age'" class="col-12">
        <DashboardWidget title="Available stock ageing" description="Age since original receipt; transfers do not restart the clock.">
          <DashboardBarTable :rows="ageing" />
          <small class="text-body-secondary">Age is an inspection indicator, not proof of spoilage.</small>
          <RouterLink :to="{ name: 'inventory', params: { tenantId } }">Open inventory</RouterLink>
        </DashboardWidget>
      </div>
    </div>
    <DashboardWidget v-if="report === 'old-stock'" title="Stock requiring attention" description="Up to 20 oldest available batches over 30 days old or with unknown receipt dates.">
      <p v-if="!data.ageingBatches.length" class="text-body-secondary">No batches meet the attention threshold.</p>
      <div v-else class="table-responsive">
        <table class="table table-sm align-middle">
          <thead><tr><th>Product / batch</th><th>Warehouse</th><th>Origin</th><th class="text-end">Available</th><th>Age</th></tr></thead>
          <tbody>
            <tr v-for="batch in data.ageingBatches" :key="batch.id">
              <td>{{ batch.productName }} · {{ batch.varietyName }}<small class="d-block text-body-secondary">{{ batch.batchCode ?? 'No batch code' }}</small></td>
              <td>{{ batch.warehouseName }}</td><td>{{ batch.originCountry }}</td>
              <td class="text-end">{{ batch.available.toLocaleString() }}</td><td>{{ age(batch.originalReceivedAtUtc) }}</td>
            </tr>
          </tbody>
        </table>
      </div>
    </DashboardWidget>
    <DashboardWidget v-if="currency && report === 'outstanding-invoices'" title="Customer collections to follow up" description="Up to 20 outstanding invoices per currency, overdue invoices first.">
      <p v-if="!invoices.length" class="text-body-secondary">No outstanding invoices in this currency.</p>
      <div v-else class="table-responsive">
        <table class="table table-sm align-middle">
          <thead><tr><th>Customer / invoice</th><th>Due date</th><th class="text-end">Outstanding</th></tr></thead>
          <tbody>
            <tr v-for="invoice in invoices" :key="invoice.invoiceId">
              <td>{{ invoice.customerName }}<small class="d-block text-body-secondary">{{ invoice.invoiceNumber }}</small></td>
              <td :class="{ 'text-danger': overdue(invoice.dueAtUtc) }">{{ date(invoice.dueAtUtc) }}</td>
              <td class="text-end">{{ format(invoice.outstanding) }}</td>
            </tr>
          </tbody>
        </table>
      </div>
      <RouterLink :to="{ name: 'sales', params: { tenantId } }">Open sales and customer invoices</RouterLink>
    </DashboardWidget>
    <div v-if="report === 'deliveries'" class="row g-2">
      <div class="col-12">
        <DashboardWidget title="Warehouse delivery pipeline" description="Delivery-level statuses, not whole-container statuses.">
          <DashboardBarTable :rows="deliveries" />
        </DashboardWidget>
      </div>
      <div class="col-12">
        <DashboardWidget title="Incoming deliveries" description="Up to 20 planned, in-transit or delivered allocations awaiting receipt.">
          <p v-if="!data.deliveries.length" class="text-body-secondary">No pending deliveries.</p>
          <article v-for="delivery in data.deliveries" :key="delivery.id" class="border rounded p-2">
            <strong>{{ delivery.containerNumber ?? delivery.trackingNumber }}</strong>
            <div class="small">{{ delivery.warehouseName }} · {{ delivery.allocatedPackages.toLocaleString() }} allocated packages</div>
            <div class="small" :class="{ 'text-warning': delivery.status === 5 }">{{ status(delivery.status) }}</div>
          </article>
          <RouterLink :to="{ name: 'inbound-shipments', params: { tenantId } }">Open inbound deliveries</RouterLink>
        </DashboardWidget>
      </div>
    </div>
    <DashboardWidget v-if="report === 'warehouse-summary'" title="Quick actions">
      <div class="d-flex flex-wrap gap-2">
        <RouterLink class="btn btn-outline-primary" :to="{ name: 'sales', params: { tenantId } }">Sales / record payment</RouterLink>
        <RouterLink class="btn btn-outline-primary" :to="{ name: 'inventory', params: { tenantId } }">Inventory / transfers</RouterLink>
        <RouterLink class="btn btn-outline-primary" :to="{ name: 'inbound-shipments', params: { tenantId } }">Receive deliveries</RouterLink>
      </div>
    </DashboardWidget>
  </section>
</template>
