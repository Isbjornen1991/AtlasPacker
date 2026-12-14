using AtlasCore;

namespace AtlasCore.Tests;

[TestClass]
public sealed class AtlasExporterTests
{
    [TestMethod]
    public void Compose_CentersSmallImagesWithoutUpscaling()
    {
        var grid = new AtlasGrid(1, 1, 3, 3);
        var image = new TexturePixelBuffer(1, 1, [10, 20, 30, 255]);
        var images = new Dictionary<int, TexturePixelBuffer> { [0] = image };

        var result = new AtlasExporter().Compose(grid, images);
        var centerPixel = ((1 * 3) + 1) * 4;

        Assert.AreEqual(3, result.Width);
        Assert.AreEqual(3, result.Height);
        Assert.AreEqual((byte)10, result.Pixels[centerPixel]);
        Assert.AreEqual((byte)20, result.Pixels[centerPixel + 1]);
        Assert.AreEqual((byte)30, result.Pixels[centerPixel + 2]);
        Assert.AreEqual((byte)255, result.Pixels[centerPixel + 3]);
        Assert.AreEqual((byte)0, result.Pixels[0]);
    }

    [TestMethod]
    public void Compose_AlphaBlendsForegroundOverSlotBackgroundAndDrawsBackgroundInEmptySlots()
    {
        var grid = new AtlasGrid(2, 1, 2, 1);
        grid.TryPlace("foreground", 0);
        var foreground = new TexturePixelBuffer(1, 1, [255, 0, 0, 128]);
        var background = new TexturePixelBuffer(1, 1, [0, 0, 255, 255]);
        var images = new Dictionary<int, TexturePixelBuffer> { [0] = foreground };
        var backgrounds = new Dictionary<int, TexturePixelBuffer>
        {
            [0] = background,
            [1] = new TexturePixelBuffer(1, 1, [20, 40, 60, 255])
        };

        var result = new AtlasExporter().Compose(grid, images, slotBackgrounds: backgrounds);

        Assert.AreEqual((byte)128, result.Pixels[0]);
        Assert.AreEqual((byte)0, result.Pixels[1]);
        Assert.AreEqual((byte)127, result.Pixels[2]);
        Assert.AreEqual((byte)255, result.Pixels[3]);
        Assert.AreEqual((byte)20, result.Pixels[4]);
        Assert.AreEqual((byte)40, result.Pixels[5]);
        Assert.AreEqual((byte)60, result.Pixels[6]);
        Assert.AreEqual((byte)255, result.Pixels[7]);
    }

    [TestMethod]
    public void Compose_ScalesImageDownProportionallyToFitCell()
    {
        var grid = new AtlasGrid(1, 1, 2, 2);
        var image = new TexturePixelBuffer(4, 2,
        [
            1, 0, 0, 255, 2, 0, 0, 255, 3, 0, 0, 255, 4, 0, 0, 255,
            5, 0, 0, 255, 6, 0, 0, 255, 7, 0, 0, 255, 8, 0, 0, 255
        ]);
        var images = new Dictionary<int, TexturePixelBuffer> { [0] = image };

        var result = new AtlasExporter().Compose(grid, images);

        Assert.AreEqual((byte)1, result.Pixels[0]);
        Assert.AreEqual((byte)3, result.Pixels[4]);
        Assert.AreEqual((byte)0, result.Pixels[8]);
        Assert.AreEqual((byte)0, result.Pixels[12]);
        Assert.AreEqual((byte)0, result.Pixels[11]);
    }

    [TestMethod]
    public void Compose_AppliesSlotOffsetWithinCell()
    {
        var grid = new AtlasGrid(1, 1, 3, 3);
        grid.Slots[0].OffsetX = 1.0 / 6.0;
        var image = new TexturePixelBuffer(1, 1, [80, 90, 100, 255]);
        var images = new Dictionary<int, TexturePixelBuffer> { [0] = image };

        var result = new AtlasExporter().Compose(grid, images);
        var shiftedPixel = ((1 * 3) + 2) * 4;
        var originalPixel = ((1 * 3) + 1) * 4;

        Assert.AreEqual((byte)80, result.Pixels[shiftedPixel]);
        Assert.AreEqual((byte)0, result.Pixels[originalPixel]);
    }

