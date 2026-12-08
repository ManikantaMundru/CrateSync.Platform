using CrateSync.Platform.Finance.Domain.Common;
using CrateSync.Platform.Finance.Domain.Receivables;
using CrateSync.Platform.Finance.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace CrateSync.Platform.Api.IntegrationTests.Infrastructure;

public sealed class FinanceDbContextModelTests
{
    [Fact]
    public void Model_Should_Map_CreditNote_Invoice_ForeignKey_And_Unique_Reference()
    {
        var options = new DbContextOptionsBuilder<FinanceDbContext>()
            .UseSqlServer("Server=localhost;Database=CrateSyncModelTests;Integrated Security=True;TrustServerCertificate=True")
            .Options;

        using var context = new FinanceDbContext(options);

        var entity = context.Model.FindEntityType(typeof(CustomerCreditNote));
        entity.ShouldNotBeNull();

        var invoiceId = entity.FindProperty("CustomerInvoiceId");
        invoiceId.ShouldNotBeNull();
        invoiceId.ClrType.ShouldBe(typeof(CustomerInvoiceId));
        invoiceId.IsNullable.ShouldBeFalse();
        invoiceId.IsShadowProperty().ShouldBeTrue();
        invoiceId.GetTypeMapping().Converter!.ProviderClrType.ShouldBe(typeof(Guid));

        entity.GetForeignKeys().Any(foreignKey =>
            foreignKey.PrincipalEntityType.ClrType == typeof(CustomerInvoice)
            && foreignKey.IsRequired
            && foreignKey.Properties.Count == 1
            && foreignKey.Properties[0].Name == "CustomerInvoiceId")
            .ShouldBeTrue();

        entity.GetIndexes().Any(index =>
            index.IsUnique
            && index.Properties.Select(property => property.Name)
                .SequenceEqual(new[] { "CustomerInvoiceId", nameof(CustomerCreditNote.Reference) }))
            .ShouldBeTrue();
    }
}
