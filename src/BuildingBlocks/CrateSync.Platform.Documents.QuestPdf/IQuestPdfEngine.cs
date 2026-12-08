using QuestPDF.Infrastructure;

namespace CrateSync.Platform.Documents.QuestPdf;

/// <summary>
/// Shared technical PDF generation capability. The caller owns the document layout.
/// </summary>
public interface IQuestPdfEngine
{
    bool IsConfigured { get; }

    byte[] Render(IDocument document);
}
