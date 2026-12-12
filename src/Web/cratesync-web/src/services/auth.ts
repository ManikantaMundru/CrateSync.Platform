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
  automaticSilentRenew: true,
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

function invalidateSession() {
  sessionVersion++
  renewal = null
}

userManager.events.addUserUnloaded(invalidateSession)

export const authService = {
  onUserUnloaded(callback: () => void): () => void {
    userManager.events.addUserUnloaded(callback)
    return () => userManager.events.removeUserUnloaded(callback)
  },

  get sessionVersion(): number {
    return sessionVersion
  },

  getUser(): Promise<User | null> {
    return userManager.getUser()
  },

  onUserLoaded(
    callback: (user: User) => void,
  ): () => void {
    userManager.events.addUserLoaded(callback)

    return () =>
      userManager.events.removeUserLoaded(
        callback,
      )
  },

  async getValidUser(): Promise<User | null> {
    const version = sessionVersion
    const user = await userManager.getUser()
    if (version !== sessionVersion) return null

    if (user && !user.expired && (user.expires_in ?? 0) > 30)
      return user

    if (!renewal) {
      const request = userManager.signinSilent()
        .catch(async () => {
          const current = await userManager.getUser()
          return current && !current.expired ? current : null
        })
        .then(current => version === sessionVersion ? current : null)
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

  login(returnPath = '/'): Promise<void> {
    invalidateSession()
    sessionStorage.setItem(
      postSessionPathKey,
      returnPath,
    )

    return userManager.signinRedirect()
  },

  async completeLogin(): Promise<User> {
    invalidateSession()
    const user =
      await userManager.signinRedirectCallback()

    return user
  },

  logout(): Promise<void> {
    invalidateSession()
    return userManager.signoutRedirect()
  },

  beginTenantSelection(
    tenantId: string,
    superAdmin: boolean,
    returnPath: string,
  ): void {
    invalidateSession()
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
