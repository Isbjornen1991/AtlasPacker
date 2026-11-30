namespace AtlasCore.Tests;

[TestClass]
public sealed class TextureMapNameParserTests
{
    [DataTestMethod]
    [DataRow("allianceflag_base.png", "allianceflag", TextureMapType.BaseColor)]
    [DataRow("allianceflag_roughness.tga", "allianceflag", TextureMapType.Roughness)]
    [DataRow("allianceflag_NORMAL.jpg", "allianceflag", TextureMapType.Normal)]
    [DataRow("allianceflag-metallic.png", "allianceflag", TextureMapType.Metallic)]
    [DataRow("allianceflag.AO.png", "allianceflag", TextureMapType.AmbientOcclusion)]
    [DataRow("allianceflag_opacity.tif", "allianceflag", TextureMapType.Alpha)]
    public void TryParse_RecognizesCommonMapSuffixes(string fileName, string expectedName, TextureMapType expectedType)
    {
        var parsed = TextureMapNameParser.TryParse(fileName, out var assetName, out var mapType);

        Assert.IsTrue(parsed);
        Assert.AreEqual(expectedName, assetName);
        Assert.AreEqual(expectedType, mapType);
    }

    [TestMethod]
    public void TryParse_LeavesUnrecognizedAndUnseparatedNamesAlone()
    {
        Assert.IsFalse(TextureMapNameParser.TryParse("allianceflag_export.png", out var unknownName, out _));
        Assert.AreEqual("allianceflag_export", unknownName);
        Assert.IsFalse(TextureMapNameParser.TryParse("allianceflag.png", out var plainName, out _));
        Assert.AreEqual("allianceflag", plainName);
        Assert.IsFalse(TextureMapNameParser.TryParse("_normal.png", out _, out _));
        Assert.IsFalse(TextureMapNameParser.TryParse(" ", out _, out _));
    }
}
