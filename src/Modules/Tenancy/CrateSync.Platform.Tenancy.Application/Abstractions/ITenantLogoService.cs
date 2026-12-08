namespace CrateSync.Platform.Tenancy.Application.Abstractions;

public interface ITenantLogoService
{
    // Returns a validation error, or null on success.
    Task<string?> UploadAsync(
        Guid tenantId,
        Stream content,
        CancellationToken cancellationToken = default);

    Task RemoveAsync(
        Guid tenantId,
        CancellationToken cancellationToken = default);
}
