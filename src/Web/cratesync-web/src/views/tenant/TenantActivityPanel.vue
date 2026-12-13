<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref } from 'vue'
import { apiFetch } from '@/services/api'

interface ActivityEntry {
  id: string
  actorId: string
  occurredAtUtc: string
  operation: string
  method: string
  statusCode: number
  correlationId: string
}

interface ActivityPage {
  items: ActivityEntry[]
  page: number
  pageSize: number
  hasMore: boolean
}

const result = ref<ActivityPage | null>(null)
const loading = ref(false)
const error = ref('')
const page = ref(1)
let request: AbortController | null = null

async function load(nextPage = 1) {
  request?.abort()
  const controller = new AbortController()
  request = controller
  result.value = null
  error.value = ''
  loading.value = true
  page.value = nextPage

  try {
    const data = await apiFetch<ActivityPage>(
      '/api/tenant/activity?page=' + nextPage + '&pageSize=25',
      { signal: controller.signal },
    )
    if (request === controller && !controller.signal.aborted) result.value = data
  } catch (exception) {
    if (request === controller && !controller.signal.aborted) {
      error.value = exception instanceof Error ? exception.message : 'Unable to load activity.'
    }
  } finally {
    if (request === controller && !controller.signal.aborted) loading.value = false
  }
}

onMounted(() => void load())
onBeforeUnmount(() => request?.abort())
</script>

<template>
  <section class="card">
    <div class="card-body">
      <div class="d-flex flex-wrap justify-content-between align-items-center gap-2">
        <h2 class="h5 mb-0">Activity history</h2>
        <button type="button" class="btn btn-sm btn-outline-primary" :disabled="loading" @click="load()">
          Refresh
        </button>
      </div>
      <p class="text-body-secondary small mt-2">
        Recorded tenant API write requests, newest first. Times are shown in your browser's local time.
      </p>
      <p v-if="loading" role="status">Loading activity…</p>
      <div v-else-if="error" role="alert" class="alert alert-danger">
        {{ error }}
        <button type="button" class="btn btn-sm btn-outline-danger" @click="load(page)">Retry</button>
      </div>
      <template v-else-if="result">
        <p v-if="!result.items.length" class="text-body-secondary">No recorded activity on this page.</p>
        <div v-else class="table-responsive">
          <table class="table table-sm align-middle">
            <thead>
              <tr>
                <th scope="col">Time</th>
                <th scope="col">Operation</th>
                <th scope="col">Actor ID</th>
                <th scope="col">HTTP status</th>
                <th scope="col">Correlation ID</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="entry in result.items" :key="entry.id">
                <td>{{ new Date(entry.occurredAtUtc).toLocaleString() }}</td>
                <td>{{ entry.method }} {{ entry.operation }}</td>
                <td class="text-break small">{{ entry.actorId }}</td>
                <td>{{ entry.statusCode }}</td>
                <td class="text-break small">{{ entry.correlationId }}</td>
              </tr>
            </tbody>
          </table>
        </div>
        <div class="d-flex align-items-center justify-content-between gap-2">
          <button type="button" class="btn btn-sm btn-outline-secondary"
            :disabled="page === 1" @click="load(page - 1)">Previous</button>
          <span class="small">Page {{ page }}</span>
          <button type="button" class="btn btn-sm btn-outline-secondary"
            :disabled="!result.hasMore || page >= 10000" @click="load(page + 1)">Next</button>
        </div>
      </template>
    </div>
  </section>
</template>
