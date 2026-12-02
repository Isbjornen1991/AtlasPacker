using AtlasCore;

namespace AtlasCore.Tests;

[TestClass]
public sealed class AlphaMaskLayerTests
{
    [TestMethod]
    public void Compose_AppliesEnabledLayersBottomToTopAndSupportsBothBrushModesOnOneStack()
    {
        var lower = new AlphaMaskLayer("Lower", 5, 5);
        var subtract = lower.BeginStroke(MaskPaintMode.Subtract, 1, byte.MaxValue);
        lower.AddPoint(subtract, new MaskPoint(2, 2));
        var upper = new AlphaMaskLayer("Upper", 5, 5);
        var add = upper.BeginStroke(MaskPaintMode.Add, 1, byte.MaxValue);
        upper.AddPoint(add, new MaskPoint(2, 2));

        var result = AlphaMaskLayer.Compose([upper, lower], 5, 5);

        Assert.AreEqual(byte.MaxValue, result.GetValue(2, 2));
        Assert.AreEqual(byte.MaxValue, result.GetValue(0, 0));

        var topSubtract = upper.BeginStroke(MaskPaintMode.Subtract, 1, byte.MaxValue);
        upper.AddPoint(topSubtract, new MaskPoint(2, 2));
        result = AlphaMaskLayer.Compose([upper, lower], 5, 5);

        Assert.AreEqual((byte)0, result.GetValue(2, 2));

        var revealAfterHide = upper.BeginStroke(MaskPaintMode.Add, 1, byte.MaxValue);
        upper.AddPoint(revealAfterHide, new MaskPoint(2, 2));
        result = AlphaMaskLayer.Compose([upper, lower], 5, 5);

        Assert.AreEqual(byte.MaxValue, result.GetValue(2, 2));
    }

    [TestMethod]
    public void Compose_IgnoresDisabledLayers()
    {
        var layer = new AlphaMaskLayer("Disabled", 3, 3) { IsEnabled = false };
        var stroke = layer.BeginStroke(MaskPaintMode.Subtract, 1, byte.MaxValue);
        layer.AddPoint(stroke, new MaskPoint(1, 1));

        var result = AlphaMaskLayer.Compose([layer], 3, 3);

        Assert.AreEqual(byte.MaxValue, result.GetValue(1, 1));
    }

    [TestMethod]
    public void Clone_PreservesLayerStateAndIndependentStrokes()
    {
        var layer = new AlphaMaskLayer("Paint", 4, 4) { IsEnabled = false };
        var stroke = layer.BeginStroke(MaskPaintMode.Subtract, 2, 128);
        layer.AddPoint(stroke, new MaskPoint(1, 1));

        var clone = layer.Clone();
        layer.ReplaceStrokes([]);

        Assert.AreEqual("Paint", clone.Name);
        Assert.IsFalse(clone.IsEnabled);
        Assert.AreEqual(1, clone.Strokes.Count);
        Assert.AreEqual((byte)127, clone.ApplyToMaskValue(byte.MaxValue, 1, 1));
        Assert.AreEqual(0, layer.Strokes.Count);
    }
}
