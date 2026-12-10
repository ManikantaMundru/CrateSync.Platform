using CrateSync.Platform.Documents.QuestPdf;
using CrateSync.Platform.Finance.Contracts;
using CrateSync.Platform.Finance.Application.Receivables.IssueCreditNote;
using CrateSync.Platform.Finance.Application.Receivables.RecordCustomerRefund;
using CrateSync.Platform.Finance.Application.Credit;
using CrateSync.Platform.Finance.Application.CashFlow;
using CrateSync.Platform.Finance.Application.Profitability;
using CrateSync.Platform.Finance.Application.Abstractions;
using CrateSync.Platform.Finance.Application.Receivables.Documents;
using CrateSync.Platform.Finance.Infrastructure.Documents;
using CrateSync.Platform.Finance.Application.Settings;
using CrateSync.Platform.Finance.Infrastructure.Persistence;
using CrateSync.Platform.Finance.Infrastructure.Read;
using CrateSync.Platform.Finance.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CrateSync.Platform.Finance.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddFinanceInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString =
            configuration.GetConnectionString("CrateSync")
            ?? throw new InvalidOperationException(
                "Connection string 'Database' was not found.");

        services.AddDbContext<FinanceDbContext>(options =>
            options.UseSqlServer(
                connectionString,
                sql => sql.MigrationsHistoryTable(
                    "__EFMigrationsHistory",
                    "finance")));

        services.AddScoped<
            ICustomerInvoiceRepository,
            CustomerInvoiceRepository>();

        services.AddScoped<
            ISupplierInvoiceRepository,
            SupplierInvoiceRepository>();

        services.AddScoped<
            IFinanceUnitOfWork,
            FinanceUnitOfWork>();

        services.AddScoped<
            IFinanceReadService,
            FinanceReadService>();

        services.AddScoped<IProfitabilityReadService, ProfitabilityReadService>();
        services.AddScoped<ICashFlowReadService, CashFlowReadService>();
        services.AddScoped<ICustomerCreditService, CustomerCreditService>();
        services.AddScoped<ICreditNoteService, CreditNoteService>();
        services.AddScoped<ICustomerRefundService, CustomerRefundService>();
        services.AddScoped<IFinanceSettingsService, FinanceSettingsService>();
        services.AddScoped<IInvoiceIssuanceCompatibility, InvoiceIssuanceCompatibility>();
        services.AddScoped<IInvoiceDocumentService, InvoiceDocumentService>();
        services.AddDocumentRendering();
        services.AddSingleton<IInvoicePdfRenderer, InvoicePdfRenderer>();
        services.AddScoped<ISalesInvoiceProvider, SalesInvoiceProvider>();
        return services;
    }
}
