export interface FinanceSettings {
  defaultPaymentTermsDays: number | null
  sequentialInvoices: boolean
  sequentialCreditNotes: boolean
  invoicePrefix: string
  creditNotePrefix: string
  numberFormat: 'Simple' | 'Year' | 'Month'
  defaultTaxRate: number | null
  taxInclusivePricing: boolean
  bankDetails: string | null
  paymentInstructions: string | null
  invoiceFooter: string | null
}
