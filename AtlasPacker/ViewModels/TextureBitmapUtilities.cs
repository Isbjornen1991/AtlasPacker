using System.Windows.Media;
using System.Windows.Media.Imaging;
using AtlasCore;

namespace AtlasPacker.ViewModels;

internal static class TextureBitmapUtilities
{
    private const int MaximumPreviewDimension = 256;

    public static TexturePixelBuffer ToRgba(int width, int height, ReadOnlySpan<byte> bgraPixels)
    {
        var rgbaPixels = new byte[bgraPixels.Length];
        for (var offset = 0; offset < bgraPixels.Length; offset += 4)
        {
            rgbaPixels[offset] = bgraPixels[offset + 2];
            rgbaPixels[offset + 1] = bgraPixels[offset + 1];
            rgbaPixels[offset + 2] = bgraPixels[offset];
            rgbaPixels[offset + 3] = bgraPixels[offset + 3];
        }

        return new TexturePixelBuffer(width, height, rgbaPixels);
    }

    public static BitmapSource CreatePreview(BitmapSource source)
    {
        var scale = Math.Min(1.0, (double)MaximumPreviewDimension / Math.Max(source.PixelWidth, source.PixelHeight));
        var preview = new TransformedBitmap(source, new ScaleTransform(scale, scale));
        preview.Freeze();
        return preview;
    }
}
