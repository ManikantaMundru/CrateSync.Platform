using CrateSync.Platform.Tenancy.Domain.Tenants;
using CrateSync.Platform.Tenancy.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace CrateSync.Platform.Api.IntegrationTests.Infrastructure;

public sealed class TenantRegionalSettingsTests
{
    [Fact]
    public void RegionalSettings_Should_Normalize_Codes_And_Preserve_Company_Profile()
    {
        var now = DateTimeOffset.UtcNow;
        var tenant = Tenant.Create("Example", now);
        tenant.UpdateCompanySettings("Example Ltd", null, null, null, null, null, null, null, now);

        tenant.UpdateRegionalSettings("zar", "za", "en-ZA", "Africa/Johannesburg", "yyyy-MM-dd", now.AddMinutes(1));

        tenant.Settings.BaseCurrency.ShouldBe("ZAR");
        tenant.Settings.CountryCode.ShouldBe("ZA");
        tenant.Settings.Locale.ShouldBe("en-ZA");
        tenant.Settings.TimeZone.ShouldBe("Africa/Johannesburg");
        tenant.Settings.DateFormat.ShouldBe("yyyy-MM-dd");
        tenant.LegalName.ShouldBe("Example Ltd");
    }

    [Fact]
    public void Model_Should_Map_Settings_To_Separate_Table()
    {
        var options = new DbContextOptionsBuilder<TenancyDbContext>()
            .UseSqlServer("Server=localhost;Database=CrateSyncModelTests;Integrated Security=True;TrustServerCertificate=True")
            .Options;

        using var context = new TenancyDbContext(options);
        var tenant = context.Model.FindEntityType(typeof(Tenant));
        tenant.ShouldNotBeNull();

        var settings = tenant.FindNavigation(nameof(Tenant.Settings));
        settings.ShouldNotBeNull();
        settings.TargetEntityType.GetTableName().ShouldBe("TenantSettings");
        settings.TargetEntityType.GetSchema().ShouldBe("tenancy");
        settings.ForeignKey.IsOwnership.ShouldBeTrue();
    }
}
