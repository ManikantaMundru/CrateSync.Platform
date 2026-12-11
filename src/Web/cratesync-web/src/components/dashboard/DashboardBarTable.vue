<script setup lang="ts">
import { computed, inject, ref } from 'vue'
import { dashboardDisplayModeKey, type DashboardDisplayMode } from '@/services/dashboardPreferences'

const props = defineProps<{
  rows: { label: string; value: number }[]
  format?: (value: number) => string
}>()
const mode = inject(dashboardDisplayModeKey, ref<DashboardDisplayMode>('chart'))
const maximum = computed(() => Math.max(1, ...props.rows.map(row => Math.abs(row.value))))
const display = (value: number) => props.format ? props.format(value) : value.toLocaleString()
</script>

<template>
  <div>
    <div class="btn-group btn-group-sm mb-3" role="group" aria-label="Display format">
      <button type="button" class="btn btn-outline-secondary" :class="{ active: mode === 'chart' }"
        :aria-pressed="mode === 'chart'" @click="mode = 'chart'">Chart</button>
      <button type="button" class="btn btn-outline-secondary" :class="{ active: mode === 'table' }"
        :aria-pressed="mode === 'table'" @click="mode = 'table'">Table</button>
    </div>
    <p v-if="!rows.length" class="text-body-secondary">No data available.</p>
    <div v-else-if="mode === 'chart'" class="d-flex flex-column gap-3">
      <div v-for="row in rows" :key="row.label">
        <div class="d-flex justify-content-between gap-2 small mb-1">
          <span>{{ row.label }}</span>
          <strong>{{ display(row.value) }}</strong>
        </div>
        <div class="progress" style="height: 12px" aria-hidden="true">
          <div class="progress-bar" :class="{ 'bg-danger': row.value < 0 }"
            :style="{ width: Math.abs(row.value) / maximum * 100 + '%' }" />
        </div>
      </div>
    </div>
    <div v-else class="table-responsive">
      <table class="table table-sm align-middle mb-0">
        <thead><tr><th scope="col">Metric</th><th scope="col" class="text-end">Value</th></tr></thead>
        <tbody>
          <tr v-for="row in rows" :key="row.label">
            <th scope="row" class="fw-normal">{{ row.label }}</th>
            <td class="text-end">{{ display(row.value) }}</td>
          </tr>
        </tbody>
      </table>
    </div>
  </div>
</template>
