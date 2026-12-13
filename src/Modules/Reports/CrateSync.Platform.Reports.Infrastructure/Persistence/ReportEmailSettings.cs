using CrateSync.Platform.Reports.Application.Delivery;
using Microsoft.EntityFrameworkCore;

namespace CrateSync.Platform.Reports.Infrastructure.Persistence;

public sealed class ReportEmailSettings(ReportsDbContext db, TimeProvider clock) : IReportEmailSettings
{
    public Task<bool> IsEnabledAsync(Guid tenantId, CancellationToken cancellationToken) =>
        db.EmailPreferences.AsNoTracking().AnyAsync(
            preference => preference.TenantId == tenantId && preference.Enabled, cancellationToken);

    public async Task SetEnabledAsync(Guid tenantId, bool enabled, CancellationToken cancellationToken)
    {
        // Serialize the upsert on the tenant primary key, including first-time settings.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE reports.EmailPreferences WITH (UPDLOCK, SERIALIZABLE)
            SET Enabled = {enabled}, UpdatedAtUtc = {clock.GetUtcNow()}
            WHERE TenantId = {tenantId};
            IF @@ROWCOUNT = 0
                INSERT INTO reports.EmailPreferences (TenantId, Enabled, UpdatedAtUtc)
                VALUES ({tenantId}, {enabled}, {clock.GetUtcNow()});
            """, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
