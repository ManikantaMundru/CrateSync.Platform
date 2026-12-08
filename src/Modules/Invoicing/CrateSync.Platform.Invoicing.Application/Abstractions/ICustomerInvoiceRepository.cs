using CrateSync.Platform.Invoicing.Domain.Invoices;

namespace CrateSync.Platform.Invoicing.Application.Abstractions;

public interface ICustomerInvoiceRepository
{
    Task<CustomerInvoice?> GetByIdAsync(
        Guid tenantId, InvoiceId invoiceId, CancellationToken cancellationToken = default);

    void Add(CustomerInvoice invoice);
}
