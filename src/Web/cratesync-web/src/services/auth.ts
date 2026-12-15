import {
  UserManager,
  WebStorageStateStore,
  type User,
} from 'oidc-client-ts'
import { appConfig } from '@/config'

const postSessionPathKey =
  'cratesync:post-session-path'

const userManager = new UserManager({
  authority: appConfig.identityAuthority,
  client_id: 'cratesync.web',
  redirect_uri: `${window.location.origin}/auth/callback`,
  post_logout_redirect_uri: `${window.location.origin}/`,
  response_type: 'code',
  scope:
    'openid profile email cratesync.identity cratesync.api',
  // All automatic and request-triggered renewals share the same promise.
  automaticSilentRenew: false,
  accessTokenExpiringNotificationTimeInSeconds: 30,
  silent_redirect_uri:
    `${window.location.origin}/auth/silent-callback`,
  monitorSession: true,
  loadUserInfo: false,
  userStore: new WebStorageStateStore({
    store: window.sessionStorage,
  }),
})

let renewal: Promise<User | null> | null = null
let sessionVersion = 0
let endingSession: Promise<void> | null = null
let idleTimer: number | undefined
let trackingIdle = false

const lastActivityKey = 'cratesync:last-activity'
const endedSessionKey = 'cratesync:session-ended'
const isTopLevel = window.self === window.top

function lastActivity(): number {
  return Number(sessionStorage.getItem(lastActivityKey)) || 0
}

function stopIdleTracking() {
  trackingIdle = false
  window.clearTimeout(idleTimer)
  idleTimer = undefined
  sessionStorage.removeItem(lastActivityKey)
}

function endSession(): Promise<void> {
  if (endingSession) return endingSession

  invalidateSession()
  stopIdleTracking()
  sessionStorage.setItem(endedSessionKey, 'true')

  // signoutRedirect also clears the stored OIDC user and ends the IdentityServer
  // session. If end-session navigation fails, force a fresh interactive login.
  endingSession = Promise.resolve()
    .then(() => userManager.signoutRedirect())
    .catch(async () => {
      await userManager.removeUser()
      await userManager.signinRedirect({ prompt: 'login' })
    })
    .catch(error => {
      endingSession = null
      throw error
    })

  return endingSession
}

function expireSession() {
  void endSession().catch(() => {
    console.warn('Unable to redirect to sign in. Refresh the page to try again.')
  })
}

function checkIdle(): boolean {
  if (!trackingIdle) return false

  if (Date.now() - lastActivity() < appConfig.idleTimeoutMs) return false

  expireSession()
  return true
}

function scheduleIdleCheck() {
  window.clearTimeout(idleTimer)
  if (!trackingIdle || checkIdle()) return

  idleTimer = window.setTimeout(
    scheduleIdleCheck,
    Math.max(1, appConfig.idleTimeoutMs - (Date.now() - lastActivity())),
  )
}

function startIdleTracking() {
  if (!isTopLevel || endingSession || trackingIdle || sessionStorage.getItem(endedSessionKey)) return

  if (!lastActivity()) sessionStorage.setItem(lastActivityKey, String(Date.now()))
  trackingIdle = true
  scheduleIdleCheck()
}

function recordActivity(event: Event) {
  if (!event.isTrusted || !trackingIdle || checkIdle()) return

  // Throttle frequent pointer events; API calls and silent renewals do not
  // count as interaction. Check the deadline before recording new activity.
  if (Date.now() - lastActivity() < 1000) return

  sessionStorage.setItem(lastActivityKey, String(Date.now()))
  scheduleIdleCheck()
}

if (isTopLevel) {
  for (const event of ['pointerdown', 'pointermove', 'keydown', 'wheel', 'touchstart']) {
    window.addEventListener(event, recordActivity, { passive: true })
  }
  document.addEventListener('visibilitychange', () => {
    if (!document.hidden) scheduleIdleCheck()
  })
  window.addEventListener('focus', scheduleIdleCheck)
}

function invalidateSession() {
  sessionVersion++
  renewal = null
}

userManager.events.addUserUnloaded(() => {
  invalidateSession()
  stopIdleTracking()
})

userManager.events.addUserLoaded(startIdleTracking)

