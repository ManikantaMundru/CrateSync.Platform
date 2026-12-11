using CrateSync.Platform.BuildingBlocks.Application;
using CrateSync.Platform.BuildingBlocks.Application.Queries;

namespace CrateSync.Platform.Finance.Application.CashFlow;

public sealed record SearchCashFlowQuery(
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    string? Currency = null,
    string? Direction = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 25
) : IQuery<CashFlowResponse>;
public sealed record CashFlowTransaction(
    Guid PaymentId,
    string Direction,
    Guid InvoiceId,
    string InvoiceNumber,
    Guid PartnerId,
    string PartnerName,
    Guid RelatedId,
    DateTimeOffset PaidAtUtc,
    decimal Amount,
    string Currency,
    string Reference,
    string? Method,
    string? Notes
);
public sealed record CashFlowCurrencySummary(string Currency, decimal Received, decimal Paid, int ReceiptCount, int PaymentCount)
{
    public decimal NetMovement => Received - Paid;
}
public sealed record CashFlowDay(string Currency, DateTimeOffset DayUtc, decimal Received, decimal Paid)
{
    public decimal NetMovement => Received - Paid;
}
public sealed record CashFlowResponse(
    IReadOnlyCollection<CashFlowCurrencySummary> Summaries,
    IReadOnlyCollection<CashFlowDay> Days,
    IReadOnlyCollection<CashFlowTransaction> Transactions,
    int TotalCount,
    int Page,
    int PageSize,
    int ExcludedPaymentCount,
    IReadOnlyCollection<CashFlowBreakdown>? Breakdowns = null
);
public sealed record CashFlowBreakdown(string Currency, string Category, string Method, decimal Amount, int Count);
public interface ICashFlowReadService
{
    Task<CashFlowResponse> SearchAsync(Guid tenantId, SearchCashFlowQuery query, CancellationToken cancellationToken);
}
internal sealed class SearchCashFlowQueryHandler(ICashFlowReadService readService, ITenantContext tenantContext)
    : IQueryHandler<SearchCashFlowQuery, CashFlowResponse>
{
    public Task<CashFlowResponse> Handle(SearchCashFlowQuery request, CancellationToken cancellationToken) =>
        readService.SearchAsync(tenantContext.TenantId, request, cancellationToken);
}
