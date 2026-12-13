<script setup lang="ts">
import { computed, onMounted, onBeforeUnmount, ref, watch } from 'vue'
import { apiFetch } from '@/services/api'

interface Report { id: string; title: string; requiresFinance: boolean }
interface Recipient { id: string; name: string; email: string; isActive: boolean; allowsFinancialReports: boolean }
interface Schedule { id: string; reportId: string; recipientId: string; localMinute: number; enabled: boolean }
interface Delivery { scheduleId: string; reportId: string; recipientId: string; localDate: string; status: string; startedAtUtc: string }
const reports = ref<Report[]>([])
const recipients = ref<Recipient[]>([])
const schedules = ref<Schedule[]>([])
const history = ref<Delivery[]>([])
const page = ref(1)
const hasMore = ref(false)
const reportId = ref('')
const selected = ref<string[]>([])
const time = ref('07:00')
const busy = ref(false)
const error = ref('')
const activeRecipients = computed(() => recipients.value.filter(row => row.isActive &&
  (!reports.value.find(report => report.id === reportId.value)?.requiresFinance || row.allowsFinancialReports)))
let request: AbortController | undefined
function label(id: string) { return reports.value.find(row => row.id === id)?.title ?? id }
function recipientLabel(id: string) { return recipients.value.find(row => row.id === id)?.name ?? id }
function displayTime(minute: number) {
  return String(Math.floor(minute / 60)).padStart(2, '0') + ':' + String(minute % 60).padStart(2, '0')
}
async function perform(action: (signal: AbortSignal) => Promise<void>) {
  if (busy.value) return
  const controller = new AbortController()
  request = controller
  busy.value = true
  error.value = ''
  try { await action(controller.signal) }
  catch (exception) {
    if (!controller.signal.aborted) error.value = exception instanceof Error ? exception.message : 'Request failed.'
  } finally { if (request === controller) busy.value = false }
}
async function refresh(signal: AbortSignal, nextPage = 1) {
  const [items, people, jobs, deliveries] = await Promise.all([
    apiFetch<Report[]>('/api/reports', { signal }),
    apiFetch<Recipient[]>('/api/reports/recipients', { signal }),
    apiFetch<Schedule[]>('/api/reports/schedules', { signal }),
    apiFetch<{ items: Delivery[]; hasMore: boolean }>(`/api/reports/schedules/history?page=${nextPage}`, { signal }),
  ])
  if (signal.aborted) return
  reports.value = items
  recipients.value = people
  schedules.value = jobs
  history.value = deliveries.items
  page.value = nextPage
  hasMore.value = deliveries.hasMore
  if (!reports.value.some(item => item.id === reportId.value)) reportId.value = reports.value[0]?.id ?? ''
  selected.value = selected.value.filter(id => people.some(person => person.id === id && person.isActive))
}
function load(nextPage = 1) { return perform(signal => refresh(signal, nextPage)) }
function create() {
  return perform(async signal => {
    const [hour, minute] = time.value.split(':').map(Number)
    await apiFetch('/api/reports/schedules', {
      method: 'POST', headers: { 'Content-Type': 'application/json' }, signal,
      body: JSON.stringify({ reportId: reportId.value, recipientIds: selected.value, localMinute: hour! * 60 + minute! }),
    })
    if (signal.aborted) return
    selected.value = []
    await refresh(signal)
  })
}
function toggle(row: Schedule) {
  return perform(async signal => {
    await apiFetch<void>(`/api/reports/schedules/${row.id}/enabled`, {
      method: 'PUT', headers: { 'Content-Type': 'application/json' }, signal,
      body: JSON.stringify({ enabled: !row.enabled }),
    })
    if (!signal.aborted) await refresh(signal, page.value)
  })
}
watch(activeRecipients, people => {
  selected.value = selected.value.filter(id => people.some(person => person.id === id))
})
const notice = ref('')
function sendNow(row: Schedule) {
  if (!window.confirm('Send this report now? This counts as today’s scheduled delivery.')) return
  return perform(async signal => {
    notice.value = ''
    await apiFetch(`/api/reports/schedules/${row.id}/send-now`, { method: 'POST', signal })
    if (!signal.aborted) {
      notice.value = 'Report accepted by SMTP.'
      await refresh(signal)
    }
  })
}
onMounted(() => load())
onBeforeUnmount(() => request?.abort())
</script>

