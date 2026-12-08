using CrateSync.Platform.Tenancy.Domain.Tenants;
using Shouldly;
using System.Text.Json;
using Xunit;

namespace CrateSync.Platform.Api.IntegrationTests.Infrastructure;

public sealed class TenantTerminologyTests
{
    [Fact]
    public void Update_Should_Trim_Labels_And_Clear_Defaults_Without_Changing_Regional_Settings()
    {
        var now = DateTimeOffset.UtcNow;
        var tenant = Tenant.Create("Example", now);
        tenant.UpdateRegionalSettings("ZAR", "ZA", "en-ZA", "Africa/Johannesburg", null, now);

        tenant.UpdateTerminology(new Dictionary<string, string?>
        {
            ["products"] = " Commodities ",
            ["warehouses"] = " ",
            ["customers"] = null
        }, now.AddMinutes(1));

        var labels = JsonSerializer.Deserialize<Dictionary<string, string>>(tenant.Settings.TerminologyJson!);
        labels.ShouldNotBeNull();
        labels.Count.ShouldBe(1);
        labels["products"].ShouldBe("Commodities");
        tenant.Settings.BaseCurrency.ShouldBe("ZAR");
        tenant.UpdatedAtUtc.ShouldBe(now.AddMinutes(1));

        tenant.UpdateTerminology(new Dictionary<string, string?>(), now.AddMinutes(2));
        tenant.Settings.TerminologyJson.ShouldBeNull();
    }

    [Theory]
    [InlineData("unknown", "Label")]
    [InlineData("products", "Line\nBreak")]
    [InlineData("products", "12345678901234567890123456789012345678901")]
    public void Update_Should_Reject_Unsupported_Or_Invalid_Labels(string key, string label)
    {
        var now = DateTimeOffset.UtcNow;
        var tenant = Tenant.Create("Example", now);

        Should.Throw<ArgumentException>(() => tenant.UpdateTerminology(
            new Dictionary<string, string?> { [key] = label }, now));

        tenant.Settings.TerminologyJson.ShouldBeNull();
    }
}
