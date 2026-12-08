<script setup lang="ts">
import type { CustomerPayment } from '@/services/customerPayments'
defineProps<{ payments: CustomerPayment[]; currency: string }>()
function money(amount: number, currency: string) {
  return currency + ' ' + amount.toLocaleString(undefined, {
    minimumFractionDigits: 2, maximumFractionDigits: 2,
  })
}
</script>

<template>
  <div class="d-flex flex-column gap-2">
    <h3>Payment history</h3>
    <p v-if="!payments.length">No payments received.</p>
    <article v-for="payment in payments" :key="payment.id" class="border rounded p-3">
      <strong class="d-block">{{ money(payment.amount, currency) }} · {{ payment.method ?? 'Not recorded' }}</strong>
      <span class="d-block">{{ new Date(payment.paidAtUtc).toLocaleString() }} · {{ payment.reference }}</span>
      <small v-if="payment.notes" class="d-block">{{ payment.notes }}</small>
      <small v-if="payment.recordedBy" class="d-block">
        Recorded by {{ payment.recordedBy }} ·
        {{ payment.recordedAtUtc ? new Date(payment.recordedAtUtc).toLocaleString() : '' }}
      </small>
    </article>
  </div>
</template>
