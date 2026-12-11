<script setup lang="ts">
import { computed } from 'vue'
import DashboardWidget from './DashboardWidget.vue'
import DashboardMetricCard from './DashboardMetricCard.vue'
import { formatDashboardMoney, type DashboardOverview, type DashboardOperations, type FinanceDashboardData } from '@/services/dashboard'

const props = defineProps<{
  overview: DashboardOverview
  operations: DashboardOperations | null
  finance: FinanceDashboardData | null
  currency: string
}>()
const emit = defineEmits<{ report: [value: string] }>()
const money = computed(() => props.overview.currencies.find(row => row.currency === props.currency))
const profit = computed(() => props.finance?.profitability.find(row => row.currency === props.currency))
const cash = computed(() => props.finance?.cashFlow.find(row => row.currency === props.currency))
const payable = computed(() => props.finance?.payables.find(row => row.currency === props.currency))
const format = (amount: number | undefined) => amount === undefined || !props.currency ? '—' : formatDashboardMoney(amount, props.currency)
</script>

<template>
  <DashboardWidget title="Executive overview" description="Operational and financial performance in the selected scope.">
    <div class="row g-2">
      <div class="col-6">
        <DashboardMetricCard interactive label="Net revenue" :value="format(profit?.netRevenue)" @activate="emit('report', 'finance-revenue')" />
      </div>
      <div class="col-6">
        <DashboardMetricCard interactive label="Gross profit"
          :value="profit?.grossProfit === null ? 'Incomplete' : format(profit?.grossProfit)" @activate="emit('report', 'finance-profitability')" />
      </div>
      <div class="col-6">
        <DashboardMetricCard interactive label="Net collections" :value="format(money?.netCollections)" @activate="emit('report', 'collections')" />
      </div>
      <div class="col-6">
        <DashboardMetricCard interactive label="Outstanding receivables" :value="format(money?.outstanding)" @activate="emit('report', 'receivables')" />
      </div>
      <div v-if="finance?.includesTenantWideFinance" class="col-6">
        <DashboardMetricCard interactive label="Net cash movement" :value="format(cash?.netMovement)" @activate="emit('report', 'finance-cash')" />
      </div>
      <div v-if="finance?.includesTenantWideFinance" class="col-6">
        <DashboardMetricCard interactive label="Supplier payables" :value="format(payable?.outstanding)" @activate="emit('report', 'finance-payables')" />
      </div>
      <div class="col-6">
        <DashboardMetricCard interactive label="Available packages" :value="overview.stock.available.toLocaleString()" @activate="emit('report', 'inventory')" />
      </div>
      <div class="col-6">
        <DashboardMetricCard interactive label="Awaiting dispatch" :value="overview.orders.awaitingDispatch" @activate="emit('report', 'orders')" />
      </div>
    </div>
    <div v-if="operations?.includesTenantLogistics" class="small text-body-secondary">
      {{ operations.overdueArrivals }} overdue arrivals · {{ operations.shipmentsWithDiscrepancies }} shipments with discrepancies
    </div>
    <p v-if="profit && profit.grossProfit === null" class="small text-warning mb-0">Profit and margin are incomplete; review missing costs and reconciliation.</p>
  </DashboardWidget>
</template>
