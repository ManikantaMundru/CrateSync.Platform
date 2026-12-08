using CrateSync.Platform.Tenancy.Domain.Tenants;
using Shouldly;
using Xunit;

namespace CrateSync.Platform.Api.IntegrationTests.Infrastructure;

public sealed class TenantCompanySettingsTests
{
    [Fact]
    public void UpdateCompanySettings_Should_Normalize_And_Clear_Optional_Values()
    {
        var created = DateTimeOffset.UtcNow;
        var updated = created.AddMinutes(1);
        var tenant = Tenant.Create("Example", created);

        tenant.UpdateCompanySettings(
            " Example Ltd ", " REG-1 ", " TAX-1 ", " Address ",
            " info@example.com ", " 123 ", "https://example.com/logo.png",
            "#123456", updated);

        tenant.LegalName.ShouldBe("Example Ltd");
        tenant.RegistrationNumber.ShouldBe("REG-1");
        tenant.TaxNumber.ShouldBe("TAX-1");
        tenant.BillingAddress.ShouldBe("Address");
        tenant.Email.ShouldBe("info@example.com");
        tenant.Phone.ShouldBe("123");
        tenant.LogoUrl.ShouldBe("https://example.com/logo.png");
        tenant.BrandColour.ShouldBe("#123456");
        tenant.UpdatedAtUtc.ShouldBe(updated);
        tenant.Name.ShouldBe("Example");

        tenant.UpdateCompanySettings(
            " ", null, null, null, null, null, null, null, updated.AddMinutes(1));

        tenant.LegalName.ShouldBeNull();
        tenant.LogoUrl.ShouldBeNull();
    }
}
