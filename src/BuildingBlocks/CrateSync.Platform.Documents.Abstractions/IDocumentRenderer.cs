namespace CrateSync.Platform.Documents.Abstractions;

/// <summary>
/// Renders an already prepared document model. Implementations do not retrieve
/// business data, authorize users or modify domain state.
/// </summary>
public interface IDocumentRenderer<in TDocument>
{
    bool IsConfigured { get; }

    byte[] Render(TDocument document);
}
