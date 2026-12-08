using CrateSync.Platform.Invoicing.Application.Abstractions;
using CrateSync.Platform.Invoicing.Domain.Invoices;
using CrateSync.Platform.Invoicing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CrateSync.Platform.Invoicing.Infrastructure.Repositories;

internal sealed class CustomerInvoiceRepository(InvoicingDbContext dbContext) : ICustomerInvoiceRepository
{
    public Task<CustomerInvoice?> GetByIdAsync(
        Guid tenantId, InvoiceId invoiceId, CancellationToken cancellationToken = default) =>
        dbContext.CustomerInvoices.Include(invoice => invoice.Lines)
            .SingleOrDefaultAsync(invoice => invoice.TenantId == tenantId && invoice.Id == invoiceId,
                cancellationToken);

    public void Add(CustomerInvoice invoice) => dbContext.CustomerInvoices.Add(invoice);
}
