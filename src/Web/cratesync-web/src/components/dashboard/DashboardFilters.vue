<script setup lang="ts">
import type { DashboardCapabilities, DashboardFilter } from '@/services/dashboard'

defineProps<{
  filter: DashboardFilter
  capabilities: DashboardCapabilities
  busy: boolean
}>()
const emit = defineEmits<{ apply: [filter: DashboardFilter]; refresh: [] }>()
</script>

<template>
  <form class="row g-3 align-items-end" @submit.prevent="emit('refresh')">
    <label class="col-12 col-sm-6 col-lg-3">
      <span class="form-label">From</span>
      <input class="form-control" type="date" :value="filter.from"
        @change="emit('apply', { ...filter, from: ($event.target as HTMLInputElement).value })" />
    </label>
    <label class="col-12 col-sm-6 col-lg-3">
      <span class="form-label">To (inclusive)</span>
      <input class="form-control" type="date" :value="filter.to"
        @change="emit('apply', { ...filter, to: ($event.target as HTMLInputElement).value })" />
    </label>
    <label class="col-12 col-sm-8 col-lg-4">
      <span class="form-label">Warehouse</span>
      <select class="form-select" :value="filter.warehouseId"
        @change="emit('apply', { ...filter, warehouseId: ($event.target as HTMLSelectElement).value })">
        <option value="">{{ capabilities.tenantWide ? 'All warehouses' : 'All assigned warehouses' }}</option>
        <option v-for="warehouse in capabilities.warehouses" :key="warehouse.id" :value="warehouse.id">
          {{ warehouse.name }}
        </option>
      </select>
    </label>
    <div class="col-12 col-sm-4 col-lg-2">
      <button type="submit" class="btn btn-outline-primary w-100" :disabled="busy">Refresh</button>
    </div>
  </form>
</template>
