using CrateSync.Platform.BuildingBlocks.Application;
using CrateSync.Platform.BuildingBlocks.Application.Commands;
using CrateSync.Platform.BuildingBlocks.Application.Common;

namespace CrateSync.Platform.Finance.Application.Receivables.IssueCreditNote;

public sealed record IssueCreditNoteCommand(
    Guid InvoiceId,
    Guid SalesOrderLineId,
    int ReturnedQuantity,
    int RestockedQuantity,
    decimal Amount,
    string Reason,
    string Reference,
    Guid Actor
) : ICommand<Result<Guid>>;
public interface ICreditNoteService
{
    Task<Result<Guid>> IssueAsync(Guid tenantId, IssueCreditNoteCommand command, CancellationToken ct);
}
internal sealed class IssueCreditNoteHandler(ICreditNoteService service, ITenantContext tenant) : ICommandHandler<IssueCreditNoteCommand, Result<Guid>>
{
    public Task<Result<Guid>> Handle(IssueCreditNoteCommand request, CancellationToken ct) => service.IssueAsync(tenant.TenantId, request, ct);
}
