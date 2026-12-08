import { defineStore } from 'pinia'
import { ref } from 'vue'
import { apiFetch } from '@/services/api'

export interface TenantPreferences {
  tenantId: string
  baseCurrency: string | null
  countryCode: string | null
  locale: string | null
  timeZone: string | null
  dateFormat: string | null
  brandColour: string | null
}

export const useTenantSettingsStore = defineStore('tenantSettings', () => {
  const preferences = ref<TenantPreferences | null>(null)
  let version = 0

  function clear() {
    version++
    preferences.value = null
  }

  async function load(tenantId: string, force = false) {
    if (!force && preferences.value?.tenantId === tenantId)
      return

    clear()
    const request = version
    const result = await apiFetch<TenantPreferences>('/api/tenant/preferences')

    if (request === version && result.tenantId.toLowerCase() === tenantId.toLowerCase())
      preferences.value = result
  }

  return { preferences, clear, load }
})
