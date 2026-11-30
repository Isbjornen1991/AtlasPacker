using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AtlasCore;

namespace AtlasPacker.ViewModels;

public sealed class ImportedTextureViewModel
{
    private ImportedTextureViewModel(TextureAsset asset, BitmapSource preview, TexturePixelBuffer pixels)
    {
        Asset = asset;
        Preview = preview;
        Pixels = pixels;
    }

    public TextureAsset Asset { get; }

    public string Id => Asset.Id;

    public string DisplayName => Path.GetFileName(Asset.SourcePath);

    public string SourcePath => Asset.SourcePath;

    public int Width => Asset.Width;

    public int Height => Asset.Height;

    public string DimensionsLabel => $"{Width} × {Height}";

    public BitmapSource Preview { get; }

    public TexturePixelBuffer Pixels { get; }

    public static ImportedTextureViewModel Load(string path)
    {
        var fullPath = Path.GetFullPath(path);
        var extension = Path.GetExtension(fullPath);
        BitmapSource preview;
        TexturePixelBuffer pixels;
        int width;
        int height;

        if (string.Equals(extension, ".tga", StringComparison.OrdinalIgnoreCase))
        {
            (preview, width, height, pixels) = TgaPreviewLoader.Load(fullPath);
        }
        else
        {
            var decoder = BitmapDecoder.Create(
                new Uri(fullPath),
                BitmapCreateOptions.PreservePixelFormat,
                BitmapCacheOption.OnLoad);
            if (decoder.Frames.Count == 0)
            {
                throw new NotSupportedException("The image contains no decodable frames.");
            }

            var frame = decoder.Frames[0];
            width = frame.PixelWidth;
            height = frame.PixelHeight;
            var bgraSource = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
            var bgraPixels = new byte[checked(width * height * 4)];
            bgraSource.CopyPixels(bgraPixels, width * 4, 0);
            pixels = ConvertBgraToRgba(width, height, bgraPixels);
            preview = CreatePreview(frame);
        }

        var asset = new TextureAsset(fullPath, fullPath, width, height);
        return new ImportedTextureViewModel(asset, preview, pixels);
    }

    private static TexturePixelBuffer ConvertBgraToRgba(int width, int height, byte[] bgraPixels)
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

    private static BitmapSource CreatePreview(BitmapSource source)
    {
        const int maximumPreviewDimension = 256;
        var scale = Math.Min(1.0, (double)maximumPreviewDimension / Math.Max(source.PixelWidth, source.PixelHeight));
        var preview = new TransformedBitmap(source, new ScaleTransform(scale, scale));
        preview.Freeze();
        return preview;
    }
}
