using CrateSync.Platform.Api.Tenancy;
using CrateSync.Platform.BuildingBlocks.Application.Persistence;
using CrateSync.Platform.Reports.Application.Delivery;
using CrateSync.Platform.Reports.Application.RunReport;
using CrateSync.Platform.Reports.Infrastructure.Persistence;
using CrateSync.Platform.Reports.Infrastructure.Read;
using CrateSync.Platform.Tenancy.Contracts;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CrateSync.Platform.Api.Background;

public sealed class DailyReportWorker(
    IServiceScopeFactory scopes, IConfiguration configuration,
    TimeProvider clock, ILogger<DailyReportWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            if (!configuration.GetValue<bool>("Reports:Scheduling:Enabled"))
                continue;
            try
            {
                await SweepAsync(stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning("Daily report sweep failed: {ErrorType}", exception.GetType().Name);
            }
        }
    }

    private async Task SweepAsync(CancellationToken token)
    {
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var sender = services.GetRequiredService<IReportEmailSender>();
        if (!sender.IsEnabled) return;
        var db = services.GetRequiredService<ReportsDbContext>();
        var ids = await db.Schedules.AsNoTracking().Where(x => x.Enabled)
            .OrderBy(x => x.Id).Select(x => x.Id).ToArrayAsync(token);

        foreach (var id in ids)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                await RunAsync(id, token);
            }
            catch (Exception exception) when (!token.IsCancellationRequested)
            {
                logger.LogWarning("Report schedule {ScheduleId} failed: {ErrorType}", id, exception.GetType().Name);
            }
        }
    }

    public async Task<string> RunAsync(Guid id, CancellationToken token, Guid? manualTenantId = null)
    {
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<ReportsDbContext>();
        var sender = services.GetRequiredService<IReportEmailSender>();
        var preferences = services.GetRequiredService<IReportEmailSettings>();
        var schedule = await db.Schedules.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && (manualTenantId.HasValue || x.Enabled) &&
            (!manualTenantId.HasValue || x.TenantId == manualTenantId.Value), token);
        if (schedule is null || !sender.IsEnabled || !await preferences.IsEnabledAsync(schedule.TenantId, token))
            return "Skipped";

        var report = ReportCatalogue.Find(schedule.ReportId);
        if (report is null) return "Skipped";
        var connectionFactory = services.GetRequiredService<ISqlConnectionFactory>();
        await using var connection = await connectionFactory.OpenConnectionAsync(token);
        var organisation = await connection.QuerySingleOrDefaultAsync<string>(new CommandDefinition(
            "SELECT Name FROM tenancy.Tenants WHERE Id = @TenantId AND Status = 1;",
            new { schedule.TenantId }, cancellationToken: token));
        if (organisation is null) return "Skipped";
        services.GetRequiredService<BackgroundReportTenant>().Initialize(schedule.TenantId);

        var settings = await services.GetRequiredService<ITenantSettingsProvider>().GetAsync(schedule.TenantId, token);
        if (string.IsNullOrWhiteSpace(settings?.TimeZone) ||
            !TimeZoneInfo.TryFindSystemTimeZoneById(settings.TimeZone, out var zone))
            return "Skipped";

        var now = clock.GetUtcNow();
        var local = TimeZoneInfo.ConvertTime(now, zone);
        var date = DateOnly.FromDateTime(local.DateTime);
        if (!manualTenantId.HasValue && local.Hour * 60 + local.Minute < schedule.LocalMinute) return "Skipped";
        if (await db.Deliveries.AnyAsync(x => x.ScheduleId == id && x.LocalDate == date, token)) return "AlreadyAttempted";

        var recipient = await db.Recipients.AsNoTracking().SingleOrDefaultAsync(x =>
            x.Id == schedule.RecipientId && x.TenantId == schedule.TenantId && x.IsActive &&
            (!report.RequiresFinance || x.AllowsFinancialReports), token);
        if (recipient is null) return "Skipped";

        DateTimeOffset? from = null;
        DateTimeOffset? to = null;
        if (report.UsesDateRange)
        {
            var start = date.AddDays(-1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
            var end = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
            if (zone.IsInvalidTime(start) || zone.IsInvalidTime(end) ||
                zone.IsAmbiguousTime(start) || zone.IsAmbiguousTime(end)) return "Skipped";
            from = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(start, zone));
            to = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(end, zone));
        }

        var delivery = new ReportDelivery
        {
            ScheduleId = id, TenantId = schedule.TenantId, LocalDate = date,
            StartedAtUtc = now, Status = "Started"
        };
        db.Deliveries.Add(delivery);
        try { await db.SaveChangesAsync(token); }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return "AlreadyAttempted"; // Another instance claimed this schedule and day.
        }

        var status = "Failed";
        try
        {
            var filter = new ReportFilter(schedule.TenantId, null, from, to, now);
            var result = await services.GetRequiredService<IReportReader>().RunAsync(report, filter, token);
            var bytes = services.GetRequiredService<IReportWorkbook>().Create(result, filter);
            var current = await db.Recipients.AsNoTracking().SingleOrDefaultAsync(x =>
                x.Id == schedule.RecipientId && x.TenantId == schedule.TenantId && x.IsActive &&
            (!report.RequiresFinance || x.AllowsFinancialReports), token);
            if (current is null || !sender.IsEnabled ||
                (!manualTenantId.HasValue && !configuration.GetValue<bool>("Reports:Scheduling:Enabled")) ||
                !await preferences.IsEnabledAsync(schedule.TenantId, token) ||
                !await db.Schedules.AnyAsync(x => x.Id == id && x.TenantId == schedule.TenantId && (manualTenantId.HasValue || x.Enabled), token) ||
                !await connection.QuerySingleAsync<bool>(new CommandDefinition("""
                    SELECT CAST(CASE WHEN EXISTS (SELECT 1 FROM tenancy.Tenants
                    WHERE Id = @TenantId AND Status = 1) THEN 1 ELSE 0 END AS bit);
                    """, new { schedule.TenantId }, cancellationToken: token)))
            {
                status = "Skipped";
                return "Skipped";
            }
            var email = ReportEmailTemplate.Create(current.Name, current.Email, organisation, result, filter, bytes);
            status = "Unconfirmed";
            await sender.SendAsync(email, token);
            status = "Accepted";
            return status;
        }
        catch (Exception exception) when (!token.IsCancellationRequested)
        {
            logger.LogWarning("Report delivery {ScheduleId} failed: {ErrorType}", id, exception.GetType().Name);
            return status;
        }
        finally
        {
            delivery.Status = status;
            delivery.CompletedAtUtc = clock.GetUtcNow();
            using var saveTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await db.SaveChangesAsync(saveTimeout.Token);
        }
    }
}