<template>
  <section class="section-block">
    <h2 class="h5">Scheduled reports</h2>
    <p class="text-body-secondary">Choose a report, recipients and a daily time in your organisation's time zone. Period reports cover the previous local day.</p>
    <div v-if="notice" class="alert alert-success" role="status">{{ notice }}</div>
    <div v-if="error" class="alert alert-danger" role="alert">{{ error }}</div>
    <form class="card card-body mb-3" @submit.prevent="create">
      <div class="row g-3">
        <div class="col-md-6">
          <label for="scheduled-report" class="form-label">Report</label>
          <select id="scheduled-report" v-model="reportId" class="form-select" required :disabled="busy">
            <option v-for="report in reports" :key="report.id" :value="report.id">{{ report.title }}</option>
          </select>
        </div>
        <div class="col-md-3">
          <label for="schedule-time" class="form-label">Daily time (organisation local)</label>
          <input id="schedule-time" v-model="time" type="time" class="form-control" required :disabled="busy">
        </div>
        <fieldset class="col-12" :disabled="busy">
          <legend class="h6">Recipients</legend>
          <div v-for="person in activeRecipients" :key="person.id" class="form-check">
            <input :id="'schedule-recipient-' + person.id" v-model="selected" :value="person.id" type="checkbox" class="form-check-input">
            <label :for="'schedule-recipient-' + person.id" class="form-check-label">{{ person.name }} — {{ person.email }}</label>
          </div>
          <p v-if="!activeRecipients.length" class="text-body-secondary">Add an active email recipient first.</p>
        </fieldset>
      </div>
      <div class="mt-3"><button class="btn btn-primary" :disabled="busy || !reportId || !selected.length || selected.length > 20">Create schedules</button></div>
      <p class="form-text mb-0">New schedules are disabled. Enable each recipient's schedule when ready.</p>
    </form>
    <button class="btn btn-sm btn-outline-secondary mb-3" :disabled="busy" @click="load(page)">Refresh</button>
    <div class="table-responsive">
      <table class="table table-striped align-middle">
        <thead><tr><th>Report</th><th>Recipient</th><th>Daily time</th><th>Status</th><th>Action</th></tr></thead>
        <tbody>
          <tr v-for="row in schedules" :key="row.id">
            <td>{{ label(row.reportId) }}</td><td>{{ recipientLabel(row.recipientId) }}</td>
            <td>{{ displayTime(row.localMinute) }}</td><td>{{ row.enabled ? 'Enabled' : 'Disabled' }}</td>
            <td><button class="btn btn-sm btn-outline-primary" :disabled="busy" @click="toggle(row)">{{ row.enabled ? 'Disable' : 'Enable' }}</button>
              <button class="btn btn-sm btn-outline-secondary ms-2" :disabled="busy" @click="sendNow(row)">Send now</button></td>
          </tr>
        </tbody>
      </table>
    </div>
    <p v-if="!schedules.length">No schedules configured.</p>
    <h3 class="h5 mt-4">Delivery history</h3>
    <p class="text-body-secondary small">Accepted means the SMTP server accepted the email, not confirmed inbox delivery.</p>
    <div class="table-responsive">
      <table class="table table-striped">
        <thead><tr><th>Local date</th><th>Report</th><th>Recipient</th><th>Status</th><th>Started (UTC)</th></tr></thead>
        <tbody>
          <tr v-for="row in history" :key="row.scheduleId + ':' + row.localDate">
            <td>{{ row.localDate }}</td><td>{{ label(row.reportId) }}</td><td>{{ recipientLabel(row.recipientId) }}</td>
            <td>{{ row.status }}</td><td>{{ row.startedAtUtc }}</td>
          </tr>
        </tbody>
      </table>
    </div>
    <p v-if="!history.length">No delivery attempts yet.</p>
    <div class="d-flex justify-content-between">
      <button class="btn btn-sm btn-outline-secondary" :disabled="busy || page <= 1" @click="load(page - 1)">Previous</button>
      <span>Page {{ page }}</span>
      <button class="btn btn-sm btn-outline-secondary" :disabled="busy || !hasMore" @click="load(page + 1)">Next</button>
    </div>
  </section>
</template>
