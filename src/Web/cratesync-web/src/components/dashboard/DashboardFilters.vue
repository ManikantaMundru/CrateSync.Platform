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
  <form class="compact-filters" @submit.prevent="emit('refresh')">
    <label class="filter-field">
      <span class="form-label">From</span>
      <input class="form-control form-control-sm" type="date" :value="filter.from"
        @change="emit('apply', { ...filter, from: ($event.target as HTMLInputElement).value })" />
    </label>
    <label class="filter-field">
      <span class="form-label">To (inclusive)</span>
      <input class="form-control form-control-sm" type="date" :value="filter.to"
        @change="emit('apply', { ...filter, to: ($event.target as HTMLInputElement).value })" />
    </label>
    <label class="filter-field warehouse-field">
      <span class="form-label">Warehouse</span>
      <select class="form-select form-select-sm" :value="filter.warehouseId"
        @change="emit('apply', { ...filter, warehouseId: ($event.target as HTMLSelectElement).value })">
        <option value="">{{ capabilities.tenantWide ? 'All warehouses' : 'All assigned warehouses' }}</option>
        <option v-for="warehouse in capabilities.warehouses" :key="warehouse.id" :value="warehouse.id">
          {{ warehouse.name }}
        </option>
      </select>
    </label>
    <div class="filter-action">
      <button type="submit" class="btn btn-primary btn-sm w-100" :disabled="busy">Refresh</button>
    </div>
  </form>
</template>

<style scoped>
.compact-filters { display: flex; flex-wrap: wrap; align-items: flex-end; gap: .45rem; }
.filter-field { display: flex; flex-direction: column; gap: .15rem; min-width: 0; }
.form-label { font-size: .68rem; margin: 0; color: var(--cui-secondary-color); }
.warehouse-field { max-width: 220px; }
@media (max-width: 600px) {
  .compact-filters { width: 100%; }
  .filter-field { flex: 1 1 120px; }
  .warehouse-field { max-width: none; }
}
</style>
