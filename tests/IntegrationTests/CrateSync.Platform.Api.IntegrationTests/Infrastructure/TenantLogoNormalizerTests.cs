using CrateSync.Platform.Tenancy.Domain.Branding;
using CrateSync.Platform.Tenancy.Infrastructure.Repositories;
using Shouldly;
using SkiaSharp;
using Xunit;

namespace CrateSync.Platform.Api.IntegrationTests.Infrastructure;

public sealed class TenantLogoNormalizerTests
{
    [Theory]
    [InlineData(SKEncodedImageFormat.Png)]
    [InlineData(SKEncodedImageFormat.Jpeg)]
    [InlineData(SKEncodedImageFormat.Webp)]
    public void Supported_images_are_normalized_to_png(SKEncodedImageFormat format)
    {
        var source = Encode(24, 16, format);

        var result = TenantLogoNormalizer.Normalize(source);

        result.Error.ShouldBeNull();
        result.Content.ShouldNotBeNull();
        using var data = SKData.CreateCopy(result.Content!);
        using var codec = SKCodec.Create(data);
        codec.ShouldNotBeNull();
        codec!.EncodedFormat.ShouldBe(SKEncodedImageFormat.Png);
        codec.Info.Width.ShouldBe(24);
        codec.Info.Height.ShouldBe(16);
    }

    [Fact]
    public void Rejects_empty_invalid_and_oversized_uploads()
    {
        TenantLogoNormalizer.Normalize([]).Error.ShouldNotBeNull();
        TenantLogoNormalizer.Normalize([1, 2, 3, 4]).Error.ShouldNotBeNull();
        TenantLogoNormalizer.Normalize(new byte[TenantAsset.MaximumBytes + 1]).Error.ShouldNotBeNull();
    }

    [Fact]
    public void Rejects_dimensions_before_decoding_pixels()
    {
        var source = Encode(2049, 1, SKEncodedImageFormat.Png);

        var result = TenantLogoNormalizer.Normalize(source);

        result.Content.ShouldBeNull();
        result.Error.ShouldNotBeNull();
        result.Error!.ShouldContain("2048");
    }

    [Fact]
    public void Rejects_truncated_image()
    {
        var source = Encode(24, 16, SKEncodedImageFormat.Png);
        var result = TenantLogoNormalizer.Normalize(source[..(source.Length / 2)]);

        result.Content.ShouldBeNull();
        result.Error.ShouldNotBeNull();
    }

    private static byte[] Encode(int width, int height, SKEncodedImageFormat format)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(SKColors.CornflowerBlue);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(format, 90);
        data.ShouldNotBeNull();
        return data!.ToArray();
    }
}
