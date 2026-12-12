using System.Security.Cryptography;
using CrateSync.Platform.BuildingBlocks.Application.Persistence;
using CrateSync.Platform.Tenancy.Application.Abstractions;
using CrateSync.Platform.Tenancy.Contracts;
using CrateSync.Platform.Tenancy.Domain.Branding;
using Dapper;

namespace CrateSync.Platform.Tenancy.Infrastructure.Repositories;

internal sealed class TenantLogoService(
    ISqlConnectionFactory connectionFactory,
    TimeProvider timeProvider) : ITenantLogoService, ITenantBrandingProvider
{
    public async Task<TenantLogo?> GetLogoAsync(
        Guid tenantId,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT FileName, ContentType, Content, ContentHash, UpdatedAtUtc
            FROM tenancy.TenantAssets
            WHERE TenantId = @TenantId AND AssetType = @AssetType;
            """;

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<TenantLogo>(
            new CommandDefinition(sql, new { TenantId = tenantId, AssetType = TenantAsset.Logo },
                cancellationToken: cancellationToken));
    }

    public async Task<string?> UploadAsync(
        Guid tenantId,
        Stream content,
        CancellationToken cancellationToken = default)
    {
        using var input = new MemoryStream();
        var buffer = new byte[81920];
        int read;

        while ((read = await content.ReadAsync(buffer.AsMemory(), cancellationToken)) != 0)
        {
            if (input.Length + read > TenantAsset.MaximumBytes)
                return "The logo must be no larger than 2 MB.";

            await input.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }

        if (input.Length == 0)
            return "Select a non-empty image.";

        cancellationToken.ThrowIfCancellationRequested();
        var normalized = TenantLogoNormalizer.Normalize(input.ToArray());
        if (normalized.Error is not null)
            return normalized.Error;

        var bytes = normalized.Content!;
        cancellationToken.ThrowIfCancellationRequested();
        var hash = Convert.ToHexString(SHA256.HashData(bytes));
        const string sql = """
            UPDATE tenancy.TenantAssets WITH (UPDLOCK, SERIALIZABLE)
            SET FileName = @FileName, ContentType = @ContentType, Content = @Content,
                ContentHash = @ContentHash, UpdatedAtUtc = @Now
            WHERE TenantId = @TenantId AND AssetType = @AssetType;

            IF @@ROWCOUNT = 0
                INSERT INTO tenancy.TenantAssets
                    (TenantId, AssetType, FileName, ContentType, Content, ContentHash, CreatedAtUtc, UpdatedAtUtc)
                VALUES
                    (@TenantId, @AssetType, @FileName, @ContentType, @Content, @ContentHash, @Now, @Now);
            """;

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(sql, new
        {
            TenantId = tenantId,
            AssetType = TenantAsset.Logo,
            FileName = "logo.png",
            ContentType = "image/png",
            Content = bytes,
            ContentHash = hash,
            Now = timeProvider.GetUtcNow()
        }, transaction, cancellationToken: cancellationToken));
        await transaction.CommitAsync(cancellationToken);

        return null;
    }

    public async Task RemoveAsync(
        Guid tenantId,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            DELETE FROM tenancy.TenantAssets
            WHERE TenantId = @TenantId AND AssetType = @AssetType;
            """;

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(sql,
            new { TenantId = tenantId, AssetType = TenantAsset.Logo },
            cancellationToken: cancellationToken));
    }
}
