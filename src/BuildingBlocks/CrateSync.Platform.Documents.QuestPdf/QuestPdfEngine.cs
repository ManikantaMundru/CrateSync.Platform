using Microsoft.Extensions.Configuration;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace CrateSync.Platform.Documents.QuestPdf;

internal sealed class QuestPdfEngine(IConfiguration configuration) : IQuestPdfEngine
{
    private static readonly object LicenseGate = new();

    private LicenseType? ConfiguredLicense =>
        configuration["Documents:QuestPdfLicense"] switch
        {
            "Community" => LicenseType.Community,
            "Professional" => LicenseType.Professional,
            "Enterprise" => LicenseType.Enterprise,
            _ => null
        };

    public bool IsConfigured => ConfiguredLicense.HasValue;

    public byte[] Render(IDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var license = ConfiguredLicense
            ?? throw new InvalidOperationException("Configure an eligible QuestPDF license first.");

        // QuestPDF exposes its license as process-wide state.
        lock (LicenseGate)
        {
            global::QuestPDF.Settings.License = license;
            return document.GeneratePdf();
        }
    }
}
