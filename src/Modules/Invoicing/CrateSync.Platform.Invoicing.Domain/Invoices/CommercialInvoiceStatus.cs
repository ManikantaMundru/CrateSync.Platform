namespace CrateSync.Platform.Invoicing.Domain.Invoices;

// Settlement status belongs to Finance, not to the commercial document.
public enum CommercialInvoiceStatus
{
    Issued = 1,
    Void = 2
}
