<script setup lang="ts">
import { computed, inject, ref } from 'vue'
import { dashboardDisplayModeKey, type DashboardDisplayMode } from '@/services/dashboardPreferences'

const props = defineProps<{
  rows: { label: string; value: number }[]
  format: (value: number) => string
}>()
const mode = inject(dashboardDisplayModeKey, ref<DashboardDisplayMode>('chart'))
const palette = ['#3276bb', '#27835c', '#a86c20', '#7656ad', '#25858a', '#737b8c']
const total = computed(() => props.rows.reduce((sum, row) => sum + Math.max(0, row.value), 0))
const segments = computed(() => {
  let offset = 0
  return props.rows.map((row, index) => {
    const percent = total.value > 0 ? Math.max(0, row.value) / total.value * 100 : 0
    const segment = { ...row, percent, offset, color: palette[index % palette.length] }
    offset += percent
    return segment
  })
})
</script>

<template>
  <div>
    <div class="btn-group btn-group-sm mb-3" role="group" aria-label="Payment method display">
      <button type="button" class="btn btn-outline-secondary" :class="{ active: mode === 'chart' }"
        :aria-pressed="mode === 'chart'" @click="mode = 'chart'">Chart</button>
      <button type="button" class="btn btn-outline-secondary" :class="{ active: mode === 'table' }"
        :aria-pressed="mode === 'table'" @click="mode = 'table'">Table</button>
    </div>
    <p v-if="!rows.length" class="text-body-secondary">No receipts in this period.</p>
    <template v-else-if="mode === 'chart'">
      <div class="row align-items-center g-3">
        <div class="col-12 col-sm-5">
          <svg viewBox="0 0 140 140" class="w-100" style="max-height: 180px" role="img"
            aria-label="Payment method distribution; exact values appear alongside">
            <circle cx="70" cy="70" r="52" stroke="currentColor" opacity=".1" stroke-width="18" fill="none" />
            <circle v-for="segment in segments" :key="segment.label" cx="70" cy="70" r="52"
              fill="none" :stroke="segment.color" stroke-width="18" pathLength="100"
              :stroke-dasharray="segment.percent + ' ' + (100 - segment.percent)"
              :stroke-dashoffset="-segment.offset" transform="rotate(-90 70 70)">
              <title>{{ segment.label }}: {{ format(segment.value) }}</title>
            </circle>
          </svg>
        </div>
        <div class="col-12 col-sm-7">
          <div v-for="segment in segments" :key="segment.label" class="d-flex gap-2 align-items-center mb-2">
            <span :style="{ background: segment.color, width: '10px', height: '10px', flexShrink: 0 }" aria-hidden="true" />
            <span class="flex-grow-1 small">{{ segment.label }}</span>
            <strong class="small">{{ format(segment.value) }}</strong>
          </div>
        </div>
      </div>
    </template>
    <div v-else class="table-responsive">
      <table class="table table-sm align-middle">
        <thead><tr><th scope="col">Method</th><th scope="col" class="text-end">Received</th></tr></thead>
        <tbody>
          <tr v-for="row in rows" :key="row.label">
            <th scope="row" class="fw-normal">{{ row.label }}</th>
            <td class="text-end">{{ format(row.value) }}</td>
          </tr>
        </tbody>
      </table>
    </div>
    <p class="mb-0 mt-2"><strong>Total: {{ format(total) }}</strong></p>
  </div>
</template>
