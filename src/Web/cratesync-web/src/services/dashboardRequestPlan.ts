export type DashboardReportGroup = 'operations' | 'warehouse' | 'finance'

const operations = new Set(['trend', 'warehouse-sales', 'warehouse-collections', 'products', 'customers', 'logistics'])
const warehouse = new Set(['payment-methods', 'stock-age', 'outstanding-invoices', 'old-stock', 'deliveries', 'warehouse-summary'])

export function requiredReportGroups(reports: readonly string[]): DashboardReportGroup[] {
  const groups = new Set<DashboardReportGroup>()
  for (const report of reports) {
    if (report === 'executive') {
      groups.add('operations')
      groups.add('finance')
    } else if (operations.has(report)) {
      groups.add('operations')
    } else if (warehouse.has(report)) {
      groups.add('warehouse')
    } else if (report.startsWith('finance-')) {
      groups.add('finance')
    }
  }
  return [...groups]
}

// Compare only authorization-relevant capabilities, not the order of returned warehouses.
export function capabilitySignature(access: {
  tenantWide: boolean
  canViewCollections: boolean
  canViewOperations: boolean
  canViewFinancialPerformance: boolean
  warehouses: { id: string }[]
  administeredWarehouseIds?: string[] | null
}) {
  return JSON.stringify([
    access.tenantWide, access.canViewCollections, access.canViewOperations, access.canViewFinancialPerformance,
    access.warehouses.map(row => row.id).sort(),
    [...(access.administeredWarehouseIds ?? [])].sort(),
  ])
}
