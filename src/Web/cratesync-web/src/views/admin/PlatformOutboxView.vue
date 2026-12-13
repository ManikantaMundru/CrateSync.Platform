<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { useAuthStore } from '@/stores/auth'
import { apiFetch } from '@/services/api'
import { getOutboxStatus, retryOutboxMessage, type OutboxPendingEntry, type OutboxStatus } from '@/services/outbox'

interface Organisation {
  id: string
  name: string
}

const auth = useAuthStore()
const allowed = computed(() => auth.isAuthenticated && auth.isSuperAdmin)
const organisations = ref<Organisation[]>([])
const tenantId = ref('')
const page = ref(1)
const result = ref<OutboxStatus | null>(null)
const loading = ref(false)
const error = ref('')
const organisationError = ref('')
let request: AbortController | undefined
let organisationRequest: AbortController | undefined
let retryRequest: AbortController | undefined
const retryingId = ref('')
const retryNotice = ref('')
const retryError = ref('')

const names = computed(() => new Map(
  organisations.value.map(organisation => [organisation.id, organisation.name]),
))

const metrics = computed(() => {
  const summary = result.value?.summary
  return summary ? [
    { label: 'Pending', value: summary.pending },
    { label: 'Ready to process', value: summary.ready },
    { label: 'Retrying', value: summary.retrying },
    { label: 'Processed (retained)', value: summary.processed },
  ] : []
})

function formatDate(value: string | null): string {
  return value ? new Date(value).toLocaleString() : '—'
}

async function loadOrganisations() {
  organisationRequest?.abort()
  const controller = new AbortController()
  organisationRequest = controller
  organisationError.value = ''

  try {
    const rows = await apiFetch<Organisation[]>('/api/tenants', {
      signal: controller.signal,
    })
    if (!controller.signal.aborted && allowed.value)
      organisations.value = rows
  } catch {
    if (!controller.signal.aborted && allowed.value)
      organisationError.value = 'Unable to load organisation names.'
  }
}

async function load(nextPage = 1) {
  request?.abort()
  if (!allowed.value)
    return

  const controller = new AbortController()
  request = controller
  page.value = nextPage
  result.value = null
  error.value = ''
  loading.value = true

  try {
    const data = await getOutboxStatus(tenantId.value, nextPage, controller.signal)
    if (!controller.signal.aborted && allowed.value)
      result.value = data
  } catch (exception) {
    if (!controller.signal.aborted && allowed.value)
      error.value = exception instanceof Error ? exception.message : 'Unable to load outbox status.'
  } finally {
    if (request === controller && !controller.signal.aborted)
      loading.value = false
  }
}

async function retry(entry: OutboxPendingEntry) {
  if (!allowed.value || retryingId.value || entry.attempts < 1 || !entry.lastError)
    return

  if (!window.confirm('Schedule this failed event for immediate retry? Existing retry history will be retained.'))
    return

  const controller = new AbortController()
  retryRequest = controller
  retryingId.value = entry.id
  retryNotice.value = ''
  retryError.value = ''

  try {
    await retryOutboxMessage(entry, controller.signal)
    if (controller.signal.aborted || !allowed.value)
      return

    retryNotice.value = 'Retry scheduled. The background worker will process it when available.'
    await load(page.value)
  } catch (exception) {
    if (!controller.signal.aborted && allowed.value)
      retryError.value = exception instanceof Error ? exception.message : 'Unable to schedule retry.'
  } finally {
    if (retryRequest === controller)
      retryingId.value = ''
  }
}

function clear() {
  retryRequest?.abort()
  retryRequest = undefined
  retryingId.value = ''
  retryNotice.value = ''
  retryError.value = ''
  request?.abort()
  organisationRequest?.abort()
  result.value = null
  organisations.value = []
  tenantId.value = ''
  page.value = 1
  loading.value = false
  error.value = ''
  organisationError.value = ''
}

watch(
  () => [allowed.value, auth.me?.userId, auth.me?.currentTenant?.tenantId] as const,
  () => {
    clear()
    if (allowed.value) {
      void loadOrganisations()
      void load()
    }
  },
  { immediate: true, flush: 'sync' },
)

onBeforeUnmount(clear)
</script>

