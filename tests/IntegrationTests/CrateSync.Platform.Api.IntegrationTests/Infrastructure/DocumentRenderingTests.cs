using CrateSync.Platform.Documents.Abstractions;
using CrateSync.Platform.Documents.QuestPdf;
using CrateSync.Platform.Finance.Application.Receivables.Documents;
using CrateSync.Platform.Finance.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace CrateSync.Platform.Api.IntegrationTests.Infrastructure;

public sealed class DocumentRenderingTests
{
    [Theory]
    [InlineData(null, false)]
    [InlineData("Unknown", false)]
    [InlineData("Community", true)]
    [InlineData("Professional", true)]
    [InlineData("Enterprise", true)]
    public void Invoice_Renderer_Should_Use_Shared_License_Configuration(
        string? license,
        bool expected)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:CrateSync"] = "Server=localhost;Database=CrateSyncModelTests;Integrated Security=True",
                ["Documents:QuestPdfLicense"] = license
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddFinanceInfrastructure(configuration);

        using var provider = services.BuildServiceProvider();
        var engine = provider.GetRequiredService<IQuestPdfEngine>();
        var renderer = provider.GetRequiredService<IInvoicePdfRenderer>();

        engine.IsConfigured.ShouldBe(expected);
        renderer.IsConfigured.ShouldBe(expected);
        renderer.ShouldBeAssignableTo<IDocumentRenderer<InvoiceDocument>>();
    }
}
