using System.Security.Cryptography;
using CrateSync.Platform.BuildingBlocks.Application.Persistence;
using CrateSync.Platform.Tenancy.Application.Abstractions;
using CrateSync.Platform.Tenancy.Contracts;
using CrateSync.Platform.Tenancy.Domain.Branding;
using Dapper;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.PixelFormats;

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

        byte[] bytes;
        try
        {
            input.Position = 0;
            var format = Image.DetectFormat(input);
            if (format.Name.ToUpperInvariant() is not ("PNG" or "JPEG" or "WEBP"))
                return "Only PNG, JPEG and WebP images are supported.";

            input.Position = 0;
            var info = Image.Identify(input);
            if (info.Width > 2048 || info.Height > 2048 || info.Width <= 0 || info.Height <= 0)
                return "The image must be at most 2048 by 2048 pixels.";

            input.Position = 0;
            var options = new DecoderOptions { MaxFrames = 1, SkipMetadata = true };
            using var image = Image.Load<Rgba32>(options, input);
            using var output = new MemoryStream();
            await image.SaveAsPngAsync(output, new PngEncoder(), cancellationToken);

            if (output.Length > TenantAsset.MaximumBytes)
                return "The normalized image exceeds 2 MB. Please choose a smaller image.";

            bytes = output.ToArray();
        }
        catch (Exception exception) when (exception is UnknownImageFormatException
            or InvalidImageContentException or NotSupportedException or ArgumentException)
        {
            return "The selected file is not a valid supported image.";
        }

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
