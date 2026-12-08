using CrateSync.Platform.Tenancy.Domain.Tenants;

namespace CrateSync.Platform.Tenancy.Domain.Branding;

public sealed class TenantAsset
{
    public const string Logo = "Logo";
    public const int MaximumBytes = 2 * 1024 * 1024;

    private TenantAsset() { }

    public TenantId TenantId { get; private set; }
    public string AssetType { get; private set; } = null!;
    public string FileName { get; private set; } = null!;
    public string ContentType { get; private set; } = null!;
    public byte[] Content { get; private set; } = null!;
    public string ContentHash { get; private set; } = null!;
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }
}
