namespace CrateSync.Platform.Tenancy.Contracts;

public sealed record TenantLogo(
    string FileName,
    string ContentType,
    byte[] Content,
    string ContentHash,
    DateTimeOffset UpdatedAtUtc);

public interface ITenantBrandingProvider
{
    Task<TenantLogo?> GetLogoAsync(
        Guid tenantId,
        CancellationToken cancellationToken = default);
}
