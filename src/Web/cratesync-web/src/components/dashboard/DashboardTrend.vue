<script setup lang="ts">
import { computed, inject, ref } from 'vue'
import { dashboardDisplayModeKey, type DashboardDisplayMode } from '@/services/dashboardPreferences'

const props = defineProps<{
  rows: { label: string; grossSales: number; netCollections: number }[]
  format: (value: number) => string
}>()
const mode = inject(dashboardDisplayModeKey, ref<DashboardDisplayMode>('chart'))
const high = computed(() => Math.max(1, ...props.rows.flatMap(row => [row.grossSales, row.netCollections])))
const low = computed(() => Math.min(0, ...props.rows.flatMap(row => [row.grossSales, row.netCollections])))
const x = (index: number) => 16 + index / Math.max(1, props.rows.length - 1) * 568
const y = (value: number) => 184 - (value - low.value) / (high.value - low.value) * 168
const path = (key: 'grossSales' | 'netCollections') =>
  props.rows.map((row, index) => (index === 0 ? 'M' : 'L') + x(index) + ' ' + y(row[key])).join(' ')
</script>

<template>
  <div>
    <div class="btn-group btn-group-sm mb-3" role="group" aria-label="Trend display">
      <button type="button" class="btn btn-outline-secondary" :class="{ active: mode === 'chart' }"
        :aria-pressed="mode === 'chart'" @click="mode = 'chart'">Chart</button>
      <button type="button" class="btn btn-outline-secondary" :class="{ active: mode === 'table' }"
        :aria-pressed="mode === 'table'" @click="mode = 'table'">Table</button>
    </div>
    <p v-if="!rows.length" class="text-body-secondary">No activity in the selected period.</p>
    <template v-else-if="mode === 'chart'">
      <div class="d-flex flex-wrap gap-3 small mb-2">
        <span class="text-primary">● Gross sales</span>
        <span class="text-success">● Net collections</span>
      </div>
      <svg viewBox="0 0 600 200" class="w-100" role="img" aria-label="Sales and net collections trend; use table for exact values">
        <line x1="16" x2="584" :y1="y(0)" :y2="y(0)" stroke="currentColor" opacity=".3" />
        <path :d="path('grossSales')" fill="none" stroke="var(--cui-primary)" stroke-width="2.5" />
        <path :d="path('netCollections')" fill="none" stroke="var(--cui-success)" stroke-width="2.5" />
        <g v-for="(row, index) in rows" :key="row.label">
          <circle :cx="x(index)" :cy="y(row.grossSales)" r="2.5" fill="var(--cui-primary)">
            <title>{{ row.label }}: {{ format(row.grossSales) }}</title>
          </circle>
          <circle :cx="x(index)" :cy="y(row.netCollections)" r="2.5" fill="var(--cui-success)">
            <title>{{ row.label }}: {{ format(row.netCollections) }}</title>
          </circle>
        </g>
      </svg>
      <div class="d-flex justify-content-between small text-body-secondary">
        <span>{{ rows[0]?.label }}</span><span>{{ rows[rows.length - 1]?.label }}</span>
      </div>
    </template>
    <div v-else class="table-responsive" style="max-height: 360px">
      <table class="table table-sm align-middle">
        <thead><tr><th scope="col">Date</th><th scope="col" class="text-end">Gross sales</th><th scope="col" class="text-end">Net collections</th></tr></thead>
        <tbody>
          <tr v-for="row in rows" :key="row.label">
            <th scope="row" class="fw-normal">{{ row.label }}</th>
            <td class="text-end">{{ format(row.grossSales) }}</td>
            <td class="text-end">{{ format(row.netCollections) }}</td>
          </tr>
        </tbody>
      </table>
    </div>
  </div>
</template>
