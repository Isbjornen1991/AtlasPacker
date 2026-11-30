namespace AtlasCore;

public enum TextureColorSpace
{
    SRGB,
    Linear,
    Data
}

public sealed class TextureAsset
{
    private AlphaMaskBuffer? alphaMask;

    public TextureAsset(string id, string sourcePath, int width, int height, TextureColorSpace colorSpace = TextureColorSpace.SRGB)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("Asset ID cannot be empty.", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(sourcePath))
        {
            throw new ArgumentException("Source path cannot be empty.", nameof(sourcePath));
        }

        if (width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width));
        }

        if (height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height));
        }

        Id = id;
        SourcePath = sourcePath;
        Width = width;
        Height = height;
        ColorSpace = colorSpace;
    }

    public string Id { get; }

    public string SourcePath { get; }

    public int Width { get; }

    public int Height { get; }

    public TextureColorSpace ColorSpace { get; set; }

    public AlphaMaskBuffer? ExistingAlphaMask => alphaMask;

    public AlphaMaskBuffer AlphaMask => alphaMask ??= new AlphaMaskBuffer(Width, Height);
}
