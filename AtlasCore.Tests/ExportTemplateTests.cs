namespace AtlasCore.Tests;

[TestClass]
public sealed class ExportTemplateTests
{
    [TestMethod]
    public void UnityOrmMapsAoRoughnessAndMetallicToRgb()
    {
        var template = ExportTemplate.UnityOrm;

        Assert.AreEqual(TextureMapType.AmbientOcclusion, template.ChannelMap[PackedChannel.Red]);
        Assert.AreEqual(TextureMapType.Roughness, template.ChannelMap[PackedChannel.Green]);
        Assert.AreEqual(TextureMapType.Metallic, template.ChannelMap[PackedChannel.Blue]);
        Assert.AreEqual("decal_ORM.png", template.CreateFileName("decal"));
    }

    [TestMethod]
    public void UnrealOrmUsesTheSameOrmChannelLayout()
    {
        var template = ExportTemplate.UnrealOrm;

        Assert.AreEqual(TextureMapType.AmbientOcclusion, template.ChannelMap[PackedChannel.Red]);
        Assert.AreEqual(TextureMapType.Roughness, template.ChannelMap[PackedChannel.Green]);
        Assert.AreEqual(TextureMapType.Metallic, template.ChannelMap[PackedChannel.Blue]);
    }

    [TestMethod]
    public void CreateFileNameRejectsEmptyAssetName()
    {
        Assert.ThrowsExactly<ArgumentException>(() => ExportTemplate.UnityOrm.CreateFileName(" "));
    }
}
