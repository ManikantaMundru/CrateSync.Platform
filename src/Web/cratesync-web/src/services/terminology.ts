export const terminologyDefaults = {
  products: 'Products',
  warehouses: 'Warehouses',
  suppliers: 'Suppliers',
  customers: 'Customers',
  inboundShipments: 'Inbound Shipments',
  inventory: 'Inventory',
  sales: 'Sales',
  dashboard: 'Dashboard',
  finance: 'Finance',
  users: 'Users',
} as const

export type TerminologyKey = keyof typeof terminologyDefaults
export type TerminologyOverrides = Partial<Record<TerminologyKey, string>>

export function resolveTerminology(
  key: TerminologyKey,
  overrides?: TerminologyOverrides | null,
): string {
  return overrides?.[key]?.trim() || terminologyDefaults[key]
}
