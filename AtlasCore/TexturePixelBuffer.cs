namespace AtlasCore;

public sealed class TexturePixelBuffer
{
    private readonly byte[] pixels;

    public TexturePixelBuffer(int width, int height, ReadOnlySpan<byte> rgbaPixels)
    {
        if (width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width));
        }

        if (height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height));
        }

        var expectedLength = checked(width * height * 4);
        if (rgbaPixels.Length != expectedLength)
        {
            throw new ArgumentException($"Expected {expectedLength} RGBA values, received {rgbaPixels.Length}.", nameof(rgbaPixels));
        }

        Width = width;
        Height = height;
        pixels = rgbaPixels.ToArray();
    }

    public int Width { get; }

    public int Height { get; }

    public ReadOnlySpan<byte> Pixels => pixels;

    public static TexturePixelBuffer CreateSolid(int width, int height, byte red, byte green, byte blue, byte alpha = byte.MaxValue)
    {
        if (width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width));
        }

        if (height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height));
        }

        var pixels = new byte[checked(width * height * 4)];
        for (var offset = 0; offset < pixels.Length; offset += 4)
        {
            pixels[offset] = red;
            pixels[offset + 1] = green;
            pixels[offset + 2] = blue;
            pixels[offset + 3] = alpha;
        }

        return new TexturePixelBuffer(width, height, pixels);
    }
}
