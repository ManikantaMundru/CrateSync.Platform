import { defineStore } from 'pinia'
import { ref, watch } from 'vue'
import { apiFetch } from '@/services/api'
import { useAuthStore } from '@/stores/auth'
import { resolveTerminology, type TerminologyKey, type TerminologyOverrides } from '@/services/terminology'
import type { TenantSettingsResponse, TenantSettingsPatch } from '@/services/tenantSettings'

export interface TenantPreferences {
  tenantId: string
  baseCurrency: string | null
  countryCode: string | null
  locale: string | null
  timeZone: string | null
  dateFormat: string | null
  brandColour: string | null
  terminology: TerminologyOverrides
}

export const useTenantSettingsStore = defineStore('tenantSettings', () => {
  const auth = useAuthStore()
  const preferences = ref<TenantPreferences | null>(null)
  const settings = ref<TenantSettingsResponse | null>(null)
  let version = 0
  let pending: Promise<TenantSettingsResponse> | null = null
  let pendingTenant = ''
  let settingsExpiresAt = 0
  let preferencesExpiresAt = 0
  const ttlMs = 60_000

  function clear() {
    version++
    settingsExpiresAt = 0
    preferencesExpiresAt = 0
    preferences.value = null
    settings.value = null
    pending = null
    pendingTenant = ''
    pendingPreferences = null
  }

  function isCurrent(tenantId: string) {
    return auth.isAuthenticated && auth.me?.currentTenant?.tenantId.toLowerCase() === tenantId.toLowerCase()
  }

  async function getSettings(tenantId: string, force = false): Promise<TenantSettingsResponse> {
    if (!isCurrent(tenantId)) throw new Error('Tenant context changed.')
    if (!force && Date.now() < settingsExpiresAt && settings.value?.tenantId.toLowerCase() === tenantId.toLowerCase())
      return settings.value
    if (!force && pending && pendingTenant === tenantId) return pending

    const request = ++version
    const promise = apiFetch<TenantSettingsResponse>('/api/tenant/settings/all').then(result => {
      if (request !== version || !isCurrent(tenantId) || result.tenantId.toLowerCase() !== tenantId.toLowerCase())
        throw new Error('Tenant settings request is no longer current.')
      settings.value = result
      settingsExpiresAt = Date.now() + ttlMs
      preferencesExpiresAt = settingsExpiresAt
      preferences.value = {
        tenantId: result.tenantId,
        ...result.regional,
        brandColour: result.branding.brandColour,
        terminology: result.terminology,
      }
      return result
    }).finally(() => {
      if (request === version) {
        pending = null
        pendingTenant = ''
      }
    })
    pending = promise
    pendingTenant = tenantId
    return promise
  }

  // Application startup needs only safe display preferences, not company or finance data.
  let pendingPreferences: Promise<void> | null = null
  async function load(tenantId: string, force = false) {
    if (!isCurrent(tenantId)) return
    if (!force && Date.now() < preferencesExpiresAt && preferences.value?.tenantId.toLowerCase() === tenantId.toLowerCase()) return
    if (!force && pendingPreferences) return pendingPreferences
    const request = version
    const promise = apiFetch<TenantPreferences>('/api/tenant/preferences').then(result => {
      if (request === version && isCurrent(tenantId) && result.tenantId.toLowerCase() === tenantId.toLowerCase()) {
        preferences.value = result
        preferencesExpiresAt = Date.now() + ttlMs
      }
    }).finally(() => {
      if (pendingPreferences === promise) pendingPreferences = null
    })
    pendingPreferences = promise
    return promise
  }

  async function patch(tenantId: string, changes: TenantSettingsPatch) {
    if (!isCurrent(tenantId)) throw new Error('Tenant context changed.')
    const request = version
    await apiFetch<void>('/api/tenant/settings', {
      method: 'PATCH',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(changes),
    })
    if (request !== version || !isCurrent(tenantId)) return
    // Invalidate the shared snapshot, then load normalized values once.
    settings.value = null
    settingsExpiresAt = 0
    preferencesExpiresAt = 0
    await getSettings(tenantId, true)
  }

  watch(() => [auth.isAuthenticated, auth.me?.userId, auth.me?.currentTenant?.tenantId,
    auth.me?.currentTenant?.accessMode, auth.me?.currentTenant?.roles.join('|'),
    auth.me?.currentTenant?.warehouses.map(w => `${w.warehouseId}:${w.role}`).sort().join('|')], clear, { flush: 'sync' })

  function terminology(key: TerminologyKey) {
    return resolveTerminology(key, preferences.value?.terminology)
  }

  return { preferences, settings, clear, load, getSettings, patch, terminology }
})