    [TestMethod]
    public void Compose_ScalesUpWhenExplicitlyRequestedAndClipsToSlot()
    {
        var grid = new AtlasGrid(1, 1, 2, 2);
        grid.Slots[0].Scale = 2;
        var image = new TexturePixelBuffer(1, 1, [80, 90, 100, 255]);
        var images = new Dictionary<int, TexturePixelBuffer> { [0] = image };

        var result = new AtlasExporter().Compose(grid, images);

        Assert.AreEqual((byte)80, result.Pixels[0]);
        Assert.AreEqual((byte)80, result.Pixels[4]);
        Assert.AreEqual((byte)80, result.Pixels[8]);
        Assert.AreEqual((byte)80, result.Pixels[12]);
    }

    [TestMethod]
    public void Compose_AppliesMaskToImageAlphaAndPreservesTransparentBackground()
    {
        var grid = new AtlasGrid(1, 1, 1, 1);
        var image = new TexturePixelBuffer(1, 1, [50, 60, 70, 200]);
        var images = new Dictionary<int, TexturePixelBuffer> { [0] = image };
        var mask = new AlphaMaskBuffer(1, 1);
        mask.SetValue(0, 0, 128);
        var masks = new Dictionary<int, AlphaMaskBuffer> { [0] = mask };

        var result = new AtlasExporter().Compose(grid, images, masks);

        Assert.AreEqual((byte)50, result.Pixels[0]);
        Assert.AreEqual((byte)60, result.Pixels[1]);
        Assert.AreEqual((byte)70, result.Pixels[2]);
        Assert.AreEqual((byte)100, result.Pixels[3]);
    }

    [TestMethod]
    public void Compose_FillsMissingMapOnlyForOccupiedSlots()
    {
        var grid = new AtlasGrid(3, 1, 3, 1);
        grid.TryPlace("with-map", 0);
        grid.TryPlace("without-map", 1);
        var images = new Dictionary<int, TexturePixelBuffer>
        {
            [0] = new(1, 1, [10, 20, 30, 255])
        };

        var result = new AtlasExporter().Compose(grid, images, missingImageFallback: new Rgba32(128, 128, 255));

        Assert.AreEqual((byte)10, result.Pixels[0]);
        Assert.AreEqual((byte)128, result.Pixels[4]);
        Assert.AreEqual((byte)128, result.Pixels[5]);
        Assert.AreEqual((byte)255, result.Pixels[6]);
        Assert.AreEqual((byte)0, result.Pixels[8]);
        Assert.AreEqual((byte)0, result.Pixels[11]);
    }

    [TestMethod]
    public void ComposePackedChannels_PacksOrmAndUsesMissingMapFallbacksPerSlot()
    {
        var grid = new AtlasGrid(2, 1, 2, 1);
        grid.TryPlace("complete", 0);
        grid.TryPlace("partial", 1);
        var slotMaps = new Dictionary<int, IReadOnlyDictionary<TextureMapType, TexturePixelBuffer>>
        {
            [0] = new Dictionary<TextureMapType, TexturePixelBuffer>
            {
                [TextureMapType.AmbientOcclusion] = new(1, 1, [10, 10, 10, 255]),
                [TextureMapType.Roughness] = new(1, 1, [20, 20, 20, 255]),
                [TextureMapType.Metallic] = new(1, 1, [30, 30, 30, 255])
            },
            [1] = new Dictionary<TextureMapType, TexturePixelBuffer>
            {
                [TextureMapType.Roughness] = new(1, 1, [40, 40, 40, 255])
            }
        };

        var result = new AtlasExporter().ComposePackedChannels(grid, slotMaps, ExportTemplate.UnityOrm);

        Assert.AreEqual((byte)10, result.Pixels[0]);
        Assert.AreEqual((byte)20, result.Pixels[1]);
        Assert.AreEqual((byte)30, result.Pixels[2]);
        Assert.AreEqual((byte)255, result.Pixels[3]);
        Assert.AreEqual((byte)255, result.Pixels[4]);
        Assert.AreEqual((byte)40, result.Pixels[5]);
        Assert.AreEqual((byte)0, result.Pixels[6]);
        Assert.AreEqual((byte)255, result.Pixels[7]);
    }

