import type { FinanceSettings } from './financeSettings'
import type { TerminologyOverrides } from './terminology'

export interface CompanySettings {
  name: string
  legalName: string | null
  registrationNumber: string | null
  taxNumber: string | null
  billingAddress: string | null
  email: string | null
  phone: string | null
  logoUrl: string | null
  brandColour: string | null
}

export interface RegionalSettings {
  baseCurrency: string | null
  countryCode: string | null
  locale: string | null
  timeZone: string | null
  dateFormat: string | null
}

export interface TenantSettingsResponse {
  tenantId: string
  company?: CompanySettings
  regional: RegionalSettings
  branding: { brandColour: string | null }
  terminology: TerminologyOverrides
  finance?: FinanceSettings
  canManageTenant: boolean
  canManageFinance: boolean
}

export interface TenantSettingsPatch {
  company?: Partial<Omit<CompanySettings, 'name'>>
  regional?: Partial<RegionalSettings>
  terminology?: Record<string, string | null>
  finance?: Partial<FinanceSettings>
}
