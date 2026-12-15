const idleTimeoutMinutes = Number(import.meta.env.VITE_IDLE_TIMEOUT_MINUTES ?? 2)

export const appConfig = {
  idleTimeoutMs: Number.isFinite(idleTimeoutMinutes) && idleTimeoutMinutes > 0
    ? Math.min(idleTimeoutMinutes, 1440) * 60_000
    : 120_000,
  apiBaseUrl:
    import.meta.env.VITE_API_BASE_URL ??
    'https://localhost:7038',
  identityAuthority:
    import.meta.env.VITE_IDENTITY_AUTHORITY ??
    'https://localhost:7201',
}
