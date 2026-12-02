namespace AtlasCore.Tests;

[TestClass]
public sealed class ChannelPackerTests
{
    [TestMethod]
    public void PackUsesDeterministicMissingMapFallbacks()
    {
        var packer = new ChannelPacker();

        var result = packer.Pack(1, 1, ExportTemplate.UnityOrm, null);

        Assert.AreEqual((byte)255, result[0]);
        Assert.AreEqual((byte)255, result[1]);
        Assert.AreEqual((byte)0, result[2]);
        Assert.AreEqual((byte)255, result[3]);
    }

    [TestMethod]
    public void PackUsesSuppliedOrmChannels()
    {
        var packer = new ChannelPacker();
        var channels = new Dictionary<TextureMapType, byte[]>
        {
            [TextureMapType.AmbientOcclusion] = [12],
            [TextureMapType.Roughness] = [34],
            [TextureMapType.Metallic] = [56]
        };

        var result = packer.Pack(1, 1, ExportTemplate.UnityOrm, channels);

        Assert.AreEqual((byte)12, result[0]);
        Assert.AreEqual((byte)34, result[1]);
        Assert.AreEqual((byte)56, result[2]);
    }

    [TestMethod]
    public void PackAppliesAlphaMaskToEveryPackedPixel()
    {
        var packer = new ChannelPacker();
        var mask = new AlphaMaskBuffer(2, 1);
        mask.SetValue(0, 0, 20);
        mask.SetValue(1, 0, 180);

        var result = packer.Pack(2, 1, ExportTemplate.UnityOrm, null, mask);

        Assert.AreEqual((byte)20, result[3]);
        Assert.AreEqual((byte)180, result[7]);
    }

    [TestMethod]
    public void PackAppliesMaskOnlyToAlphaAndPreservesPackedDataChannels()
    {
        var packer = new ChannelPacker();
        var mask = new AlphaMaskBuffer(1, 1);
        mask.SetValue(0, 0, 128);
        var channels = new Dictionary<TextureMapType, byte[]>
        {
            [TextureMapType.AmbientOcclusion] = [100],
            [TextureMapType.Roughness] = [150],
            [TextureMapType.Metallic] = [200]
        };

        var result = packer.Pack(1, 1, ExportTemplate.UnityOrm, channels, mask);

        Assert.AreEqual((byte)100, result[0]);
        Assert.AreEqual((byte)150, result[1]);
        Assert.AreEqual((byte)200, result[2]);
        Assert.AreEqual((byte)128, result[3]);
    }

    [TestMethod]
    public void PackRejectsWrongSizedSourceChannel()
    {
        var packer = new ChannelPacker();
        var channels = new Dictionary<TextureMapType, byte[]>
        {
            [TextureMapType.Roughness] = [1, 2, 3]
        };

        Assert.ThrowsExactly<ArgumentException>(() => packer.Pack(2, 2, ExportTemplate.UnityOrm, channels));
    }

    [TestMethod]
    public void PackRejectsMaskWithDifferentDimensions()
    {
        var packer = new ChannelPacker();
        var mask = new AlphaMaskBuffer(1, 1);

        Assert.ThrowsExactly<ArgumentException>(() => packer.Pack(2, 2, ExportTemplate.UnityOrm, null, mask));
    }
}
