<script setup lang="ts">
import { computed, reactive, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { useTenantSettingsStore } from '@/stores/tenantSettings'
import { useAuthStore } from '@/stores/auth'
import ReportEmailSettingsPanel from './ReportEmailSettingsPanel.vue'
import TenantActivityPanel from './TenantActivityPanel.vue'
import FinanceSettingsPanel from './FinanceSettingsPanel.vue'
import TenantTerminologyPanel from './TenantTerminologyPanel.vue'
import TenantBrandingPanel from './TenantBrandingPanel.vue'
import TenantRegionalSettingsPanel from './TenantRegionalSettingsPanel.vue'

const route = useRoute()
const auth = useAuthStore()
const canViewActivity = computed(() => auth.me?.currentTenant?.accessMode === 'SuperAdmin' || auth.me?.currentTenant?.roles.includes('TenantOwner') === true)
const canManageFinance = computed(() => auth.me?.currentTenant?.accessMode === 'SuperAdmin' || auth.me?.currentTenant?.roles.includes('TenantOwner') === true || auth.me?.currentTenant?.roles.includes('Finance') === true)
const settingsStore = useTenantSettingsStore()
const activeTab = ref<'company' | 'regional' | 'branding' | 'terminology' | 'finance' | 'activity' | 'email'>('company')
const fields = [
  { key: 'legalName', label: 'Legal company name', maxLength: 200 },
  { key: 'registrationNumber', label: 'Registration number', maxLength: 100 },
  { key: 'taxNumber', label: 'Tax / VAT number', maxLength: 100 },
  { key: 'billingAddress', label: 'Billing address', maxLength: 500 },
  { key: 'email', label: 'Email', maxLength: 254 },
  { key: 'phone', label: 'Phone', maxLength: 50 },
  { key: 'brandColour', label: 'Brand colour (#RRGGBB)', maxLength: 7 },
] as const

type Field = typeof fields[number]['key']

const form = reactive<Record<Field, string>>({
  legalName: '',
  registrationNumber: '',
  taxNumber: '',
  billingAddress: '',
  email: '',
  phone: '',
  brandColour: '',
})

const organisationName = ref('')
const loading = ref(false)
const saving = ref(false)
const loaded = ref(false)
const error = ref('')
const success = ref('')
let requestVersion = 0

async function load() {
  const version = ++requestVersion
  loading.value = true
  loaded.value = false
  saving.value = false
  error.value = ''
  success.value = ''

  try {
    const settings = (await settingsStore.getSettings(String(route.params.tenantId))).company
    if (!settings) throw new Error('Company settings are not available.')
    if (version !== requestVersion)
      return

    organisationName.value = settings.name
    for (const field of fields)
      form[field.key] = settings[field.key] ?? ''

    loaded.value = true
  } catch (exception) {
    if (version === requestVersion)
      error.value = exception instanceof Error ? exception.message : 'Unable to load settings.'
  } finally {
    if (version === requestVersion)
      loading.value = false
  }
}

async function save() {
  if (!loaded.value || saving.value)
    return

  const version = requestVersion
  saving.value = true
  error.value = ''
  success.value = ''

  try {
    const payload = Object.fromEntries(
      fields.map(field => [field.key, form[field.key].trim() || null]),
    )

    await settingsStore.patch(String(route.params.tenantId), { company: payload })

    if (version === requestVersion) {
      success.value = 'Company settings saved.'
    }
  } catch (exception) {
    if (version === requestVersion)
      error.value = exception instanceof Error ? exception.message : 'Unable to save settings.'
  } finally {
    if (version === requestVersion)
      saving.value = false
  }
}

watch(() => route.params.tenantId, load, { immediate: true })
</script>

<template>
  <section>
    <h1 class="h3">Settings</h1>
    <p class="text-body-secondary">
      Manage the company information and branding used for future customer documents.
    </p>

    <nav class="nav nav-tabs mb-3" aria-label="Settings sections">
      <button type="button" class="nav-link" :class="{ active: activeTab === 'company' }" @click="activeTab = 'company'">Company profile</button>
      <button type="button" class="nav-link" :class="{ active: activeTab === 'regional' }" @click="activeTab = 'regional'">Regional settings</button>
      <button type="button" class="nav-link" :class="{ active: activeTab === 'branding' }" @click="activeTab = 'branding'">Branding</button>
      <button type="button" class="nav-link" :class="{ active: activeTab === 'terminology' }" @click="activeTab = 'terminology'">Terminology</button>
      <button v-if="canManageFinance" type="button" class="nav-link" :class="{ active: activeTab === 'finance' }" @click="activeTab = 'finance'">Finance</button>
      <button v-if="canViewActivity" type="button" class="nav-link" :class="{ active: activeTab === 'email' }" @click="activeTab = 'email'">Report email</button>
      <button v-if="canViewActivity" type="button" class="nav-link" :class="{ active: activeTab === 'activity' }" @click="activeTab = 'activity'">Activity history</button>
    </nav>
    <ReportEmailSettingsPanel v-if="activeTab === 'email' && canViewActivity" :key="String(route.params.tenantId) + ':' + auth.me?.userId" />
    <TenantActivityPanel v-if="activeTab === 'activity' && canViewActivity" :key="String(route.params.tenantId) + ':' + auth.me?.userId" />
    <FinanceSettingsPanel v-if="activeTab === 'finance' && canManageFinance" />
    <TenantTerminologyPanel v-if="activeTab === 'terminology'" />
    <TenantBrandingPanel v-if="activeTab === 'branding'" />
    <TenantRegionalSettingsPanel v-if="activeTab === 'regional'" />
    <div v-show="activeTab === 'company'">
    <div v-if="error" class="alert alert-danger" role="alert">{{ error }}</div>
    <div v-if="success" class="alert alert-success" role="status">{{ success }}</div>
    <p v-if="loading" role="status">Loading company settings…</p>
    <button v-else-if="!loaded" class="btn btn-outline-primary" @click="load">
      Retry
    </button>

    <form v-if="loaded" class="card" @submit.prevent="save">
      <div class="card-body">
        <h2 class="h5">{{ organisationName }}</h2>
        <div class="row g-3">
          <div
            v-for="field in fields"
            :key="field.key"
            :class="field.key === 'billingAddress' ? 'col-12' : 'col-12 col-md-6'"
          >
            <label :for="field.key" class="form-label">{{ field.label }}</label>
            <textarea
              v-if="field.key === 'billingAddress'"
              :id="field.key"
              v-model="form[field.key]"
              class="form-control"
              :maxlength="field.maxLength"
              :disabled="saving"
              rows="3"
            />
            <input
              v-else
              :id="field.key"
              v-model="form[field.key]"
              class="form-control"
              :type="field.key === 'email' ? 'email' : 'text'"
              :maxlength="field.maxLength"
              :disabled="saving"
            />
          </div>
        </div>
        <p class="form-text mt-3">
          All fields are optional. Upload your company logo in the Branding tab.
        </p>
        <button type="submit" class="btn btn-primary" :disabled="saving">
          {{ saving ? 'Saving…' : 'Save settings' }}
        </button>
      </div>
    </form>
    </div>
  </section>
</template>
