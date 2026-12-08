<script setup lang="ts">
import { onBeforeUnmount, reactive, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { apiFetch } from '@/services/api'
import { useTenantSettingsStore } from '@/stores/tenantSettings'
import {
  terminologyDefaults,
  resolveTerminology,
  type TerminologyKey,
  type TerminologyOverrides,
} from '@/services/terminology'

const route = useRoute()
const store = useTenantSettingsStore()
const keys = Object.keys(terminologyDefaults) as TerminologyKey[]
const form = reactive<Partial<Record<TerminologyKey, string>>>({})
const loading = ref(false)
const loaded = ref(false)
const saving = ref(false)
const error = ref('')
const success = ref('')
let version = 0

function reset() {
  for (const key of keys)
    form[key] = ''

  success.value = ''
}

async function load() {
  const request = ++version
  loading.value = true
  loaded.value = false
  saving.value = false
  error.value = ''
  reset()

  try {
    const result = await apiFetch<TerminologyOverrides>('/api/tenant/settings/terminology')
    if (request !== version)
      return

    for (const key of keys)
      form[key] = result[key] ?? ''

    loaded.value = true
  } catch (exception) {
    if (request === version)
      error.value = exception instanceof Error ? exception.message : 'Unable to load terminology.'
  } finally {
    if (request === version)
      loading.value = false
  }
}

async function save() {
  if (!loaded.value || saving.value)
    return

  const request = version
  const tenantId = String(route.params.tenantId)
  saving.value = true
  error.value = ''
  success.value = ''

  try {
    const labels = Object.fromEntries(
      keys.map(key => [key, form[key]?.trim() || null]),
    )
    await apiFetch<void>('/api/tenant/settings/terminology', {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(labels),
    })

    if (request !== version)
      return

    success.value = 'Terminology saved.'
    try {
      await store.load(tenantId, true)
    } catch {
      if (request === version)
        error.value = 'Saved, but navigation could not refresh. Reload the page.'
    }
  } catch (exception) {
    if (request === version)
      error.value = exception instanceof Error ? exception.message : 'Unable to save terminology.'
  } finally {
    if (request === version)
      saving.value = false
  }
}

watch(() => route.params.tenantId, load, { immediate: true })
onBeforeUnmount(() => { version++ })
</script>

<template>
  <div>
    <div v-if="error" class="alert alert-danger" role="alert">{{ error }}</div>
    <div v-if="success" class="alert alert-success" role="status">{{ success }}</div>
    <p v-if="loading" role="status">Loading terminology…</p>
    <button v-else-if="!loaded" type="button" class="btn btn-outline-primary" @click="load">
      Retry
    </button>

    <form v-if="loaded" class="card" @submit.prevent="save">
      <div class="card-body">
        <h2 class="h5">Custom terminology</h2>
        <p class="text-body-secondary">
          Rename navigation labels to match your business. Leave a field blank to use the default.
          Routes, permissions and business rules are unchanged.
        </p>

        <div class="row g-3">
          <div class="col-12 col-lg-8">
            <div v-for="key in keys" :key="key" class="row align-items-center mb-3">
              <label :for="'term-' + key" class="col-sm-5 col-form-label">
                {{ terminologyDefaults[key] }}
              </label>
              <div class="col-sm-7">
                <input
                  :id="'term-' + key"
                  v-model="form[key]"
                  class="form-control"
                  :placeholder="terminologyDefaults[key]"
                  maxlength="40"
                  :disabled="saving"
                />
              </div>
            </div>
          </div>

          <div class="col-12 col-lg-4">
            <div class="border rounded p-3">
              <h3 class="h6">Navigation preview</h3>
              <ul class="list-unstyled mb-0">
                <li v-for="key in keys" :key="key" class="py-2 text-break">
                  {{ resolveTerminology(key, form) }}
                </li>
              </ul>
            </div>
          </div>
        </div>

        <div class="d-flex flex-wrap gap-2">
          <button type="submit" class="btn btn-primary" :disabled="saving">
            {{ saving ? 'Saving…' : 'Save terminology' }}
          </button>
          <button type="button" class="btn btn-outline-secondary" :disabled="saving" @click="reset">
            Reset to defaults
          </button>
        </div>
        <p class="form-text mt-2">Reset changes the form only. Save to apply the defaults.</p>
      </div>
    </form>
  </div>
</template>