    [TestMethod]
    public void ComposePackedChannels_PreservesRgbMapAndAppliesAlphaMapAndMask()
    {
        var grid = new AtlasGrid(1, 1, 1, 1);
        grid.TryPlace("asset", 0);
        var slotMaps = new Dictionary<int, IReadOnlyDictionary<TextureMapType, TexturePixelBuffer>>
        {
            [0] = new Dictionary<TextureMapType, TexturePixelBuffer>
            {
                [TextureMapType.BaseColor] = new(1, 1, [10, 80, 170, 128]),
                [TextureMapType.Alpha] = new(1, 1, [40, 40, 40, 255])
            }
        };
        var mask = new AlphaMaskBuffer(1, 1);
        mask.SetValue(0, 0, 128);
        var masks = new Dictionary<int, AlphaMaskBuffer> { [0] = mask };
        var template = new ExportTemplate("RGB with alpha", "_Color", null, null, null, TextureMapType.Alpha, TextureMapType.BaseColor);

        var result = new AtlasExporter().ComposePackedChannels(grid, slotMaps, template, masks);

        Assert.AreEqual((byte)10, result.Pixels[0]);
        Assert.AreEqual((byte)80, result.Pixels[1]);
        Assert.AreEqual((byte)170, result.Pixels[2]);
        Assert.AreEqual((byte)10, result.Pixels[3]);
    }

    [TestMethod]
    public void ComposePackedChannels_AppliesMaskOnlyToAlphaAndSupportsPaintedMaskAsSource()
    {
        var grid = new AtlasGrid(1, 1, 1, 1);
        grid.TryPlace("asset", 0);
        var slotMaps = new Dictionary<int, IReadOnlyDictionary<TextureMapType, TexturePixelBuffer>>
        {
            [0] = new Dictionary<TextureMapType, TexturePixelBuffer>
            {
                [TextureMapType.Roughness] = new(1, 1, [40, 40, 40, 255]),
                [TextureMapType.PaintedMask] = new(1, 1, [80, 80, 80, 255])
            }
        };
        var mask = new AlphaMaskBuffer(1, 1);
        mask.SetValue(0, 0, 128);
        var masks = new Dictionary<int, AlphaMaskBuffer> { [0] = mask };
        var template = new ExportTemplate("Mask output", "_Mask", TextureMapType.Roughness, null, TextureMapType.PaintedMask);

        var result = new AtlasExporter().ComposePackedChannels(grid, slotMaps, template, masks);

        Assert.AreEqual((byte)40, result.Pixels[0]);
        Assert.AreEqual((byte)255, result.Pixels[1]);
        Assert.AreEqual((byte)80, result.Pixels[2]);
        Assert.AreEqual((byte)128, result.Pixels[3]);
    }

    [TestMethod]
    public void ComposePackedChannels_DoesNotApplyPaintedMaskTwiceWhenMappedToAlpha()
    {
        var grid = new AtlasGrid(1, 1, 1, 1);
        grid.TryPlace("asset", 0);
        var slotMaps = new Dictionary<int, IReadOnlyDictionary<TextureMapType, TexturePixelBuffer>>
        {
            [0] = new Dictionary<TextureMapType, TexturePixelBuffer>
            {
                [TextureMapType.PaintedMask] = new(1, 1, [80, 80, 80, 255])
            }
        };
        var mask = new AlphaMaskBuffer(1, 1);
        mask.SetValue(0, 0, 80);
        var masks = new Dictionary<int, AlphaMaskBuffer> { [0] = mask };
        var template = new ExportTemplate("Mask alpha", "_Mask", null, null, null, TextureMapType.PaintedMask);

        var result = new AtlasExporter().ComposePackedChannels(grid, slotMaps, template, masks);

        Assert.AreEqual((byte)80, result.Pixels[3]);
    }

    [TestMethod]
    public void BuiltInTemplates_DoNotMapPaintedMaskByDefault()
    {
        Assert.IsFalse(ExportTemplate.UnityOrm.SourceMapTypes.Contains(TextureMapType.PaintedMask));
        Assert.IsFalse(ExportTemplate.UnrealOrm.SourceMapTypes.Contains(TextureMapType.PaintedMask));
        Assert.IsFalse(ExportTemplate.UnityBaseColor.SourceMapTypes.Contains(TextureMapType.PaintedMask));
    }

