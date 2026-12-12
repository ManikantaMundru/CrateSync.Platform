import { computed, ref } from 'vue'
import { defineStore } from 'pinia'
import type { User } from 'oidc-client-ts'
import { apiFetch } from '@/services/api'
import { authService } from '@/services/auth'
import type { MeResponse } from '@/types/me'

export const useAuthStore =
  defineStore('auth', () => {
    const user = ref<User | null>(null)
    const me = ref<MeResponse | null>(null)
    const initialized = ref(false)
    const loading = ref(false)


    let initializeRequest: Promise<void> | null = null
    let meRequest: Promise<void> | null = null
    let meVersion = -1
    let generation = 0

    function clearSession() {
      generation++
      meRequest = null
      initializeRequest = null
      me.value = null
      user.value = null
      initialized.value = false
      loading.value = false
    }

    authService.onUserUnloaded(clearSession)

    authService.onUserLoaded(
      (loadedUser) => {
        if (user.value && user.value.profile.sub !== loadedUser.profile.sub)
          clearSession()
        user.value = loadedUser
      },
    )

    const isAuthenticated = computed(
      () =>
        user.value !== null &&
        !user.value.expired,
    )

    const isSuperAdmin = computed(
      () =>
        me.value?.platform.role ===
        'SuperAdmin',
    )

    function initialize(): Promise<void> {
      if (initializeRequest) return initializeRequest
      if (initialized.value) return Promise.resolve()

      const current = generation
      loading.value = true
      const request = (async () => {
        const stored = await authService.getUser()
        if (current !== generation) return
        user.value = stored
        if (stored && !stored.expired)
          await refreshMe()
        if (current === generation)
          initialized.value = true
      })().finally(() => {
        if (initializeRequest === request) {
          initializeRequest = null
          loading.value = false
        }
      })
      initializeRequest = request
      return request
    }

    function refreshMe(): Promise<void> {
      const version = authService.sessionVersion
      if (meRequest && meVersion === version) return meRequest

      const current = generation
      const request = apiFetch<MeResponse>('/api/me').then(result => {
        if (current !== generation || version !== authService.sessionVersion)
          return
        if (user.value?.profile.sub !== result.userId)
          throw new Error('Authenticated user context changed.')
        me.value = result
      }).finally(() => {
        if (meRequest === request) meRequest = null
      })
      meVersion = version
      meRequest = request
      return request
    }

    async function completeLogin() {
      clearSession()
      const current = generation
      user.value = await authService.completeLogin()
      if (current !== generation) return
      await refreshMe()
      if (current === generation)
        initialized.value = true
    }

    function login(returnPath = '/') {
      return authService.login(returnPath)
    }

    function logout() {
      clearSession()
      return authService.logout()
    }

    function selectTenant(
      tenantId: string,
      returnPath: string,
      asSuperAdmin = false,
    ) {
      authService.beginTenantSelection(
        tenantId,
        asSuperAdmin,
        returnPath,
      )
    }

    function exitTenant(
      returnPath = '/',
    ) {
      authService.exitTenant(returnPath)
    }

    return {
      user,
      me,
      loading,
      initialized,
      isAuthenticated,
      isSuperAdmin,
      initialize,
      refreshMe,
      completeLogin,
      login,
      logout,
      selectTenant,
      exitTenant,
    }
  })
