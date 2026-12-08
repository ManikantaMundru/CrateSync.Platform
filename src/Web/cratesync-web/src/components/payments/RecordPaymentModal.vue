<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { CButton, CModal, CModalHeader, CModalTitle, CModalBody, CModalFooter } from '@coreui/vue'
import { recordCustomerPayment } from '@/services/customerPayments'
import { useAuthStore } from '@/stores/auth'

const props = defineProps<{
  paymentPath: string
  invoiceNumber: string
  currency: string
  outstanding: number
  disabled?: boolean
}>()
const emit = defineEmits<{ recorded: [] }>()
const auth = useAuthStore()
const open = ref(false)
const busy = ref(false)
const error = ref('')
const amount = ref<number | string>('')
const method = ref('BankTransfer')
const reference = ref('')
const notes = ref('')
const paidAt = ref('')
let version = 0

const valid = computed(() => {
  const value = Number(amount.value)
  return Number.isFinite(value) && value > 0 && value <= props.outstanding &&
    Math.abs(value * 100 - Math.round(value * 100)) < 0.000001 &&
    !!reference.value.trim() && reference.value.trim().length <= 100 &&
    notes.value.length <= 500 && !!method.value
})

watch(() => [props.paymentPath, auth.me?.currentTenant?.tenantId], () => {
  version++
  open.value = false
  busy.value = false
  error.value = ''
}, { flush: 'sync' })
onBeforeUnmount(() => { version++ })

function show() {
  if (props.disabled || busy.value || props.outstanding <= 0)
    return
  amount.value = props.outstanding
  method.value = 'BankTransfer'
  reference.value = ''
  notes.value = ''
  paidAt.value = ''
  error.value = ''
  open.value = true
}

function close() {
  if (!busy.value)
    open.value = false
}

async function submit() {
  if (!open.value || busy.value || props.disabled || !valid.value)
    return

  const request = ++version
  const path = props.paymentPath
  busy.value = true
  error.value = ''
  try {
    await recordCustomerPayment(path, {
      amount: Number(amount.value),
      reference: reference.value.trim(),
      method: method.value,
      notes: notes.value.trim() || null,
      paidAtUtc: paidAt.value ? new Date(paidAt.value).toISOString() : null,
    })
    if (request === version) {
      open.value = false
      emit('recorded')
    }
  } catch (exception) {
    if (request === version)
      error.value = exception instanceof Error ? exception.message : 'Unable to record payment.'
  } finally {
    if (request === version)
      busy.value = false
  }
}
</script>

<template>
  <CButton color="primary" :disabled="disabled || busy || outstanding <= 0" @click="show">
    Record payment
  </CButton>
  <CModal :visible="open" @close="close">
    <CModalHeader><CModalTitle>Record received payment</CModalTitle></CModalHeader>
    <CModalBody class="d-flex flex-column gap-3">
      <strong>{{ invoiceNumber }}</strong>
      <p class="mb-0">Record only funds actually received and cleared. Leave the payment date blank for the current time.</p>
      <p v-if="error" class="text-danger" role="alert">{{ error }}</p>
      <label>
        Amount ({{ currency }})
        <input v-model.number="amount" type="number" min="0.01" step="0.01"
          :max="outstanding" :disabled="busy" class="form-control" />
      </label>
      <label>
        Method
        <select v-model="method" :disabled="busy" class="form-select">
          <option v-for="item in ['Cash', 'BankTransfer', 'UPI', 'Cheque', 'Other']" :key="item">{{ item }}</option>
        </select>
      </label>
      <label>
        Payment reference / receipt number
        <input v-model="reference" maxlength="100" :disabled="busy" class="form-control" />
      </label>
      <label>
        Payment date and time (local)
        <input v-model="paidAt" type="datetime-local" :disabled="busy" class="form-control" />
      </label>
      <label>
        Notes
        <textarea v-model="notes" maxlength="500" :disabled="busy" class="form-control" />
      </label>
    </CModalBody>
    <CModalFooter>
      <CButton color="secondary" variant="outline" :disabled="busy" @click="close">Cancel</CButton>
      <CButton color="primary" :disabled="busy || disabled || !valid" @click="submit">
        {{ busy ? 'Recording…' : 'Record payment' }}
      </CButton>
    </CModalFooter>
  </CModal>
</template>
