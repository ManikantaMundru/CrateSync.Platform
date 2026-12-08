<script setup lang="ts">
import { reactive, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { apiFetch } from '@/services/api'
import { useTenantSettingsStore } from '@/stores/tenantSettings'

const route = useRoute()
const store = useTenantSettingsStore()
const fields = [
  { key: 'baseCurrency', label: 'Base currency (ISO code)', placeholder: 'INR, ZAR, USD', maxLength: 3 },
  { key: 'countryCode', label: 'Country (ISO code)', placeholder: 'IN, ZA, US', maxLength: 2 },
  { key: 'locale', label: 'Locale', placeholder: 'en-IN, en-ZA', maxLength: 35 },
  { key: 'timeZone', label: 'Timezone', placeholder: 'Asia/Kolkata, Africa/Johannesburg', maxLength: 100 },
  { key: 'dateFormat', label: 'Date format', placeholder: '', maxLength: 20 },
] as const

type Field = typeof fields[number]['key']
const form = reactive<Record<Field, string>>({
  baseCurrency: '',
  countryCode: '',
  locale: '',
  timeZone: '',
  dateFormat: '',
})
const loading = ref(false)
const loaded = ref(false)
const saving = ref(false)
const error = ref('')
const success = ref('')
let version = 0

async function load() {
  const request = ++version
  loading.value = true
  loaded.value = false
  saving.value = false
  error.value = ''
  success.value = ''
  try {
    const result = await apiFetch<Record<Field, string | null>>('/api/tenant/settings/regional')
    if (request !== version)
      return

    for (const field of fields)
      form[field.key] = result[field.key] ?? ''

    loaded.value = true
  } catch (exception) {
    if (request === version)
      error.value = exception instanceof Error ? exception.message : 'Unable to load settings.'
  } finally {
    if (request === version)
      loading.value = false
  }
}

async function save() {
  if (!loaded.value || saving.value)
    return

  const request = version
  saving.value = true
  error.value = ''
  success.value = ''
  try {
    await apiFetch<void>('/api/tenant/settings/regional', {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(Object.fromEntries(
        fields.map(field => [field.key, form[field.key].trim() || null]),
      )),
    })

    if (request === version) {
      success.value = 'Regional settings saved.'
      void store.load(String(route.params.tenantId), true).catch(() => {})
    }
  } catch (exception) {
    if (request === version)
      error.value = exception instanceof Error ? exception.message : 'Unable to save settings.'
  } finally {
    if (request === version)
      saving.value = false
  }
}

watch(() => route.params.tenantId, load, { immediate: true })
</script>

<template>
  <div>
    <div v-if="error" class="alert alert-danger" role="alert">{{ error }}</div>
    <div v-if="success" class="alert alert-success" role="status">{{ success }}</div>
    <p v-if="loading" role="status">Loading regional settings…</p>
    <button v-else-if="!loaded" type="button" class="btn btn-outline-primary" @click="load">Retry</button>

    <form v-if="loaded" class="card" @submit.prevent="save">
      <div class="card-body">
        <h2 class="h5">Regional preferences</h2>
        <p class="text-body-secondary">
          These preferences are optional. Changing them does not convert existing transaction amounts.
        </p>
        <div class="row g-3">
          <div v-for="field in fields" :key="field.key" class="col-12 col-md-6">
            <label :for="field.key" class="form-label">{{ field.label }}</label>
            <select
              v-if="field.key === 'dateFormat'"
              :id="field.key"
              v-model="form[field.key]"
              class="form-select"
              :disabled="saving"
            >
              <option value="">Not configured</option>
              <option v-for="format in ['dd/MM/yyyy', 'yyyy-MM-dd', 'MM/dd/yyyy', 'yyyy/MM/dd']" :key="format">
                {{ format }}
              </option>
            </select>
            <input
              v-else
              :id="field.key"
              v-model="form[field.key]"
              class="form-control"
              :placeholder="field.placeholder"
              :maxlength="field.maxLength"
              :disabled="saving"
            />
          </div>
        </div>
        <button type="submit" class="btn btn-primary mt-3" :disabled="saving">
          {{ saving ? 'Saving…' : 'Save settings' }}
        </button>
      </div>
    </form>
  </div>
</template>
