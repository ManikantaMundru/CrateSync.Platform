using CrateSync.Platform.Finance.Application.Settings;
using CrateSync.Platform.Finance.Domain.Settings;
using CrateSync.Platform.Finance.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace CrateSync.Platform.Api.IntegrationTests.Infrastructure;

public sealed class FinanceSettingsTests
{
    [Fact]
    public void Defaults_Should_Preserve_Legacy_Numbering_And_Unspecified_Terms()
    {
        var settings = FinanceSettingsData.Default;
        settings.IsValid().ShouldBeTrue();
        settings.SequentialInvoices.ShouldBeFalse();
        settings.SequentialCreditNotes.ShouldBeFalse();
        settings.DefaultPaymentTermsDays.ShouldBeNull();
    }

    [Fact]
    public void Settings_Should_Validate_And_Normalize()
    {
        var valid = (FinanceSettingsData.Default with
        {
            InvoicePrefix = " inv ",
            DefaultPaymentTermsDays = 30,
            DefaultTaxRate = 15m
        }).Normalize();

        valid.InvoicePrefix.ShouldBe("INV");
        valid.IsValid().ShouldBeTrue();
        (valid with { DefaultPaymentTermsDays = 366 }).IsValid().ShouldBeFalse();
        (valid with { DefaultTaxRate = 101m }).IsValid().ShouldBeFalse();
        (valid with { InvoicePrefix = "INV/" }).IsValid().ShouldBeFalse();
    }

    [Theory]
    [InlineData("Simple", "INV-000042")]
    [InlineData("Year", "INV-2026-000042")]
    [InlineData("Month", "INV-2026-12-000042")]
    public void Number_Format_Should_Be_Deterministic(string format, string expected)
    {
        DocumentSequence.Format("INV", format, new DateTimeOffset(2026, 12, 8, 0, 0, 0, TimeSpan.Zero), 42)
            .ShouldBe(expected);
    }

    [Fact]
    public void Model_Should_Contain_Finance_Settings_And_Sequence_Tables()
    {
        var options = new DbContextOptionsBuilder<FinanceDbContext>()
            .UseSqlServer("Server=localhost;Database=CrateSyncModelTests;Integrated Security=True;TrustServerCertificate=True")
            .Options;
        using var context = new FinanceDbContext(options);
        context.Model.FindEntityType(typeof(FinanceSettings))!.GetTableName().ShouldBe("TenantFinanceSettings");
        context.Model.FindEntityType(typeof(DocumentSequence))!.FindPrimaryKey()!.Properties
            .Select(property => property.Name).ToArray()
            .ShouldBe(new[] { "TenantId", "DocumentType" });
    }
}
