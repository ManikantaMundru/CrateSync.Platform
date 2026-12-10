using CrateSync.Platform.BuildingBlocks.Application;
using CrateSync.Platform.BuildingBlocks.Application.Commands;
using CrateSync.Platform.BuildingBlocks.Application.Common;
using CrateSync.Platform.Finance.Application.Abstractions;
using CrateSync.Platform.Finance.Application.Common;
using CrateSync.Platform.Finance.Domain.Common;
using FluentValidation;

namespace CrateSync.Platform.Finance.Application.Receivables.RecordCustomerRefund;

public sealed record RecordCustomerRefundCommand(Guid InvoiceId, decimal Amount, string Reference,
    string Method, string? Notes, DateTimeOffset? RefundedAtUtc, Guid Actor) : ICommand<Result<Guid>>;

internal sealed class RecordCustomerRefundCommandValidator : AbstractValidator<RecordCustomerRefundCommand>
{
    public RecordCustomerRefundCommandValidator()
    {
        RuleFor(request => request.InvoiceId).NotEmpty();
        RuleFor(request => request.Actor).NotEmpty();
        RuleFor(request => request.Amount).GreaterThan(0)
            .LessThanOrEqualTo(9999999999999999.99m)
            .Must(amount => decimal.Round(amount, 2) == amount);
        RuleFor(request => request.Reference).NotEmpty().MaximumLength(100);
        RuleFor(request => request.Method).Must(method => method is "Cash" or "BankTransfer" or "UPI" or "Cheque" or "Other");
        RuleFor(request => request.Notes).MaximumLength(500);
    }
}

public interface ICustomerRefundService
{
    Task<Result<Guid>> RecordAsync(Guid tenantId, RecordCustomerRefundCommand request, CancellationToken cancellationToken);
}

internal sealed class RecordCustomerRefundCommandHandler(ITenantContext tenantContext, ICustomerRefundService refunds)
    : ICommandHandler<RecordCustomerRefundCommand, Result<Guid>>
{
    public Task<Result<Guid>> Handle(RecordCustomerRefundCommand request, CancellationToken cancellationToken) =>
        refunds.RecordAsync(tenantContext.TenantId, request, cancellationToken);
}
