<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import { apiFetch } from '@/services/api'
import { useAuthStore } from '@/stores/auth'

const auth = useAuthStore()
const canApproveFinance = computed(() => auth.isSuperAdmin || auth.me?.currentTenant?.roles.some(role => ['TenantOwner', 'Finance'].includes(role)) === true)

interface RecipientInput {
  name: string
  email: string
  department: string | null
  isActive: boolean
  allowsFinancialReports: boolean
}
interface Recipient extends RecipientInput { id: string; updatedAtUtc: string }

const rows = ref<Recipient[]>([])
const editing = ref<string | null>(null)
const form = ref<RecipientInput>(empty())
const loading = ref(false)
const saving = ref(false)
const error = ref('')
const notice = ref('')
const sending = ref(false)
const emailEnabled = ref(false)
let testRequest: AbortController | undefined
let request: AbortController | undefined
let mutation: AbortController | undefined

function empty(): RecipientInput {
  return { name: '', email: '', department: '', isActive: true, allowsFinancialReports: false }
}

function reset() {
  editing.value = null
  form.value = empty()
}

function edit(row: Recipient) {
  editing.value = row.id
  form.value = {
    name: row.name,
    email: row.email,
    department: row.department,
    isActive: row.isActive,
    allowsFinancialReports: row.allowsFinancialReports,
  }
}

async function load() {
  request?.abort()
  const controller = new AbortController()
  request = controller
  loading.value = true
  emailEnabled.value = false
  error.value = ''
  try {
    const data = await apiFetch<Recipient[]>('/api/reports/recipients', { signal: controller.signal })
    if (!controller.signal.aborted) rows.value = data
    const settings = await apiFetch<{ effectiveEnabled: boolean }>('/api/tenant/settings/report-email', { signal: controller.signal })
    if (!controller.signal.aborted) emailEnabled.value = settings.effectiveEnabled
  } catch (exception) {
    if (!controller.signal.aborted) error.value = exception instanceof Error ? exception.message : 'Unable to load recipients.'
  } finally {
    if (request === controller) loading.value = false
  }
}

async function save() {
  if (saving.value) return
  if (form.value.allowsFinancialReports &&
      !window.confirm('Confirm this recipient is approved to receive confidential financial reports.')) return
  const controller = new AbortController()
  mutation = controller
  saving.value = true
  error.value = ''
  try {
    const saved = await apiFetch<Recipient>(
      editing.value ? `/api/reports/recipients/${editing.value}` : '/api/reports/recipients',
      {
        method: editing.value ? 'PUT' : 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(form.value),
        signal: controller.signal,
      },
    )
    if (controller.signal.aborted) return
    rows.value = [...rows.value.filter(row => row.id !== saved.id), saved]
      .sort((a, b) => a.name.localeCompare(b.name))
    reset()
  } catch (exception) {
    if (!controller.signal.aborted) error.value = exception instanceof Error ? exception.message : 'Unable to save recipient.'
  } finally {
    if (mutation === controller) saving.value = false
  }
}

async function sendTest(row: Recipient) {
  if (sending.value || saving.value || !row.isActive || !emailEnabled.value) return
  if (!window.confirm('Send a test email without business data to ' + row.email + '?')) return
  const controller = new AbortController()
  testRequest = controller
  sending.value = true
  error.value = ''
  notice.value = ''
  try {
    await apiFetch<void>(`/api/reports/recipients/${row.id}/test-email`, {
      method: 'POST', signal: controller.signal,
    })
    if (!controller.signal.aborted) notice.value = 'Test email accepted by the SMTP server.'
  } catch (exception) {
    if (!controller.signal.aborted) error.value = exception instanceof Error ? exception.message : 'Test email failed.'
  } finally {
    if (testRequest === controller) sending.value = false
  }
}

onMounted(load)
onBeforeUnmount(() => {
  request?.abort()
  mutation?.abort()
  testRequest?.abort()
  rows.value = []
  reset()
})
</script>

<template>
  <section class="section-block">
    <h2 class="h5">Email recipients</h2>
    <p class="text-body-secondary">Maintain the approved distribution directory separately from CrateSync users. Test emails contain no business data.</p>
    <p v-if="!emailEnabled && !loading" class="text-body-secondary">Test email is unavailable until report email delivery is enabled in Settings and on the server.</p>
    <div v-if="notice" class="alert alert-success" role="status">{{ notice }}</div>
    <div v-if="error" class="alert alert-danger" role="alert">{{ error }}</div>
    <form class="card card-body mb-3" @submit.prevent="save">
      <h3 class="h6">{{ editing ? 'Edit recipient' : 'Add recipient' }}</h3>
      <div class="row g-3">
        <div class="col-md-4">
          <label for="recipient-name" class="form-label">Name</label>
          <input id="recipient-name" v-model.trim="form.name" class="form-control" maxlength="150" required :disabled="saving">
        </div>
        <div class="col-md-4">
          <label for="recipient-email" class="form-label">Email address</label>
          <input id="recipient-email" v-model.trim="form.email" type="email" class="form-control" maxlength="254" required :disabled="saving">
        </div>
        <div class="col-md-4">
          <label for="recipient-department" class="form-label">Department</label>
          <input id="recipient-department" v-model.trim="form.department" class="form-control" maxlength="100" :disabled="saving">
        </div>
        <div class="col-12">
          <div class="form-check">
            <input id="recipient-active" v-model="form.isActive" class="form-check-input" type="checkbox" :disabled="saving">
            <label for="recipient-active" class="form-check-label">Active</label>
          </div>
          <div v-if="canApproveFinance" class="form-check">
            <input id="recipient-finance" v-model="form.allowsFinancialReports" class="form-check-input" type="checkbox" :disabled="saving">
            <label for="recipient-finance" class="form-check-label">Approved for confidential financial reports</label>
          </div>
        </div>
        <div class="col-12 d-flex gap-2">
          <button class="btn btn-primary" :disabled="saving || loading || sending">{{ saving ? 'Saving…' : 'Save recipient' }}</button>
          <button v-if="editing" type="button" class="btn btn-outline-secondary" :disabled="saving" @click="reset">Cancel</button>
        </div>
      </div>
    </form>
    <button class="btn btn-sm btn-outline-secondary mb-2" :disabled="loading || saving || sending" @click="load">Refresh</button>
    <p v-if="loading" role="status">Loading recipients…</p>
    <p v-else-if="!rows.length">No recipients configured.</p>
    <div v-else class="table-responsive">
      <table class="table table-striped align-middle">
        <thead><tr><th>Name</th><th>Email</th><th>Department</th><th>Status</th><th>Financial reports</th><th>Action</th></tr></thead>
        <tbody>
          <tr v-for="row in rows" :key="row.id">
            <td>{{ row.name }}</td><td>{{ row.email }}</td><td>{{ row.department || '—' }}</td>
            <td>{{ row.isActive ? 'Active' : 'Inactive' }}</td>
            <td>{{ row.allowsFinancialReports ? 'Approved' : 'Not approved' }}</td>
            <td><button class="btn btn-sm btn-outline-primary" :disabled="saving || loading || sending || (row.allowsFinancialReports && !canApproveFinance)" @click="edit(row)">Edit</button>
              <button type="button" class="btn btn-sm btn-outline-secondary ms-2" :disabled="sending || saving || loading || !row.isActive || !emailEnabled" @click="sendTest(row)">Test email</button></td>
          </tr>
        </tbody>
      </table>
    </div>
  </section>
</template>
