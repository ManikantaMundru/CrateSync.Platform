import { appConfig } from '@/config'
import { authService } from '@/services/auth'

export async function apiResponse(
  path: string,
  init?: RequestInit,
  allowNotFound = false,
): Promise<Response> {
  const version = authService.sessionVersion
  const user =
    await authService.getValidUser()

  if (!user || user.expired || version !== authService.sessionVersion) {
    throw new Error(
      'No valid access token is available.',
    )
  }

  return sendAuthenticated(path, user.access_token, version, init, allowNotFound)
}

async function sendAuthenticated(
  path: string,
  token: string,
  version: number,
  init?: RequestInit,
  allowNotFound = false,
): Promise<Response> {
  const response = await fetch(
    `${appConfig.apiBaseUrl}${path}`,
    {
      ...init,
      headers: {
        Accept: 'application/json',
        Authorization:
          `Bearer ${token}`,
        ...(init?.headers ?? {}),
      },
    },
  )

  if (response.status === 401) {
    await authService.handleUnauthorized(version, token)
    throw new Error('Your session has expired. Please sign in again.')
  }

  if (!response.ok && !(allowNotFound && response.status === 404)) {
    const problem =
      await response
        .json()
        .catch(() => null)

    const detail =
      problem?.detail ??
      problem?.title ??
      `Request failed with status ${response.status}.`

    throw new Error(detail)
  }

  return response
}

// Share only explicitly opted-in, in-flight reference reads. No completed
// response cache: mutations and subsequent navigations still read fresh data.
const referencePaths = new Set(['/api/Warehouse'])
const referenceRequests = new Map<string, Promise<unknown>>()

export async function apiReference<T>(path: string): Promise<T> {
  if (!referencePaths.has(path))
    throw new Error('Unsupported reference-data path.')

  const version = authService.sessionVersion
  const user = await authService.getValidUser()
  if (!user || user.expired || version !== authService.sessionVersion)
    throw new Error('No valid access token is available.')

  // Token identity isolates all tenant and permission contexts, including
  // automatic renewal. Never persist or log this key.
  const key = JSON.stringify([version, user.access_token, path])
  const existing = referenceRequests.get(key)
  if (existing) return existing as Promise<T>

  const request = sendAuthenticated(path, user.access_token, version)
    .then(response => response.json() as Promise<T>)
    .then(result => {
    if (version !== authService.sessionVersion)
      throw new Error('Reference-data session changed.')
    return result
  }).finally(() => {
    if (referenceRequests.get(key) === request) referenceRequests.delete(key)
  })
  referenceRequests.set(key, request)
  return request
}

export async function apiFetch<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await apiResponse(path, init)
  if (response.status === 204)
    return undefined as T

  return response.json() as Promise<T>
}
