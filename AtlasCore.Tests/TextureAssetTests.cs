namespace AtlasCore.Tests;

[TestClass]
public sealed class TextureAssetTests
{
    [TestMethod]
    public void Constructor_CreatesOpaqueMaskAtSourceDimensions()
    {
        var asset = new TextureAsset("decal", "decal.png", 32, 16, TextureColorSpace.Linear);

        Assert.AreEqual(32, asset.Width);
        Assert.AreEqual(16, asset.Height);
        Assert.AreEqual(TextureColorSpace.Linear, asset.ColorSpace);
        Assert.AreEqual(32, asset.AlphaMask.Width);
        Assert.AreEqual(16, asset.AlphaMask.Height);
        Assert.AreEqual(byte.MaxValue, asset.AlphaMask.GetValue(31, 15));
    }

    [TestMethod]
    public void SetValue_DoesNotChangeSourcePathOrDimensions()
    {
        var asset = new TextureAsset("normal", "normal.tga", 64, 64);

        asset.AlphaMask.SetValue(10, 12, 32);

        Assert.AreEqual("normal.tga", asset.SourcePath);
        Assert.AreEqual(64, asset.Width);
        Assert.AreEqual(64, asset.Height);
        Assert.AreEqual((byte)32, asset.AlphaMask.GetValue(10, 12));
    }

    [TestMethod]
    public void ClearAndReset_RestoreKnownMaskStates()
    {
        var asset = new TextureAsset("base", "base.png", 8, 8);

        asset.AlphaMask.Clear();
        Assert.AreEqual(byte.MinValue, asset.AlphaMask.GetValue(4, 4));

        asset.AlphaMask.Reset();
        Assert.AreEqual(byte.MaxValue, asset.AlphaMask.GetValue(4, 4));
    }

    [TestMethod]
    public void Clone_CreatesIndependentMaskBuffer()
    {
        var asset = new TextureAsset("roughness", "roughness.jpg", 8, 8);
        asset.AlphaMask.SetValue(3, 3, 20);

        var clone = asset.AlphaMask.Clone();
        clone.SetValue(3, 3, 200);

        Assert.AreEqual((byte)20, asset.AlphaMask.GetValue(3, 3));
        Assert.AreEqual((byte)200, clone.GetValue(3, 3));
        Assert.AreNotSame(asset.AlphaMask, clone);
    }

    [TestMethod]
    public void GetValueRejectsCoordinatesOutsideMask()
    {
        var asset = new TextureAsset("ao", "ao.png", 8, 8);

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => asset.AlphaMask.GetValue(8, 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => asset.AlphaMask.GetValue(0, -1));
    }
}
