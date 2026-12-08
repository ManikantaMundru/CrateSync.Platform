<script setup lang="ts">
import { onBeforeUnmount, ref, watch } from 'vue'
import { CButton } from '@coreui/vue'
import InvoiceActions from '@/components/InvoiceActions.vue'
import RecordPaymentModal from '@/components/payments/RecordPaymentModal.vue'
import PaymentHistory from '@/components/payments/PaymentHistory.vue'
import PaymentSummary from '@/components/payments/PaymentSummary.vue'
import type { CustomerPayment } from '@/services/customerPayments'
import { apiFetch, apiResponse } from '@/services/api'
import { useAuthStore } from '@/stores/auth'

const props = defineProps<{ orderId: string; orderStatus: string }>()
const auth = useAuthStore()
interface Invoice {
  invoiceId: string
  salesOrderId: string
  invoiceNumber: string
  currency: string
  status: string
  totalAmount: number
  amountPaid: number
  creditedAmount: number
  outstandingAmount: number
  invoiceDateUtc: string
  dueAtUtc: string | null
}

const invoice = ref<Invoice | null>(null)
const payments = ref<CustomerPayment[]>([])
const paymentError = ref('')
const busy = ref(false)
const error = ref('')
let version = 0

async function load() {
  const request = ++version
  invoice.value = null
  payments.value = []
  paymentError.value = ''
  error.value = ''
  busy.value = false
  if (props.orderStatus !== 'Fulfilled')
    return

  busy.value = true
  try {
    const response = await apiResponse('/api/sales-orders/' + props.orderId + '/invoice', undefined, true)
    if (request !== version)
      return
    if (response.status === 404)
      return
    const result = await response.json() as Invoice
    if (request === version && result.salesOrderId === props.orderId) {
      invoice.value = result
      try {
        const history = await apiFetch<CustomerPayment[]>('/api/sales-orders/' + props.orderId + '/invoice/payments')
        if (request === version)
          payments.value = history
      } catch (exception) {
        if (request === version)
          paymentError.value = exception instanceof Error ? exception.message : 'Unable to load payment history.'
      }
    }
  } catch (exception) {
    if (request === version)
      error.value = exception instanceof Error ? exception.message : 'Unable to load invoice.'
  } finally {
    if (request === version)
      busy.value = false
  }
}

function money(value: number, currency: string) {
  return currency + ' ' + value.toLocaleString(undefined, {
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  })
}

function date(value: string | null) {
  return value ? new Date(value).toLocaleDateString() : 'Not specified'
}

watch(
  () => [props.orderId, props.orderStatus, auth.me?.currentTenant?.tenantId],
  load,
  { immediate: true }
)
onBeforeUnmount(() => { version++ })
</script>

<template>
  <section class="d-flex flex-column gap-3">
    <div class="d-flex justify-content-between align-items-center flex-wrap gap-2">
      <h3 class="mb-0">Customer invoice</h3>
      <CButton v-if="orderStatus === 'Fulfilled'" color="secondary" variant="outline" size="sm" :disabled="busy" @click="load">
        Refresh
      </CButton>
    </div>
    <p v-if="orderStatus !== 'Fulfilled'">The invoice becomes available after order fulfilment.</p>
    <p v-else-if="busy" role="status">Loading invoice…</p>
    <p v-else-if="error" class="text-danger" role="alert">{{ error }}</p>
    <p v-else-if="!invoice" role="status">
      The invoice is not available yet. Refresh to check again. Contact Finance if it remains unavailable.
    </p>
    <template v-else>
      <div class="border rounded p-3">
        <div class="d-flex justify-content-between flex-wrap gap-2">
          <strong>{{ invoice.invoiceNumber }}</strong>
          <span>{{ invoice.status === 'Pending' ? 'Unpaid' : invoice.status === 'Partial' ? 'Partially paid' : invoice.status }}</span>
        </div>
        <div class="row g-3 mt-1">
          <div class="col-6">
            <small>Issued</small>
            <strong class="d-block">{{ date(invoice.invoiceDateUtc) }}</strong>
          </div>
          <div class="col-6">
            <small>Due date</small>
            <strong class="d-block">{{ date(invoice.dueAtUtc) }}</strong>
          </div>
          <div class="col-6">
            <small>Credits issued</small>
            <strong class="d-block">{{ money(invoice.creditedAmount, invoice.currency) }}</strong>
          </div>
        </div>
      </div>
      <PaymentSummary :total="invoice.totalAmount" :paid="invoice.amountPaid"
        :outstanding="invoice.outstandingAmount" :currency="invoice.currency"
        :voided="invoice.status === 'Void'" />
      <RecordPaymentModal
        v-if="!paymentError && ['Pending', 'Partial'].includes(invoice.status) && invoice.outstandingAmount > 0"
        :key="invoice.invoiceId"
        :payment-path="'/api/sales-orders/' + orderId + '/invoice/payments'"
        :invoice-number="invoice.invoiceNumber"
        :currency="invoice.currency"
        :outstanding="invoice.outstandingAmount"
        :disabled="busy"
        @recorded="load"
      />
      <p v-if="paymentError" class="text-danger" role="alert">{{ paymentError }}</p>
      <PaymentHistory v-else :payments="payments" :currency="invoice.currency" />
      <InvoiceActions :pdf-path="'/api/sales-orders/' + orderId + '/invoice/pdf'" :invoice-number="invoice.invoiceNumber" />
    </template>
  </section>
</template>
