<script setup lang="ts">
import { computed } from 'vue'
import DashboardWidget from './DashboardWidget.vue'
import DashboardBarTable from './DashboardBarTable.vue'
import { formatDashboardMoney, type FinanceDashboardData } from '@/services/dashboard'

const props = defineProps<{ data: FinanceDashboardData; report: string; currency: string; tenantId: string }>()
const format = (value: number) => formatDashboardMoney(value, props.currency)
const details = computed(() => props.data.details)
const customers = computed(() => details.value?.customers.filter(row => row.currency === props.currency) ?? [])
const isSupplier = computed(() => props.report === 'finance-supplier-invoices')
const invoices = computed(() => (isSupplier.value ? details.value?.supplierInvoices : details.value?.customerInvoices)
  ?.filter(row => row.currency === props.currency) ?? [])
const rows = computed(() => {
  if (props.report === 'finance-receivable-age' || props.report === 'finance-payable-age') {
    const source = props.report === 'finance-receivable-age' ? details.value?.receivableAgeing : details.value?.payableInvoiceAge
    return (source ?? []).filter(row => row.currency === props.currency).map(row => ({ label: row.bucket, value: row.amount }))
  }
  if (props.report === 'finance-customer-balances' || props.report === 'finance-refund-customers') {
    return customers.value.map(row => ({
      label: row.name + ' · ' + row.id.slice(0, 8),
      value: props.report === 'finance-refund-customers' ? row.refundLiability : row.outstanding,
    })).filter(row => row.value > 0).sort((a, b) => b.value - a.value)
  }
  if (props.report === 'finance-refunds') {
    return [{ label: 'Current refund liability', value: customers.value.reduce((sum, row) => sum + row.refundLiability, 0) }]
  }
  const totals = new Map<string, number>()
  for (const row of props.data.cashBreakdowns ?? []) {
    if (row.currency !== props.currency) continue
    const label = props.report === 'finance-cash-methods' ? row.category + ' · ' + row.method : row.category
    totals.set(label, (totals.get(label) ?? 0) + row.amount)
  }
  return [...totals].map(([label, value]) => ({ label, value }))
})
const titles: Record<string, string> = {
  'finance-receivable-age': 'Receivables ageing',
  'finance-payable-age': 'Supplier invoice age',
  'finance-customer-balances': 'Outstanding by customer',
  'finance-refund-customers': 'Refund liability by customer',
  'finance-refunds': 'Customer refund liability',
  'finance-cash-categories': 'Cash movement by category',
  'finance-cash-methods': 'Cash movement by method',
  'finance-customer-invoices': 'Customer invoices to follow up',
  'finance-supplier-invoices': 'Oldest outstanding supplier invoices',
}
const descriptions: Record<string, string> = {
  'finance-receivable-age': 'Current outstanding balances by due date; missing due dates are separate.',
  'finance-payable-age': 'Age since invoice date, not overdue status. Supplier due dates are not currently recorded.',
  'finance-cash-categories': 'Recorded receipts, supplier payments and completed refunds in the selected period.',
  'finance-cash-methods': 'Gross movements grouped by category and recorded method; not a net cash balance.',
  'finance-refunds': 'Current amount owed back to customers, not refunds already paid.',
  'finance-refund-customers': 'Current liability from over-settled customer invoices.',
}
function date(value: string | null) {
  return value ? new Date(value).toISOString().slice(0, 10) : 'Not recorded'
}
</script>

<template>
  <DashboardWidget :title="titles[report] ?? 'Financial detail'"
    :description="descriptions[report] ?? 'Current outstanding balances in the selected scope.'">
    <p v-if="!currency" class="text-body-secondary small">No activity in this currency.</p>
    <template v-else-if="report === 'finance-customer-invoices' || isSupplier">
      <p v-if="!invoices.length" class="text-body-secondary small">No outstanding invoices.</p>
      <div v-else class="table-responsive">
        <table class="table table-sm align-middle">
          <thead><tr><th>Partner / invoice</th><th>{{ isSupplier ? 'Invoice date' : 'Due date' }}</th><th class="text-end">Outstanding</th></tr></thead>
          <tbody>
            <tr v-for="invoice in invoices" :key="invoice.id">
              <td>{{ invoice.partnerName }}<small class="d-block text-body-secondary">{{ invoice.invoiceNumber }}</small></td>
              <td>{{ date(isSupplier ? invoice.invoiceDateUtc : invoice.dueAtUtc) }}</td>
              <td class="text-end">{{ format(invoice.outstanding) }}</td>
            </tr>
          </tbody>
        </table>
      </div>
      <small class="text-body-secondary">Up to 25 invoices per currency.</small>
    </template>
    <DashboardBarTable v-else :rows="rows" :format="format" />
    <RouterLink :to="{ name: 'finance', params: { tenantId } }">Open Finance</RouterLink>
  </DashboardWidget>
</template>
