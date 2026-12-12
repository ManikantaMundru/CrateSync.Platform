using CrateSync.Platform.Tenancy.Domain.Branding;
using SkiaSharp;

namespace CrateSync.Platform.Tenancy.Infrastructure.Repositories;

internal static class TenantLogoNormalizer
{
    private const int MaximumDimension = 2048;

    public static (byte[]? Content, string? Error) Normalize(byte[] content)
    {
        if (content.Length == 0)
            return (null, "Select a non-empty image.");
        if (content.Length > TenantAsset.MaximumBytes)
            return (null, "The logo must be no larger than 2 MB.");

        try
        {
            using var data = SKData.CreateCopy(content);
            using var codec = SKCodec.Create(data);
            if (codec is null)
                return InvalidImage();

            if (codec.EncodedFormat is not (SKEncodedImageFormat.Png or SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Webp))
                return (null, "Only PNG, JPEG and WebP images are supported.");

            // Inspect dimensions before allocating a decoded pixel buffer.
            var width = codec.Info.Width;
            var height = codec.Info.Height;
            if (width <= 0 || height <= 0 || width > MaximumDimension || height > MaximumDimension)
                return (null, "The image must be at most 2048 by 2048 pixels.");

            var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
            using var bitmap = new SKBitmap(info);
            if (bitmap.GetPixels() == IntPtr.Zero)
                return InvalidImage();

            // Default codec options decode the first frame. Require a complete
            // decode; partially decoded or truncated images must not be stored.
            if (codec.GetPixels(info, bitmap.GetPixels()) != SKCodecResult.Success)
                return InvalidImage();

            // Encode pixels only, rather than copying untrusted source metadata.
            using var image = SKImage.FromBitmap(bitmap);
            using var png = image.Encode(SKEncodedImageFormat.Png, 100);
            if (png is null || png.Size == 0)
                return InvalidImage();
            if (png.Size > TenantAsset.MaximumBytes)
                return (null, "The normalized image exceeds 2 MB. Please choose a smaller image.");

            return (png.ToArray(), null);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or NotSupportedException)
        {
            return InvalidImage();
        }
    }

    private static (byte[]? Content, string? Error) InvalidImage() =>
        (null, "The selected file is not a valid supported image.");
}
