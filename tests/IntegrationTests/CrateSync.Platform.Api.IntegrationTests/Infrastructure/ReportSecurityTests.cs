using CrateSync.Platform.Identity.Domain.Authorization;
using CrateSync.Platform.Reports.Application.RunReport;
using CrateSync.Platform.Reports.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace CrateSync.Platform.Api.IntegrationTests.Infrastructure;

public sealed class ReportSecurityTests
{
    [Fact]
    public void Report_managers_cannot_override_owner_email_switch()
    {
        foreach (var role in new[] { TenantRole.TenantAdmin, TenantRole.Finance })
        {
            TenantPermissions.Grants([role], TenantPermission.ManageReportRecipients).ShouldBeTrue();
            TenantPermissions.Grants([role], TenantPermission.ManageReportEmailSettings).ShouldBeFalse();
        }
        TenantPermissions.Grants([TenantRole.TenantAdmin], TenantPermission.ViewMargins).ShouldBeFalse();
        TenantPermissions.Grants([TenantRole.Finance], TenantPermission.ViewMargins).ShouldBeTrue();
        TenantPermissions.Grants([TenantRole.TenantOwner], TenantPermission.ManageReportEmailSettings).ShouldBeTrue();
    }

    [Fact]
    public void Financial_report_catalogue_marks_sensitive_reports()
    {
        foreach (var report in ReportCatalogue.All.Where(report => report.Category == "Finance"))
            report.RequiresFinance.ShouldBeTrue();
        ReportCatalogue.Find("stock-on-hand")!.RequiresFinance.ShouldBeFalse();
    }

    [Fact]
    public async Task Email_preferences_are_tenant_scoped_and_default_disabled()
    {
        using var factory = new CustomWebApplicationFactory();
        await factory.ResetAsync();
        await using var scope = factory.Services.CreateAsyncScope();
        var settings = scope.ServiceProvider.GetRequiredService<
            CrateSync.Platform.Reports.Application.Delivery.IReportEmailSettings>();
        var other = Guid.NewGuid();
        var token = TestContext.Current.CancellationToken;

        (await settings.IsEnabledAsync(factory.TenantId, token)).ShouldBeFalse();
        await settings.SetEnabledAsync(factory.TenantId, true, token);
        (await settings.IsEnabledAsync(factory.TenantId, token)).ShouldBeTrue();
        (await settings.IsEnabledAsync(other, token)).ShouldBeFalse();
        await settings.SetEnabledAsync(factory.TenantId, false, token);
        (await settings.IsEnabledAsync(factory.TenantId, token)).ShouldBeFalse();
    }

    [Fact]
    public async Task Daily_delivery_key_rejects_second_attempt_in_independent_scope()
    {
        using var factory = new CustomWebApplicationFactory();
        await factory.ResetAsync();
        var id = Guid.NewGuid();
        var day = new DateOnly(2026, 12, 13);
        var token = TestContext.Current.CancellationToken;
        ReportDelivery Delivery() => new()
        {
            ScheduleId = id, TenantId = factory.TenantId, LocalDate = day,
            Status = "Started", StartedAtUtc = DateTimeOffset.UtcNow
        };

        await using (var first = factory.Services.CreateAsyncScope())
        {
            var db = first.ServiceProvider.GetRequiredService<ReportsDbContext>();
            db.Deliveries.Add(Delivery());
            await db.SaveChangesAsync(token);
        }

        await using var second = factory.Services.CreateAsyncScope();
        var otherDb = second.ServiceProvider.GetRequiredService<ReportsDbContext>();
        otherDb.Deliveries.Add(Delivery());
        await Should.ThrowAsync<DbUpdateException>(() => otherDb.SaveChangesAsync(token));
    }
}
