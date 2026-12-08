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
        ["emissive"] = TextureMapType.Emissive,
        ["emission"] = TextureMapType.Emissive,
        ["emit"] = TextureMapType.Emissive,
        ["height"] = TextureMapType.Height,
        ["displacement"] = TextureMapType.Height,
        ["disp"] = TextureMapType.Height,
        ["opacity"] = TextureMapType.Alpha,
        ["opac"] = TextureMapType.Opacity,
        ["transparency"] = TextureMapType.Opacity
    };

    public static bool TryParse(string fileName, out string assetName, out TextureMapType mapType) =>
        TryParse(fileName, [], out assetName, out mapType);

    public static bool TryParse(string fileName, IEnumerable<KeyValuePair<string, TextureMapType>> customChannels, out string assetName, out TextureMapType mapType)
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
            var customChannel = customChannels.FirstOrDefault(channel => string.Equals(channel.Key, suffix, StringComparison.OrdinalIgnoreCase));
            if (customChannel.Equals(default(KeyValuePair<string, TextureMapType>)))
            {
                assetName = stem;
                return false;
            }

            mapType = customChannel.Value;
        }

        assetName = stem[..separatorIndex];
        return true;
    }
}