    [TestMethod]
    public void Compose_AppliesSlotPaddingAsTransparentInsets()
    {
        var grid = new AtlasGrid(1, 1, 5, 5);
        grid.Slots[0].Padding = 2;
        var image = new TexturePixelBuffer(5, 5, Enumerable.Repeat(new byte[] { 70, 80, 90, 255 }, 25).SelectMany(pixel => pixel).ToArray());

        var result = new AtlasExporter().Compose(grid, new Dictionary<int, TexturePixelBuffer> { [0] = image });
        var centerPixel = ((2 * 5) + 2) * 4;
        var adjacentPixel = ((1 * 5) + 2) * 4;

        Assert.AreEqual((byte)70, result.Pixels[centerPixel]);
        Assert.AreEqual((byte)255, result.Pixels[centerPixel + 3]);
        Assert.AreEqual((byte)0, result.Pixels[adjacentPixel + 3]);
    }

    [TestMethod]
    public void Compose_AppliesAtlasOuterPaddingWithoutChangingOutputDimensions()
    {
        var grid = new AtlasGrid(1, 1, 5, 5);
        var image = new TexturePixelBuffer(5, 5, Enumerable.Repeat(new byte[] { 70, 80, 90, 255 }, 25).SelectMany(pixel => pixel).ToArray());

        var result = new AtlasExporter().Compose(grid, new Dictionary<int, TexturePixelBuffer> { [0] = image }, atlasOuterPadding: 1);
        var insetPixel = ((1 * 5) + 1) * 4;

        Assert.AreEqual(5, result.Width);
        Assert.AreEqual(5, result.Height);
        Assert.AreEqual((byte)70, result.Pixels[insetPixel]);
        Assert.AreEqual((byte)0, result.Pixels[3]);
        Assert.AreEqual((byte)0, result.Pixels[3 * 4]);
    }

    [TestMethod]
    public void Compose_FillsEveryPixelWhenAtlasDimensionsDoNotDivideEvenlyIntoGrid()
    {
        var grid = new AtlasGrid(4, 5, 8, 11);
        var assetIds = Enumerable.Range(0, grid.SlotCount).Select(index => $"asset-{index}");
        grid.TryPlaceMany(assetIds, out var unplaced);

        var result = new AtlasExporter().Compose(
            grid,
            new Dictionary<int, TexturePixelBuffer>(),
            missingImageFallback: new Rgba32(12, 34, 56, 255));

        Assert.AreEqual(0, unplaced.Count);
        for (var offset = 0; offset < result.Pixels.Length; offset += 4)
        {
            Assert.AreEqual((byte)12, result.Pixels[offset]);
            Assert.AreEqual((byte)34, result.Pixels[offset + 1]);
            Assert.AreEqual((byte)56, result.Pixels[offset + 2]);
            Assert.AreEqual((byte)255, result.Pixels[offset + 3]);
        }
    }

    [TestMethod]
    public void Compose_AppliesGlobalScaleInAdditionToSlotScale()
    {
        var grid = new AtlasGrid(1, 1, 2, 2);
        var image = new TexturePixelBuffer(1, 1, [80, 90, 100, 255]);

        var result = new AtlasExporter().Compose(grid, new Dictionary<int, TexturePixelBuffer> { [0] = image }, globalScale: 2);

        for (var offset = 0; offset < result.Pixels.Length; offset += 4)
        {
            Assert.AreEqual((byte)80, result.Pixels[offset]);
            Assert.AreEqual((byte)90, result.Pixels[offset + 1]);
            Assert.AreEqual((byte)100, result.Pixels[offset + 2]);
            Assert.AreEqual((byte)255, result.Pixels[offset + 3]);
        }
    }

    [TestMethod]
    public void Compose_RejectsImageForInvalidSlotIndex()
    {
        var grid = new AtlasGrid(1, 1, 2, 2);
        var images = new Dictionary<int, TexturePixelBuffer>
        {
            [1] = new(1, 1, [0, 0, 0, 255])
        };

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new AtlasExporter().Compose(grid, images));
    }
}
