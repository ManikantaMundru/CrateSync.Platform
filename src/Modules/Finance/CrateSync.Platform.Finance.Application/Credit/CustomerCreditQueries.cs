using CrateSync.Platform.BuildingBlocks.Application;
using CrateSync.Platform.BuildingBlocks.Application.Queries;
using CrateSync.Platform.BuildingBlocks.Application.Commands;

namespace CrateSync.Platform.Finance.Application.Credit;

public sealed record CreditPolicy(Guid CustomerId, string Currency, decimal? CreditLimit, int PaymentTermsDays);
public sealed record CreditExposure(
    Guid CustomerId,
    string Currency,
    decimal? CreditLimit,
    decimal OutstandingInvoices,
    decimal OpenOrders
)
{
    public decimal TotalExposure => OutstandingInvoices + OpenOrders;
    public decimal? AvailableCredit => CreditLimit - TotalExposure;
}
public sealed record AgedInvoice(
    Guid InvoiceId,
    Guid CustomerId,
    string CustomerName,
    string InvoiceNumber,
    string Currency,
    DateTimeOffset InvoiceDateUtc,
    DateTimeOffset? DueAtUtc,
    decimal Outstanding,
    int? DaysOverdue
)
{
    public string Bucket => DaysOverdue switch
    {
        null => "UnknownTerms",
        <= 0 => "NotDue",
        <= 30 => "1-30",
        <= 60 => "31-60",
        <= 90 => "61-90",
        _ => "90+"
    };
}
public sealed record CreditOverrideAuditRow(
    Guid Id,
    Guid CustomerId,
    Guid SalesOrderId,
    string OrderNumber,
    string Currency,
    decimal CreditLimit,
    decimal ExposureBefore,
    decimal OrderAmount,
    Guid ApprovedBy,
    string Reason,
    DateTimeOffset ApprovedAtUtc
);
public sealed record CreditReport(
    IReadOnlyCollection<CreditPolicy> Policies,
    IReadOnlyCollection<CreditExposure> Exposures,
    IReadOnlyCollection<AgedInvoice> Invoices,
    IReadOnlyCollection<CreditOverrideAuditRow> Overrides
);
public sealed record GetCreditReportQuery : IQuery<CreditReport>;
public sealed record GetCreditExposureQuery(Guid CustomerId, string Currency, Guid ExcludedOrderId) : IQuery<CreditExposure>;
public sealed record SetCreditPolicyCommand(
    Guid CustomerId,
    string Currency,
    decimal? CreditLimit,
    int PaymentTermsDays,
    Guid Actor
) : ICommand<bool>;
public interface ICustomerCreditService
{
    Task<CreditReport> ReportAsync(Guid tenantId, DateTimeOffset now, CancellationToken ct);
    Task<CreditExposure> ExposureAsync(Guid tenantId, Guid customerId, string currency, Guid excludedOrderId, CancellationToken ct);
    Task<int?> GetTermsAsync(Guid tenantId, Guid customerId, string currency, CancellationToken ct);
    Task<bool> SetAsync(Guid tenantId, SetCreditPolicyCommand command, DateTimeOffset now, CancellationToken ct);
}
internal sealed class GetCreditReportHandler(
    ICustomerCreditService service,
    ITenantContext tenant,
    TimeProvider clock
) : IQueryHandler<GetCreditReportQuery, CreditReport>
{
    public Task<CreditReport> Handle(GetCreditReportQuery request, CancellationToken ct) => service.ReportAsync(tenant.TenantId, clock.GetUtcNow(), ct);
}
internal sealed class GetCreditExposureHandler(ICustomerCreditService service, ITenantContext tenant) : IQueryHandler<GetCreditExposureQuery, CreditExposure>
{
    public Task<CreditExposure> Handle(GetCreditExposureQuery request, CancellationToken ct) => service.ExposureAsync(
        tenant.TenantId,
        request.CustomerId,
        request.Currency,
        request.ExcludedOrderId,
        ct
    );
}
internal sealed class SetCreditPolicyHandler(
    ICustomerCreditService service,
    ITenantContext tenant,
    TimeProvider clock
) : ICommandHandler<SetCreditPolicyCommand, bool>
{
    public Task<bool> Handle(SetCreditPolicyCommand request, CancellationToken ct) => service.SetAsync(tenant.TenantId, request, clock.GetUtcNow(), ct);
}
