<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref } from 'vue'
import { apiFetch } from '@/services/api'

interface EmailSettings {
  enabled: boolean
  platformEnabled: boolean
  effectiveEnabled: boolean
}

const settings = ref<EmailSettings | null>(null)
const enabled = ref(false)
const busy = ref(false)
const error = ref('')
const notice = ref('')
let request: AbortController | undefined

async function load() {
  request?.abort()
  const controller = new AbortController()
  request = controller
  busy.value = true
  error.value = ''
  notice.value = ''
  settings.value = null
  try {
    const data = await apiFetch<EmailSettings>('/api/tenant/settings/report-email', { signal: controller.signal })
    if (!controller.signal.aborted) {
      settings.value = data
      enabled.value = data.enabled
    }
  } catch (exception) {
    if (!controller.signal.aborted)
      error.value = exception instanceof Error ? exception.message : 'Unable to load email settings.'
  } finally {
    if (request === controller) busy.value = false
  }
}

async function save() {
  if (!settings.value || busy.value) return
  request?.abort()
  const controller = new AbortController()
  request = controller
  busy.value = true
  error.value = ''
  notice.value = ''
  try {
    const data = await apiFetch<EmailSettings>('/api/tenant/settings/report-email', {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ enabled: enabled.value }),
      signal: controller.signal,
    })
    if (!controller.signal.aborted) {
      settings.value = data
      enabled.value = data.enabled
      notice.value = 'Report email settings saved.'
    }
  } catch (exception) {
    if (!controller.signal.aborted)
      error.value = exception instanceof Error ? exception.message : 'Unable to save email settings.'
  } finally {
    if (request === controller) busy.value = false
  }
}

onMounted(load)
onBeforeUnmount(() => { request?.abort() })
</script>

<template>
  <section class="card">
    <div class="card-body">
      <h2 class="h5">Report email delivery</h2>
      <p class="text-body-secondary">Control report emails for this organisation. Reports and Excel downloads remain available when email is disabled.</p>
      <div v-if="error" class="alert alert-danger" role="alert">{{ error }}</div>
      <div v-if="notice" class="alert alert-success" role="status">{{ notice }}</div>
      <p v-if="busy && !settings" role="status">Loading email settings…</p>
      <button v-else-if="!settings" class="btn btn-outline-primary" @click="load">Retry</button>
      <form v-if="settings" @submit.prevent="save">
        <div class="form-check form-switch mb-3">
          <input id="report-email-enabled" v-model="enabled" class="form-check-input" type="checkbox" :disabled="busy">
          <label for="report-email-enabled" class="form-check-label">Enable report email delivery</label>
        </div>
        <p>Current delivery status: <strong>{{ settings.effectiveEnabled ? 'Enabled' : 'Disabled' }}</strong></p>
        <p v-if="!settings.platformEnabled" class="text-body-secondary">Platform email delivery is disabled. Server configuration must also be enabled before email can be sent.</p>
        <p class="form-text">Disabling prevents new test email sends. Emails already submitted to SMTP cannot be recalled.</p>
        <button type="submit" class="btn btn-primary" :disabled="busy || enabled === settings.enabled">{{ busy ? 'Saving…' : 'Save settings' }}</button>
      </form>
    </div>
  </section>
</template>
