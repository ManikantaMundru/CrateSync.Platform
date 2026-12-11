<script setup lang="ts">
import { computed } from 'vue'
import DashboardWidget from './DashboardWidget.vue'
import DashboardBarTable from './DashboardBarTable.vue'
import { formatDashboardMoney, type FinanceDashboardData } from '@/services/dashboard'

const props = defineProps<{
  data: FinanceDashboardData
  report: string
  currency: string
  tenantId: string
}>()

const profit = computed(() => props.data.profitability.find(row => row.currency === props.currency))
const cash = computed(() => props.data.cashFlow.find(row => row.currency === props.currency))
const payable = computed(() => props.data.payables.find(row => row.currency === props.currency))
const format = (value: number) => formatDashboardMoney(value, props.currency)
const dimension = computed(() => props.report.replace(/^finance-(profit|revenue)-/, ''))
const isRevenue = computed(() => props.report.startsWith('finance-revenue-'))
const breakdown = computed(() => props.data.breakdowns
  .filter(row => row.dimension === dimension.value && row.summary.currency === props.currency)
  .sort((a, b) => Math.abs(b.summary.netRevenue) - Math.abs(a.summary.netRevenue)))
const breakdownRows = computed(() => breakdown.value
  .filter(row => isRevenue.value || row.summary.grossProfit !== null)
  .map(row => ({ label: (row.dimension === 'shipment' ? props.data.details?.shipmentNames.find(item => item.id === row.key)?.name ?? row.name : row.name) + (row.key !== row.name && row.dimension !== 'shipment' ? ' · ' + row.key.slice(0, 8) : ''),
    value: isRevenue.value ? row.summary.netRevenue : row.summary.grossProfit ?? 0 })))
const omitted = computed(() => breakdown.value.filter(row => row.summary.grossProfit === null).length)
const suppliers = computed(() => props.data.suppliers.filter(row => row.currency === props.currency)
  .map(row => ({ label: props.data.details?.supplierNames.find(item => item.id === row.supplierId)?.name ?? row.supplierId, value: row.outstanding })).sort((a, b) => b.value - a.value))
</script>

<template>
  <div v-if="!currency" class="small text-body-secondary">No financial activity in this scope.</div>
  <DashboardWidget v-else-if="report === 'finance-profitability'" title="Profitability"
    description="Fulfilled sales in the selected period, after line credits. Costs use original shipment costing.">
    <template v-if="profit">
      <div class="d-flex flex-wrap gap-3">
        <div><small class="text-body-secondary">Net revenue</small><strong class="d-block fs-5">{{ format(profit.netRevenue) }}</strong></div>
        <div><small class="text-body-secondary">Gross profit</small><strong class="d-block fs-5">{{ profit.grossProfit === null ? 'Incomplete' : format(profit.grossProfit) }}</strong></div>
        <div><small class="text-body-secondary">Gross margin</small><strong class="d-block fs-5">{{ profit.marginPercent === null ? '—' : profit.marginPercent.toFixed(2) + '%' }}</strong></div>
      </div>
      <div v-if="profit.uncostedLines || profit.unreconciledLines" class="alert alert-warning small mb-0">
        {{ profit.uncostedLines }} lines without valid costs; {{ profit.unreconciledLines }} unreconciled lines.
        Full profit and margin are withheld. These counts can overlap.
      </div>
      <DashboardBarTable :rows="[
        { label: 'Revenue on costed lines', value: profit.costedRevenue },
        { label: 'Known cost of goods', value: profit.knownCostOfGoods },
        { label: 'Known gross profit', value: profit.knownGrossProfit },
      ]" :format="format" />
    </template>
    <p v-else class="small text-body-secondary">No fulfilled sales in this currency and period.</p>
  </DashboardWidget>
  <DashboardWidget v-else-if="report === 'finance-revenue'" title="Net revenue"
    description="Fulfilled sales less line credits, excluding void invoices; not cash receipts.">
    <template v-if="profit">
      <strong class="fs-4">{{ format(profit.netRevenue) }}</strong>
      <DashboardBarTable :rows="[
        { label: 'Revenue with known costs', value: profit.costedRevenue },
        { label: 'Revenue without known costs', value: profit.netRevenue - profit.costedRevenue },
      ]" :format="format" />
      <small v-if="profit.unreconciledLines" class="text-warning">{{ profit.unreconciledLines }} lines require invoice reconciliation.</small>
    </template>
    <p v-else class="small text-body-secondary">No revenue in this period.</p>
  </DashboardWidget>
  <DashboardWidget v-else-if="report === 'finance-profit-collection'" title="Profit by collection status"
    description="Known gross profit classified by current invoice settlement. Only fully paid invoices count as collected profit.">
    <DashboardBarTable v-if="profit" :rows="[
      { label: 'Collected profit', value: profit.collectedGrossProfit },
      { label: 'Pending collection profit', value: profit.pendingCollectionProfit },
      { label: 'Unclassified profit', value: profit.unclassifiedProfit },
    ]" :format="format" />
    <p v-else class="small text-body-secondary">No costed sales.</p>
    <small v-if="profit && profit.grossProfit === null" class="text-warning">Partial results only; full profit is incomplete.</small>
  </DashboardWidget>
  <DashboardWidget v-else-if="report.startsWith('finance-profit-') || report.startsWith('finance-revenue-')"
    :title="(isRevenue ? 'Revenue' : 'Gross profit') + ' by ' + dimension"
    description="Selected currency and fulfilment period. Shipment groups use the original container or tracking reference.">
    <DashboardBarTable :rows="breakdownRows" :format="format" />
    <small v-if="!isRevenue && omitted" class="text-warning">{{ omitted }} groups withheld because costs or reconciliation are incomplete.</small>
  </DashboardWidget>
  <DashboardWidget v-else-if="report === 'finance-cash'" title="Cash movement"
    description="Tenant-wide recorded receipts and outgoing payments, including refunds. Not a bank balance.">
    <template v-if="cash">
      <strong class="fs-4">{{ format(cash.netMovement) }}</strong>
      <DashboardBarTable :rows="[
        { label: 'Incoming receipts', value: cash.received },
        { label: 'Outgoing payments', value: cash.paid },
      ]" :format="format" />
    </template>
    <p v-else class="small text-body-secondary">No cash movements in this currency and period.</p>
    <small v-if="data.excludedCashPayments" class="text-warning">{{ data.excludedCashPayments }} payments excluded by existing Finance reconciliation rules.</small>
  </DashboardWidget>
  <DashboardWidget v-else-if="report === 'finance-payables'" title="Supplier payables"
    description="Current tenant-wide outstanding supplier invoices; not restricted to the reporting period.">
    <strong class="fs-4">{{ format(payable?.outstanding ?? 0) }}</strong>
    <small>{{ payable?.invoiceCount ?? 0 }} outstanding invoices</small>
    <RouterLink :to="{ name: 'finance', params: { tenantId } }">Open Finance</RouterLink>
  </DashboardWidget>
  <DashboardWidget v-else-if="report === 'finance-suppliers'" title="Outstanding by supplier"
    description="Current tenant-wide balances grouped by supplier.">
    <DashboardBarTable :rows="suppliers" :format="format" />
    <RouterLink :to="{ name: 'finance', params: { tenantId } }">Review suppliers in Finance</RouterLink>
  </DashboardWidget>
</template>
