using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CrateSync.Platform.Documents.QuestPdf;

public static class DependencyInjection
{
    public static IServiceCollection AddDocumentRendering(this IServiceCollection services)
    {
        services.TryAddSingleton<IQuestPdfEngine, QuestPdfEngine>();
        return services;
    }
}
