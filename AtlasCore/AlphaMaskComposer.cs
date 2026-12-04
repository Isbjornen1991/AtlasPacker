namespace AtlasCore;

public static class AlphaMaskComposer
{
    public static AlphaMaskBuffer? ComposeEffectiveMask(
        IEnumerable<AlphaMaskLayer> layers,
        AlphaMaskBuffer? sourceAlpha,
        int width,
        int height)
    {
        ArgumentNullException.ThrowIfNull(layers);
        var layerArray = layers.ToArray();
        AlphaMaskBuffer? paintedMask = layerArray.Length == 0
            ? null
            : AlphaMaskLayer.Compose(layerArray, layerArray[0].Width, layerArray[0].Height);

        if (paintedMask is null && sourceAlpha is null)
        {
            return null;
        }

        if (paintedMask is null)
        {
            return ResizeNearest(sourceAlpha!, width, height);
        }

        var result = ResizeNearest(paintedMask, width, height);
        if (sourceAlpha is null)
        {
            return result;
        }

        var resizedSourceAlpha = ResizeNearest(sourceAlpha, width, height);
        var resultValues = result.MutableValues;
        var sourceValues = resizedSourceAlpha.Values;
        for (var pixel = 0; pixel < resultValues.Length; pixel++)
        {
            resultValues[pixel] = Multiply(resultValues[pixel], sourceValues[pixel]);
        }

        return result;
    }

    public static AlphaMaskBuffer ResizeNearest(AlphaMaskBuffer source, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Width == width && source.Height == height)
        {
            return source.Clone();
        }

        var resized = new AlphaMaskBuffer(width, height);
        var sourceValues = source.Values;
        var destinationValues = resized.MutableValues;
        for (var y = 0; y < height; y++)
        {
            var sourceY = Math.Min(source.Height - 1, (int)((long)y * source.Height / height));
            for (var x = 0; x < width; x++)
            {
                var sourceX = Math.Min(source.Width - 1, (int)((long)x * source.Width / width));
                destinationValues[(y * width) + x] = sourceValues[(sourceY * source.Width) + sourceX];
            }
        }

        return resized;
    }

    public static TexturePixelBuffer? ComposePaintedMask(IEnumerable<AlphaMaskLayer> layers, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(layers);
        var layerArray = layers.ToArray();
        return layerArray.Length == 0
            ? null
            : ToGrayscaleTexture(AlphaMaskLayer.Compose(layerArray, width, height));
    }

    public static TexturePixelBuffer ToGrayscaleTexture(AlphaMaskBuffer mask)
    {
        ArgumentNullException.ThrowIfNull(mask);
        var pixels = new byte[checked(mask.Width * mask.Height * 4)];
        var maskValues = mask.Values;
        for (var pixel = 0; pixel < maskValues.Length; pixel++)
        {
            var offset = pixel * 4;
            pixels[offset] = maskValues[pixel];
            pixels[offset + 1] = maskValues[pixel];
            pixels[offset + 2] = maskValues[pixel];
            pixels[offset + 3] = byte.MaxValue;
        }

        return new TexturePixelBuffer(mask.Width, mask.Height, pixels);
    }

    public static byte Multiply(byte first, byte second) => (byte)((first * second + 127) / 255);
}
