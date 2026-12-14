namespace AtlasCore;

public sealed class AtlasExporter
{
    public TexturePixelBuffer Compose(
        AtlasGrid grid,
        IReadOnlyDictionary<int, TexturePixelBuffer> slotImages,
        IReadOnlyDictionary<int, AlphaMaskBuffer>? slotMasks = null,
        Rgba32? missingImageFallback = null,
        double globalScale = 1.0,
        int atlasOuterPadding = 0,
        IReadOnlyDictionary<int, TexturePixelBuffer>? slotBackgrounds = null)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(slotImages);
        if (!double.IsFinite(globalScale) || globalScale <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(globalScale), "Global scale must be greater than zero.");
        }

        if (atlasOuterPadding is < 0 or > 128)
        {
            throw new ArgumentOutOfRangeException(nameof(atlasOuterPadding), "Atlas outer padding must be between 0 and 128 pixels.");
        }

        var atlasPixels = new byte[checked(grid.AtlasWidth * grid.AtlasHeight * 4)];
        if (slotBackgrounds is not null)
        {
            foreach (var (slotIndex, background) in slotBackgrounds)
            {
                if (slotIndex < 0 || slotIndex >= grid.SlotCount)
                {
                    throw new ArgumentOutOfRangeException(nameof(slotBackgrounds), $"Slot index {slotIndex} is outside the grid.");
                }

                ArgumentNullException.ThrowIfNull(background);
                var (left, top, right, bottom) = GetSlotBounds(grid, slotIndex, atlasOuterPadding);
                DrawBackground(background, atlasPixels, grid.AtlasWidth, left, top, right, bottom);
            }
        }

        foreach (var (slotIndex, source) in slotImages)
        {
            if (slotIndex < 0 || slotIndex >= grid.SlotCount)
            {
                throw new ArgumentOutOfRangeException(nameof(slotImages), $"Slot index {slotIndex} is outside the grid.");
            }

            ArgumentNullException.ThrowIfNull(source);
            AlphaMaskBuffer? mask = null;
            if (slotMasks is not null)
            {
                slotMasks.TryGetValue(slotIndex, out mask);
            }

            if (mask is not null && (mask.Width != source.Width || mask.Height != source.Height))
            {
                throw new ArgumentException($"Mask dimensions do not match the image in slot {slotIndex}.", nameof(slotMasks));
            }

            var (left, top, right, bottom) = GetSlotBounds(grid, slotIndex, atlasOuterPadding);
            var hasBackground = slotBackgrounds?.ContainsKey(slotIndex) == true;
            var slotWidth = right - left;
            var slotHeight = bottom - top;
            var slot = grid.Slots[slotIndex];
            var horizontalPadding = Math.Min(slot.Padding, Math.Max(0, (slotWidth - 1) / 2));
            var verticalPadding = Math.Min(slot.Padding, Math.Max(0, (slotHeight - 1) / 2));
            var contentLeft = left + horizontalPadding;
            var contentTop = top + verticalPadding;
            var contentRight = right - horizontalPadding;
            var contentBottom = bottom - verticalPadding;
            var contentWidth = Math.Max(1, contentRight - contentLeft);
            var contentHeight = Math.Max(1, contentBottom - contentTop);

            var fitScale = Math.Min(1.0, Math.Min((double)contentWidth / source.Width, (double)contentHeight / source.Height));
            var imageScale = fitScale * slot.Scale * globalScale;
            var drawWidth = Math.Max(1, (int)Math.Round(source.Width * imageScale, MidpointRounding.AwayFromZero));
            var drawHeight = Math.Max(1, (int)Math.Round(source.Height * imageScale, MidpointRounding.AwayFromZero));
            var imageLeft = contentLeft + ((contentWidth - drawWidth) / 2) + (int)Math.Round(slot.OffsetX * slotWidth, MidpointRounding.AwayFromZero);
            var imageTop = contentTop + ((contentHeight - drawHeight) / 2) + (int)Math.Round(slot.OffsetY * slotHeight, MidpointRounding.AwayFromZero);

            DrawImage(source, mask, atlasPixels, grid.AtlasWidth, drawWidth, drawHeight, imageLeft, imageTop,
                Math.Max(contentLeft, imageLeft), Math.Max(contentTop, imageTop), Math.Min(contentRight, imageLeft + drawWidth), Math.Min(contentBottom, imageTop + drawHeight), hasBackground);
        }

        if (missingImageFallback is Rgba32 fallback)
        {
            for (var slotIndex = 0; slotIndex < grid.SlotCount; slotIndex++)
            {
                if (!grid.Slots[slotIndex].IsOccupied || slotImages.ContainsKey(slotIndex) || slotBackgrounds?.ContainsKey(slotIndex) == true)
                {
                    continue;
                }

                FillSlot(grid, atlasPixels, slotIndex, fallback, atlasOuterPadding);
            }
        }

        return new TexturePixelBuffer(grid.AtlasWidth, grid.AtlasHeight, atlasPixels);
    }

    public TexturePixelBuffer ComposePackedChannels(
        AtlasGrid grid,
        IReadOnlyDictionary<int, IReadOnlyDictionary<TextureMapType, TexturePixelBuffer>> slotMaps,
        ExportTemplate template,
        IReadOnlyDictionary<int, AlphaMaskBuffer>? slotMasks = null,
        double globalScale = 1.0,
        int atlasOuterPadding = 0,
        IReadOnlyDictionary<TextureMapType, byte>? fallbackOverrides = null)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(slotMaps);
        ArgumentNullException.ThrowIfNull(template);

        var channelPacker = new ChannelPacker();
        var packedSlots = new Dictionary<int, TexturePixelBuffer>();
        foreach (var slot in grid.Slots.Where(slot => slot.IsOccupied))
        {
            if (!slotMaps.TryGetValue(slot.Index, out var maps) || maps.Count == 0)
            {
                continue;
            }

            var representative = maps.GetValueOrDefault(TextureMapType.BaseColor)
                ?? maps.GetValueOrDefault(TextureMapType.Normal)
                ?? maps.Values.First();
            var width = representative.Width;
            var height = representative.Height;
            var scalarSources = new Dictionary<TextureMapType, byte[]>();
            foreach (var mapType in template.ChannelMap.Values.Distinct())
            {
                if (maps.TryGetValue(mapType, out var map))
                {
                    var fallbackValue = fallbackOverrides is not null && fallbackOverrides.TryGetValue(mapType, out var configuredValue)
                        ? configuredValue
                        : ChannelPacker.GetFallbackValue(mapType);
                    scalarSources[mapType] = RasterizeScalarMap(map, width, height, fallbackValue);
                }
            }

            AlphaMaskBuffer? mask = null;
            if (slotMasks is not null)
            {
                slotMasks.TryGetValue(slot.Index, out mask);
            }

            if (template.ChannelMap.TryGetValue(PackedChannel.Alpha, out var alphaMap)
                && alphaMap == TextureMapType.PaintedMask)
            {
                mask = null;
            }

            var packedBytes = template.RgbMap is TextureMapType rgbMapType
                ? PackRgbAndAlpha(width, height, template, maps, rgbMapType, scalarSources, channelPacker, mask, fallbackOverrides)
                : channelPacker.Pack(width, height, template, scalarSources, mask, fallbackOverrides);
            packedSlots.Add(slot.Index, new TexturePixelBuffer(width, height, packedBytes));
        }

        return Compose(grid, packedSlots, globalScale: globalScale, atlasOuterPadding: atlasOuterPadding);
    }

    private static byte[] PackRgbAndAlpha(
        int width,
        int height,
        ExportTemplate template,
        IReadOnlyDictionary<TextureMapType, TexturePixelBuffer> maps,
        TextureMapType rgbMapType,
        IReadOnlyDictionary<TextureMapType, byte[]> scalarSources,
        ChannelPacker channelPacker,
        AlphaMaskBuffer? mask,
        IReadOnlyDictionary<TextureMapType, byte>? fallbackOverrides)
    {
        var pixelCount = checked(width * height);
        var output = new byte[checked(pixelCount * 4)];
        var fallbackValue = fallbackOverrides is not null && fallbackOverrides.TryGetValue(rgbMapType, out var configuredFallback)
            ? configuredFallback
            : ChannelPacker.GetFallbackValue(rgbMapType);
        var fallbackColor = rgbMapType == TextureMapType.Normal
            ? new Rgba32(ChannelPacker.NormalX, ChannelPacker.NeutralNormalY, ChannelPacker.NeutralNormalZ, byte.MaxValue)
            : new Rgba32(fallbackValue, fallbackValue, fallbackValue, byte.MaxValue);
        for (var pixel = 0; pixel < pixelCount; pixel++)
        {
            var pixelOffset = pixel * 4;
            output[pixelOffset] = fallbackColor.Red;
            output[pixelOffset + 1] = fallbackColor.Green;
            output[pixelOffset + 2] = fallbackColor.Blue;
            output[pixelOffset + 3] = fallbackColor.Alpha;
        }

        if (maps.TryGetValue(rgbMapType, out var rgbSource))
        {
            var rasterizedRgb = RasterizeColorMap(rgbSource, width, height);
            Buffer.BlockCopy(rasterizedRgb, 0, output, 0, rasterizedRgb.Length);
        }

        if (template.ChannelMap.TryGetValue(PackedChannel.Alpha, out var alphaMapType))
        {
            if (!scalarSources.TryGetValue(alphaMapType, out var alphaSource))
            {
                alphaSource = new byte[pixelCount];
                var alphaFallbackValue = fallbackOverrides is not null && fallbackOverrides.TryGetValue(alphaMapType, out var configuredAlphaFallback)
                    ? configuredAlphaFallback
                    : ChannelPacker.GetFallbackValue(alphaMapType);
                Array.Fill(alphaSource, alphaFallbackValue);
            }

            for (var pixel = 0; pixel < pixelCount; pixel++)
            {
                var pixelOffset = pixel * 4;
                output[pixelOffset + 3] = (byte)((alphaSource[pixel] * output[pixelOffset + 3] + 127) / 255);
            }
        }

        if (mask is not null)
        {
            for (var pixel = 0; pixel < pixelCount; pixel++)
            {
                var maskValue = mask.GetValue(pixel % width, pixel / width);
                var alphaOffset = (pixel * 4) + 3;
                output[alphaOffset] = (byte)((output[alphaOffset] * maskValue + 127) / 255);
            }
        }

        return output;
    }

    private static byte[] RasterizeColorMap(TexturePixelBuffer source, int width, int height)
    {
        var output = new byte[checked(width * height * 4)];
        var scale = Math.Min(1.0, Math.Min((double)width / source.Width, (double)height / source.Height));
        var drawWidth = Math.Max(1, Math.Min(width, (int)Math.Round(source.Width * scale, MidpointRounding.AwayFromZero)));
        var drawHeight = Math.Max(1, Math.Min(height, (int)Math.Round(source.Height * scale, MidpointRounding.AwayFromZero)));
        var offsetX = (width - drawWidth) / 2;
        var offsetY = (height - drawHeight) / 2;
        var sourcePixels = source.Pixels;

        for (var y = 0; y < drawHeight; y++)
        {
            var sourceY = Math.Min(source.Height - 1, (int)((long)y * source.Height / drawHeight));
            for (var x = 0; x < drawWidth; x++)
            {
                var sourceX = Math.Min(source.Width - 1, (int)((long)x * source.Width / drawWidth));
                var sourceOffset = ((sourceY * source.Width) + sourceX) * 4;
                var destinationOffset = (((offsetY + y) * width) + offsetX + x) * 4;
                output[destinationOffset] = sourcePixels[sourceOffset];
                output[destinationOffset + 1] = sourcePixels[sourceOffset + 1];
                output[destinationOffset + 2] = sourcePixels[sourceOffset + 2];
                output[destinationOffset + 3] = sourcePixels[sourceOffset + 3];
            }
        }

        return output;
    }

    private static byte[] RasterizeScalarMap(TexturePixelBuffer source, int width, int height, byte fallback)
    {
        var output = new byte[checked(width * height)];
        Array.Fill(output, fallback);
        var scale = Math.Min(1.0, Math.Min((double)width / source.Width, (double)height / source.Height));
        var drawWidth = Math.Max(1, Math.Min(width, (int)Math.Round(source.Width * scale, MidpointRounding.AwayFromZero)));
        var drawHeight = Math.Max(1, Math.Min(height, (int)Math.Round(source.Height * scale, MidpointRounding.AwayFromZero)));
        var offsetX = (width - drawWidth) / 2;
        var offsetY = (height - drawHeight) / 2;
        var sourcePixels = source.Pixels;

        for (var y = 0; y < drawHeight; y++)
        {
            var sourceY = Math.Min(source.Height - 1, (int)((long)y * source.Height / drawHeight));
            for (var x = 0; x < drawWidth; x++)
            {
                var sourceX = Math.Min(source.Width - 1, (int)((long)x * source.Width / drawWidth));
                var sourceOffset = ((sourceY * source.Width) + sourceX) * 4;
                output[((offsetY + y) * width) + offsetX + x] = sourcePixels[sourceOffset];
            }
        }

        return output;
    }

    private static void FillSlot(AtlasGrid grid, byte[] destination, int slotIndex, Rgba32 color, int atlasOuterPadding)
    {
        var (left, top, right, bottom) = GetSlotBounds(grid, slotIndex, atlasOuterPadding);

        for (var y = top; y < bottom; y++)
        {
            for (var x = left; x < right; x++)
            {
                var offset = ((y * grid.AtlasWidth) + x) * 4;
                destination[offset] = color.Red;
                destination[offset + 1] = color.Green;
                destination[offset + 2] = color.Blue;
                destination[offset + 3] = color.Alpha;
            }
        }
    }

    private static (int Left, int Top, int Right, int Bottom) GetSlotBounds(AtlasGrid grid, int slotIndex, int atlasOuterPadding)
    {
        var horizontalMargin = Math.Min(atlasOuterPadding, Math.Max(0, (grid.AtlasWidth - 1) / 2));
        var verticalMargin = Math.Min(atlasOuterPadding, Math.Max(0, (grid.AtlasHeight - 1) / 2));
        var contentWidth = grid.AtlasWidth - (horizontalMargin * 2);
        var contentHeight = grid.AtlasHeight - (verticalMargin * 2);
        var column = slotIndex % grid.HorizontalSlots;
        var row = slotIndex / grid.HorizontalSlots;
        var left = horizontalMargin + (column * contentWidth / grid.HorizontalSlots);
        var right = horizontalMargin + ((column + 1) * contentWidth / grid.HorizontalSlots);
        var top = verticalMargin + (row * contentHeight / grid.VerticalSlots);
        var bottom = verticalMargin + ((row + 1) * contentHeight / grid.VerticalSlots);
        return (left, top, right, bottom);
    }

    private static void DrawBackground(TexturePixelBuffer source, byte[] destination, int destinationWidth, int left, int top, int right, int bottom)
    {
        var width = right - left;
        var height = bottom - top;
        var scale = Math.Max((double)width / source.Width, (double)height / source.Height);
        var drawWidth = Math.Max(width, (int)Math.Ceiling(source.Width * scale));
        var drawHeight = Math.Max(height, (int)Math.Ceiling(source.Height * scale));
        var offsetX = left - ((drawWidth - width) / 2);
        var offsetY = top - ((drawHeight - height) / 2);
        BlendImage(source, destination, destinationWidth, drawWidth, drawHeight, offsetX, offsetY, left, top, right, bottom, null);
    }

    private static void DrawImage(
        TexturePixelBuffer source,
        AlphaMaskBuffer? mask,
        byte[] destination,
        int destinationWidth,
        int drawWidth,
        int drawHeight,
        int imageLeft,
        int imageTop,
        int clipLeft,
        int clipTop,
        int clipRight,
        int clipBottom,
        bool alphaBlend)
    {
        BlendImage(source, destination, destinationWidth, drawWidth, drawHeight, imageLeft, imageTop,
            clipLeft, clipTop, clipRight, clipBottom, mask, alphaBlend);
    }

    private static void BlendImage(
        TexturePixelBuffer source,
        byte[] destination,
        int destinationWidth,
        int drawWidth,
        int drawHeight,
        int imageLeft,
        int imageTop,
        int clipLeft,
        int clipTop,
        int clipRight,
        int clipBottom,
        AlphaMaskBuffer? mask,
        bool alphaBlend = true)
    {
        var sourcePixels = source.Pixels;
        for (var y = clipTop; y < clipBottom; y++)
        {
            var localY = y - imageTop;
            var sourceY = Math.Min(source.Height - 1, (int)((long)localY * source.Height / drawHeight));
            for (var x = clipLeft; x < clipRight; x++)
            {
                var localX = x - imageLeft;
                var sourceX = Math.Min(source.Width - 1, (int)((long)localX * source.Width / drawWidth));
                var sourceOffset = ((sourceY * source.Width) + sourceX) * 4;
                var destinationOffset = ((y * destinationWidth) + x) * 4;
                var sourceAlpha = sourcePixels[sourceOffset + 3];
                if (mask is not null)
                {
                    var maskValue = mask.GetValue(sourceX, sourceY);
                    sourceAlpha = (byte)((sourceAlpha * maskValue + 127) / 255);
                }

                if (!alphaBlend)
                {
                    destination[destinationOffset] = sourcePixels[sourceOffset];
                    destination[destinationOffset + 1] = sourcePixels[sourceOffset + 1];
                    destination[destinationOffset + 2] = sourcePixels[sourceOffset + 2];
                    destination[destinationOffset + 3] = sourceAlpha;
                    continue;
                }

                var destinationAlpha = destination[destinationOffset + 3];
                var outputAlpha = sourceAlpha + ((destinationAlpha * (255 - sourceAlpha) + 127) / 255);
                if (outputAlpha == 0)
                {
                    continue;
                }

                for (var channel = 0; channel < 3; channel++)
                {
                    var sourcePremultiplied = sourcePixels[sourceOffset + channel] * sourceAlpha;
                    var destinationPremultiplied = destination[destinationOffset + channel] * destinationAlpha * (255 - sourceAlpha) / 255;
                    destination[destinationOffset + channel] = (byte)((sourcePremultiplied + destinationPremultiplied + (outputAlpha / 2)) / outputAlpha);
                }

                destination[destinationOffset + 3] = (byte)outputAlpha;
            }
        }
    }
}
