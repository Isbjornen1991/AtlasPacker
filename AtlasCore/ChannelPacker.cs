namespace AtlasCore;

public sealed class ChannelPacker
{
    public const int NormalX = 128;
    public const int NeutralNormalY = 128;
    public const int NeutralNormalZ = 255;

    private static readonly IReadOnlyDictionary<TextureMapType, byte> fallbackValues =
        new Dictionary<TextureMapType, byte>
        {
            [TextureMapType.BaseColor] = 0,
            [TextureMapType.Normal] = NeutralNormalZ,
            [TextureMapType.Roughness] = 255,
            [TextureMapType.Metallic] = 0,
            [TextureMapType.AmbientOcclusion] = 255,
            [TextureMapType.Alpha] = 255
        };

    public IReadOnlyDictionary<TextureMapType, byte> FallbackValues => fallbackValues;

    public byte[] Pack(
        int width,
        int height,
        ExportTemplate template,
        IReadOnlyDictionary<TextureMapType, byte[]>? channelSources,
        AlphaMaskBuffer? alphaMask = null)
    {
        if (width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width));
        }

        if (height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height));
        }

        ArgumentNullException.ThrowIfNull(template);

        if (alphaMask is not null && (alphaMask.Width != width || alphaMask.Height != height))
        {
            throw new ArgumentException("Alpha mask dimensions must match the packed dimensions.", nameof(alphaMask));
        }

        channelSources ??= new Dictionary<TextureMapType, byte[]>();
        var pixelCount = width * height;
        var output = new byte[pixelCount * 4];

        Array.Fill(output, byte.MaxValue);
        foreach (var channel in template.ChannelMap)
        {
            var source = GetSource(channel.Value, channelSources, pixelCount);
            var targetOffset = ChannelOffset(channel.Key);

            for (var pixel = 0; pixel < pixelCount; pixel++)
            {
                output[(pixel * 4) + targetOffset] = source[pixel];
            }
        }

        if (alphaMask is not null)
        {
            for (var pixel = 0; pixel < pixelCount; pixel++)
            {
                var x = pixel % width;
                var y = pixel / width;
                var maskValue = alphaMask.GetValue(x, y);
                var pixelOffset = pixel * 4;
                for (var channel = 0; channel < 4; channel++)
                {
                    output[pixelOffset + channel] = (byte)((output[pixelOffset + channel] * maskValue + 127) / 255);
                }
            }
        }

        return output;
    }

    private static byte[] GetSource(
        TextureMapType mapType,
        IReadOnlyDictionary<TextureMapType, byte[]> channelSources,
        int pixelCount)
    {
        if (channelSources.TryGetValue(mapType, out var source))
        {
            if (source.Length != pixelCount)
            {
                throw new ArgumentException($"The {mapType} channel has {source.Length} values instead of {pixelCount}.", nameof(channelSources));
            }

            return source;
        }

        var sourceFallback = new byte[pixelCount];
        Array.Fill(sourceFallback, fallbackValues[mapType]);
        return sourceFallback;
    }

    private static int ChannelOffset(PackedChannel channel)
    {
        return channel switch
        {
            PackedChannel.Red => 0,
            PackedChannel.Green => 1,
            PackedChannel.Blue => 2,
            PackedChannel.Alpha => 3,
            _ => throw new ArgumentOutOfRangeException(nameof(channel))
        };
    }
}