<template>
  <section v-if="allowed" class="page-stack">
    <div class="page-heading">
      <div>
        <p class="eyebrow">Platform</p>
        <h1>Outbox monitoring</h1>
        <p>Monitor asynchronous sales events and invoice issuance retries.</p>
      </div>
      <button class="btn btn-outline-primary" type="button" :disabled="loading || !!retryingId" @click="load(page)">
        Refresh
      </button>
    </div>

    <section class="section-block">
      <div class="row g-3 align-items-end mb-3">
        <div class="col-12 col-md-6">
          <label for="outbox-organisation" class="form-label">Organisation</label>
          <select id="outbox-organisation" v-model="tenantId" class="form-select" :disabled="!!retryingId" @change="load()">
            <option value="">All organisations</option>
            <option v-for="organisation in organisations" :key="organisation.id" :value="organisation.id">
              {{ organisation.name }}
            </option>
          </select>
          <div v-if="organisationError" class="form-text">
            {{ organisationError }}
            <button class="btn btn-sm btn-link" type="button" @click="loadOrganisations">Retry</button>
          </div>
        </div>
      </div>

      <div v-if="retryNotice" class="alert alert-success" role="status">{{ retryNotice }}</div>
      <div v-if="retryError" class="alert alert-danger" role="alert">{{ retryError }}</div>
      <p v-if="loading" role="status">Loading outbox status…</p>
      <div v-else-if="error" class="alert alert-danger" role="alert">
        {{ error }}
        <button type="button" class="btn btn-sm btn-outline-danger ms-2" @click="load(page)">Retry</button>
      </div>

      <template v-else-if="result">
        <div class="row g-3 mb-3">
          <div v-for="metric in metrics" :key="metric.label" class="col-6 col-lg-3">
            <div class="card h-100">
              <div class="card-body">
                <div class="text-body-secondary small">{{ metric.label }}</div>
                <div class="h3 mb-0">{{ metric.value.toLocaleString() }}</div>
              </div>
            </div>
          </div>
        </div>
        <p class="small text-body-secondary">
          As of {{ formatDate(result.asOfUtc) }} · Oldest pending: {{ formatDate(result.summary.oldestPendingAtUtc) }}.
          Ready and retrying counts can overlap.
        </p>
        <div class="card">
          <div class="card-body">
            <h2 class="h5">Pending events</h2>
            <p v-if="result.items.length === 0" class="text-body-secondary mb-0">
              No pending events on this page.
            </p>
            <div v-else class="table-responsive">
              <table class="table align-middle">
                <thead>
                  <tr>
                    <th scope="col">Event / ID</th>
                    <th scope="col">Organisation</th>
                    <th scope="col">Queued</th>
                    <th scope="col">Next attempt</th>
                    <th scope="col">Attempts</th>
                    <th scope="col">Last error type</th>
                    <th scope="col">Action</th>
                  </tr>
                </thead>
                <tbody>
                  <tr v-for="entry in result.items" :key="entry.id">
                    <td>
                      <div>{{ entry.eventType }}</div>
                      <small class="text-body-secondary text-break">{{ entry.id }}</small>
                    </td>
                    <td class="text-break">{{ names.get(entry.tenantId) ?? entry.tenantId }}</td>
                    <td>{{ formatDate(entry.occurredAtUtc) }}</td>
                    <td>{{ formatDate(entry.nextAttemptAtUtc) }}</td>
                    <td>
                      <span :class="entry.attempts > 0 ? 'badge bg-warning text-dark' : 'badge bg-secondary'">
                        {{ entry.attempts }}
                      </span>
                    </td>
                    <td class="text-break">{{ entry.lastError ?? '—' }}</td>
                    <td>
                      <button
                        v-if="entry.attempts > 0 && entry.lastError"
                        type="button"
                        class="btn btn-sm btn-outline-warning"
                        :disabled="!!retryingId || Date.parse(entry.nextAttemptAtUtc) <= Date.parse(result.asOfUtc)"
                        @click="retry(entry)"
                      >
                        {{ retryingId === entry.id ? 'Scheduling…' : 'Retry now' }}
                      </button>
                    </td>
                  </tr>
                </tbody>
              </table>
            </div>
            <div class="d-flex justify-content-between align-items-center gap-2 mt-3">
              <button type="button" class="btn btn-outline-secondary btn-sm" :disabled="page === 1 || !!retryingId" @click="load(page - 1)">
                Previous
              </button>
              <span>Page {{ page }}</span>
              <button type="button" class="btn btn-outline-secondary btn-sm" :disabled="!result.hasMore || page >= 10000 || !!retryingId" @click="load(page + 1)">
                Next
              </button>
            </div>
          </div>
        </div>
      </template>
    </section>
  </section>
</template>
