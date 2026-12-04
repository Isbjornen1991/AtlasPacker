using AtlasCore;

namespace AtlasCore.Tests;

[TestClass]
public sealed class AlphaMaskComposerTests
{
    [TestMethod]
    public void ComposeEffectiveMask_ResizesAndCombinesPaintedAndSourceAlpha()
    {
        var layer = new AlphaMaskLayer("Paint", 2, 1);
        var stroke = layer.BeginStroke(MaskPaintMode.Subtract, 1, 128);
        layer.AddPoint(stroke, new MaskPoint(0, 0));
        var sourceAlpha = new AlphaMaskBuffer(4, 1);
        sourceAlpha.SetValue(0, 0, 128);
        sourceAlpha.SetValue(1, 0, 128);
        sourceAlpha.SetValue(2, 0, 255);
        sourceAlpha.SetValue(3, 0, 255);

        var result = AlphaMaskComposer.ComposeEffectiveMask([layer], sourceAlpha, 4, 1);

        Assert.IsNotNull(result);
        Assert.AreEqual((byte)64, result.GetValue(0, 0));
        Assert.AreEqual((byte)64, result.GetValue(1, 0));
        Assert.AreEqual((byte)255, result.GetValue(2, 0));
        Assert.AreEqual((byte)255, result.GetValue(3, 0));
    }

    [TestMethod]
    public void ComposeEffectiveMask_DoesNotMultiplySourceAlphaWhenNoPaintedMaskExists()
    {
        var sourceAlpha = new AlphaMaskBuffer(2, 1);
        sourceAlpha.SetValue(0, 0, 128);
        sourceAlpha.SetValue(1, 0, 255);

        var result = AlphaMaskComposer.ComposeEffectiveMask([], sourceAlpha, 2, 1);

        Assert.IsNotNull(result);
        Assert.AreEqual((byte)128, result.GetValue(0, 0));
        Assert.AreEqual(byte.MaxValue, result.GetValue(1, 0));
    }

    [TestMethod]
    public void ToGrayscaleTexture_UsesMaskForRgbAndOpaqueAlpha()
    {
        var mask = new AlphaMaskBuffer(1, 1);
        mask.SetValue(0, 0, 73);

        var texture = AlphaMaskComposer.ToGrayscaleTexture(mask);
        var pixels = texture.Pixels;

        CollectionAssert.AreEqual(new byte[] { 73, 73, 73, byte.MaxValue }, pixels.ToArray());
    }
}