if (isTopLevel) {
  const renew = () => {
    if (!trackingIdle || endingSession || checkIdle()) return
    void authService.getValidUser().catch(() => expireSession())
  }

  userManager.events.addAccessTokenExpiring(renew)
  userManager.events.addAccessTokenExpired(renew)
  userManager.events.addUserSignedOut(() => {
    if (trackingIdle) expireSession()
  })
}

export const authService = {
  onUserUnloaded(callback: () => void): () => void {
    userManager.events.addUserUnloaded(callback)
    return () => userManager.events.removeUserUnloaded(callback)
  },

  get sessionVersion(): number {
    return sessionVersion
  },

  getUser(): Promise<User | null> {
    return this.getValidUser()
  },

  onUserLoaded(
    callback: (user: User) => void,
  ): () => void {
    const onLoaded = (user: User) => {
      if (!endingSession) callback(user)
    }
    userManager.events.addUserLoaded(onLoaded)

    return () =>
      userManager.events.removeUserLoaded(onLoaded)
  },

  async getValidUser(): Promise<User | null> {
    if (endingSession || checkIdle()) return null

    // A late silent renewal must not restore a logged-out session after the
    // end-session redirect returns to the SPA.
    if (sessionStorage.getItem(endedSessionKey)) {
      await userManager.removeUser()
      return null
    }

    const version = sessionVersion
    const user = await userManager.getUser()
    if (version !== sessionVersion || !user) return null

    startIdleTracking()
    if (endingSession || checkIdle()) return null

    if (!user.expired && (user.expires_in ?? 0) > 30)
      return user

    if (!renewal) {
      const request = userManager.signinSilent()
        .catch(async () => {
          const current = await userManager.getUser()
          return current && !current.expired ? current : null
        })
        .then(current => {
          if (version !== sessionVersion || endingSession || checkIdle()) return null
          if (!current || current.expired) {
            expireSession()
            return null
          }
          return current
        })
        .finally(() => {
          if (renewal === request) renewal = null
        })
      renewal = request
    }

    return renewal
  },

  async completeSilentLogin(): Promise<void> {
    await userManager.signinSilentCallback()
  },

  async handleUnauthorized(version: number, token: string): Promise<void> {
    if (endingSession || version !== sessionVersion) return

    const current = await userManager.getUser()
    if (version !== sessionVersion || current?.access_token !== token) return

    expireSession()
  },

  login(returnPath = '/'): Promise<void> {
    if (endingSession) return endingSession
    invalidateSession()
    sessionStorage.setItem(
      postSessionPathKey,
      returnPath,
    )

    return userManager.signinRedirect(
      sessionStorage.getItem(endedSessionKey) ? { prompt: 'login' } : undefined,
    )
  },

  async completeLogin(): Promise<User> {
    invalidateSession()
    stopIdleTracking()
    sessionStorage.removeItem(endedSessionKey)
    const user =
      await userManager.signinRedirectCallback()

    return user
  },

  logout(): Promise<void> {
    return endSession()
  },

  beginTenantSelection(
    tenantId: string,
    superAdmin: boolean,
    returnPath: string,
  ): void {
    invalidateSession()
    stopIdleTracking()
    sessionStorage.setItem(
      postSessionPathKey,
      returnPath,
    )

    const callback =
      `${window.location.origin}/auth/session-changed`

    const page = superAdmin
      ? '/Account/EnterTenant'
      : '/Account/SelectTenant'

    const url = new URL(
      page,
      appConfig.identityAuthority,
    )

    url.searchParams.set(
      'SelectedTenantId',
      tenantId,
    )

    url.searchParams.set(
      'ReturnUrl',
      callback,
    )

    window.location.assign(url)
  },

  exitTenant(returnPath = '/'): void {
    invalidateSession()
    stopIdleTracking()
    sessionStorage.setItem(
      postSessionPathKey,
      returnPath,
    )

    const callback =
      `${window.location.origin}/auth/session-changed`

    const url = new URL(
      '/Account/ExitTenant',
      appConfig.identityAuthority,
    )

    url.searchParams.set(
      'ReturnUrl',
      callback,
    )

    window.location.assign(url)
  },

  refreshAfterSessionChange(): Promise<void> {
    invalidateSession()
    return userManager.signinRedirect()
  },

  consumeReturnPath(): string {
    const path =
      sessionStorage.getItem(
        postSessionPathKey,
      ) ?? '/'

    sessionStorage.removeItem(
      postSessionPathKey,
    )

    return path
  },
}
