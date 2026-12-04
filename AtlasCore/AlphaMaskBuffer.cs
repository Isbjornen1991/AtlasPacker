namespace AtlasCore;

public sealed class AlphaMaskBuffer
{
    private readonly byte[] values;

    public AlphaMaskBuffer(int width, int height)
    {
        if (width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width));
        }

        if (height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height));
        }

        Width = width;
        Height = height;
        values = new byte[checked(width * height)];
        Array.Fill(values, byte.MaxValue);
    }

    public int Width { get; }

    public int Height { get; }

    internal ReadOnlySpan<byte> Values => values;

    internal Span<byte> MutableValues => values;

    public byte GetValue(int x, int y)
    {
        ValidateCoordinates(x, y);
        return values[(y * Width) + x];
    }

    public void SetValue(int x, int y, byte value)
    {
        ValidateCoordinates(x, y);
        values[(y * Width) + x] = value;
    }

    public void Fill(byte value)
    {
        Array.Fill(values, value);
    }

    public void Clear()
    {
        Fill(byte.MinValue);
    }

    public void Reset()
    {
        Fill(byte.MaxValue);
    }

    public AlphaMaskBuffer Clone()
    {
        var clone = new AlphaMaskBuffer(Width, Height);
        Buffer.BlockCopy(values, 0, clone.values, 0, values.Length);
        return clone;
    }

    private void ValidateCoordinates(int x, int y)
    {
        if (x < 0 || x >= Width || y < 0 || y >= Height)
        {
            throw new ArgumentOutOfRangeException(nameof(x), "Mask coordinates must be inside the buffer.");
        }
    }
}
