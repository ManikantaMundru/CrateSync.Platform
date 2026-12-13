using CrateSync.Platform.BuildingBlocks.Application.Persistence;
using CrateSync.Platform.Reports.Application.Recipients;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CrateSync.Platform.Reports.Infrastructure.Persistence;

public sealed class ReportRecipientStore(
    ReportsDbContext db, ISqlConnectionFactory connections, TimeProvider clock) : IReportRecipientStore
{
    public async Task<IReadOnlyList<ReportRecipient>> ListAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<ReportRecipient>(new CommandDefinition("""
            SELECT Id, Name, Email, Department, IsActive, AllowsFinancialReports, UpdatedAtUtc
            FROM reports.Recipients WHERE TenantId = @TenantId
            ORDER BY Name, Id;
            """, new { TenantId = tenantId }, cancellationToken: cancellationToken))).ToArray();
    }

    public async Task<ReportRecipient?> SaveAsync(Guid tenantId, Guid? id,
        SaveReportRecipient request, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var entry = id.HasValue
            ? await db.Recipients.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id.Value,
                cancellationToken)
            : new RecipientEntry { Id = Guid.NewGuid(), TenantId = tenantId, CreatedAtUtc = now };

        if (entry is null)
            return null;

        entry.Name = request.Name.Trim();
        entry.Email = request.Email.Trim();
        entry.NormalizedEmail = entry.Email.ToUpperInvariant();
        entry.Department = string.IsNullOrWhiteSpace(request.Department) ? null : request.Department.Trim();
        entry.IsActive = request.IsActive;
        entry.AllowsFinancialReports = request.AllowsFinancialReports;
        entry.UpdatedAtUtc = now;
        if (!id.HasValue)
            db.Recipients.Add(entry);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            throw new DuplicateRecipientException();
        }

        return new ReportRecipient(entry.Id, entry.Name, entry.Email, entry.Department,
            entry.IsActive, entry.AllowsFinancialReports, entry.UpdatedAtUtc);
    }
}
