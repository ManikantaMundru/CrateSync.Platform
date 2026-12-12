<script setup lang="ts">
import { computed, onBeforeUnmount, watch, ref } from 'vue'
import { getOperationalAlerts, type OperationalAlerts } from '@/services/dashboard'

const props = defineProps<{
  warehouseId: string
  refreshing: boolean
}>()

const data = ref<OperationalAlerts | null>(null)
const loading = ref(false)
const error = ref('')
let request: AbortController | null = null

const alerts = computed(() => {
  const current = data.value
  if (!current) return []

  return [
    { key: 'ageing', label: 'Stock balances older than 30 days', count: current.ageingStockBalances },
    { key: 'unavailable', label: 'Stock balances with no available packages', count: current.unavailableStockBalances },
    { key: 'dispatch', label: 'Orders awaiting dispatch', count: current.awaitingDispatch },
    { key: 'receipt', label: 'Deliveries awaiting receipt', count: current.awaitingReceipt },
    { key: 'overdue', label: 'Overdue customer invoices', count: current.overdueInvoices },
  ].filter(alert => alert.count !== null && alert.count > 0)
})

async function load() {
  request?.abort()
  const controller = new AbortController()
  request = controller
  data.value = null
  error.value = ''
  loading.value = true

  try {
    const result = await getOperationalAlerts(props.warehouseId, controller.signal)
    if (request === controller && !controller.signal.aborted) data.value = result
  } catch (exception) {
    if (request === controller && !controller.signal.aborted) {
      error.value = exception instanceof Error ? exception.message : 'Unable to load alerts.'
    }
  } finally {
    if (request === controller && !controller.signal.aborted) loading.value = false
  }
}

watch(() => [props.warehouseId, props.refreshing] as const, ([, refreshing]) => {
  if (refreshing) {
    request?.abort()
    data.value = null
    error.value = ''
    loading.value = true
  } else {
    void load()
  }
}, { immediate: true })

onBeforeUnmount(() => request?.abort())
</script>

<template>
  <section class="card" aria-labelledby="operational-alerts-heading">
    <div class="card-body">
      <div class="d-flex flex-wrap align-items-center justify-content-between gap-2">
        <h2 id="operational-alerts-heading" class="h6 mb-0">Requires attention</h2>
        <small class="text-body-secondary">Current status · independent of reporting dates</small>
      </div>
      <p v-if="loading" class="small text-body-secondary mt-3 mb-0" role="status">
        Loading operational alerts…
      </p>
      <div v-else-if="error" class="small mt-3" role="alert">
        {{ error }}
        <button type="button" class="btn btn-sm btn-outline-secondary ms-2" @click="load()">Retry</button>
      </div>
      <ul v-else-if="alerts.length" class="list-group list-group-flush mt-2">
        <li v-for="alert in alerts" :key="alert.key"
          class="list-group-item px-0 d-flex justify-content-between align-items-center gap-2">
          <span>{{ alert.label }}</span>
          <strong class="text-warning-emphasis">{{ alert.count?.toLocaleString() }}</strong>
        </li>
      </ul>
      <p v-else-if="data" class="small text-body-secondary mt-3 mb-0" role="status">
        No active alerts for your accessible scope.
      </p>
    </div>
  </section>
</template>
