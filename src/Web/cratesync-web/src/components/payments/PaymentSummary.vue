<script setup lang="ts">
defineProps<{ total: number; paid: number; outstanding: number; currency: string; voided?: boolean }>()
function money(amount: number, currency: string) {
  return currency + ' ' + amount.toLocaleString(undefined, {
    minimumFractionDigits: 2, maximumFractionDigits: 2,
  })
}
</script>

<template>
  <div class="row g-3">
    <div class="col-6">
      <small>Original invoice total</small>
      <strong class="d-block">{{ money(total, currency) }}</strong>
    </div>
    <div class="col-6">
      <small>Payments received</small>
      <strong class="d-block">{{ money(paid, currency) }}</strong>
    </div>
    <div class="col-6">
      <small>Outstanding</small>
      <strong class="d-block">{{ voided ? '—' : money(outstanding, currency) }}</strong>
    </div>
  </div>
</template>
