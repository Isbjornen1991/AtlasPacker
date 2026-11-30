using System.IO;

namespace AtlasCore;

public static class TextureMapNameParser
{
    private static readonly IReadOnlyDictionary<string, TextureMapType> suffixes = new Dictionary<string, TextureMapType>(StringComparer.OrdinalIgnoreCase)
    {
        ["base"] = TextureMapType.BaseColor,
        ["basecolor"] = TextureMapType.BaseColor,
        ["albedo"] = TextureMapType.BaseColor,
        ["diffuse"] = TextureMapType.BaseColor,
        ["color"] = TextureMapType.BaseColor,
        ["normal"] = TextureMapType.Normal,
        ["norm"] = TextureMapType.Normal,
        ["nrm"] = TextureMapType.Normal,
        ["roughness"] = TextureMapType.Roughness,
        ["rough"] = TextureMapType.Roughness,
        ["metallic"] = TextureMapType.Metallic,
        ["metalness"] = TextureMapType.Metallic,
        ["metal"] = TextureMapType.Metallic,
        ["ao"] = TextureMapType.AmbientOcclusion,
        ["ambientocclusion"] = TextureMapType.AmbientOcclusion,
        ["occlusion"] = TextureMapType.AmbientOcclusion,
        ["alpha"] = TextureMapType.Alpha,
        ["opacity"] = TextureMapType.Alpha
    };

    public static bool TryParse(string fileName, out string assetName, out TextureMapType mapType)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            assetName = string.Empty;
            mapType = default;
            return false;
        }

        var stem = Path.GetFileNameWithoutExtension(fileName);
        var separatorIndex = stem.LastIndexOfAny(['_', '-', '.']);
        if (separatorIndex <= 0 || separatorIndex == stem.Length - 1)
        {
            assetName = stem;
            mapType = default;
            return false;
        }

        var suffix = stem[(separatorIndex + 1)..];
        if (!suffixes.TryGetValue(suffix, out mapType))
        {
            assetName = stem;
            return false;
        }

        assetName = stem[..separatorIndex];
        return true;
    }
}
