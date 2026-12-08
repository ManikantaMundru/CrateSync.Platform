using CrateSync.Platform.Invoicing.Domain.Invoices;
using Microsoft.EntityFrameworkCore;

namespace CrateSync.Platform.Invoicing.Infrastructure.Persistence;

public sealed class InvoicingDbContext(DbContextOptions<InvoicingDbContext> options) : DbContext(options)
{
    public DbSet<CustomerInvoice> CustomerInvoices => Set<CustomerInvoice>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("invoicing");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(InvoicingDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
