import type { InjectionKey, Ref } from 'vue'

export type DashboardDisplayMode = 'chart' | 'table'
export type DashboardPeriod = 'month' | 'today' | 'last7' | 'last30' | 'custom'

export interface DashboardPreferences {
  version: 1
  report: string
  breakdown: string
  showBreakdown: boolean
  warehouseId: string
  currency: string
  period: DashboardPeriod
  from: string
  to: string
  displayMode: DashboardDisplayMode
}

export const dashboardDisplayModeKey: InjectionKey<Ref<DashboardDisplayMode>> = Symbol('dashboardDisplayMode')

export function preferenceKey(userId: string, tenantId: string, accessMode: string) {
  return 'cratesync:dashboard:v1:' + [userId, tenantId, accessMode].map(encodeURIComponent).join(':')
}

const periods: DashboardPeriod[] = ['month', 'today', 'last7', 'last30', 'custom']
const reportPattern = /^[a-z][a-z0-9-]{0,79}$/
const guidPattern = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i

function validDate(value: unknown): value is string {
  if (typeof value !== 'string' || !/^\d{4}-\d{2}-\d{2}$/.test(value)) return false
  const date = new Date(value + 'T00:00:00Z')
  return Number.isFinite(date.getTime()) && date.toISOString().slice(0, 10) === value && value >= '2000-01-01'
}

export function readPreferences(key: string): DashboardPreferences | null {
  try {
    const raw = localStorage.getItem(key)
    if (!raw || raw.length > 4096) return null
    const item = JSON.parse(raw) as Partial<DashboardPreferences> | null
    if (!item || item.version !== 1 || typeof item.report !== 'string' || !reportPattern.test(item.report) ||
      typeof item.breakdown !== 'string' || (item.breakdown !== '' && !reportPattern.test(item.breakdown)) ||
      typeof item.showBreakdown !== 'boolean' || typeof item.warehouseId !== 'string' ||
      (item.warehouseId !== '' && !guidPattern.test(item.warehouseId)) ||
      typeof item.currency !== 'string' || (item.currency !== '' && !/^[A-Z]{3}$/.test(item.currency)) ||
      !periods.includes(item.period as DashboardPeriod) ||
      (item.displayMode !== 'chart' && item.displayMode !== 'table')) return null
    if (item.period === 'custom' && (!validDate(item.from) || !validDate(item.to) ||
      item.from > item.to || Date.parse(item.to) - Date.parse(item.from) > 365 * 86_400_000)) return null
    return item as DashboardPreferences
  } catch {
    return null
  }
}

export function savePreferences(key: string, preferences: DashboardPreferences) {
  localStorage.setItem(key, JSON.stringify(preferences))
}

export function removePreferences(key: string) {
  localStorage.removeItem(key)
}

export function relativeDates(period: Exclude<DashboardPeriod, 'custom'>, timeZone: string, now = new Date()) {
  const parts = new Intl.DateTimeFormat('en-CA', {
    timeZone, year: 'numeric', month: '2-digit', day: '2-digit',
  }).formatToParts(now)
  const part = (type: string) => parts.find(value => value.type === type)?.value ?? ''
  const today = part('year') + '-' + part('month') + '-' + part('day')
  const start = new Date(today + 'T00:00:00Z')
  if (period === 'month') start.setUTCDate(1)
  else if (period === 'last7') start.setUTCDate(start.getUTCDate() - 6)
  else if (period === 'last30') start.setUTCDate(start.getUTCDate() - 29)
  return { from: start.toISOString().slice(0, 10), to: today }
}
