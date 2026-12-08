import { appConfig } from '@/config'
import { authService } from '@/services/auth'

export async function apiResponse(
  path: string,
  init?: RequestInit,
  allowNotFound = false,
): Promise<Response> {
  const user =
    await authService.getValidUser()

  if (!user || user.expired) {
    throw new Error(
      'No valid access token is available.',
    )
  }

  const response = await fetch(
    `${appConfig.apiBaseUrl}${path}`,
    {
      ...init,
      headers: {
        Accept: 'application/json',
        Authorization:
          `Bearer ${user.access_token}`,
        ...(init?.headers ?? {}),
      },
    },
  )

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

export async function apiFetch<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await apiResponse(path, init)
  if (response.status === 204)
    return undefined as T

  return response.json() as Promise<T>
}
