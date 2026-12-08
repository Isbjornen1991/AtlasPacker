using System.IO;
using System.Text.Json;

namespace AtlasPacker;

public static class CustomExportPresetStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AtlasPacker",
        "ExportPresets.json");

    public static IReadOnlyList<CustomExportPreset> Load(
        string? filePath = null,
        IReadOnlyDictionary<string, TextureChannelFormat>? availableChannelFormats = null)
    {
        var presetFilePath = filePath ?? FilePath;
        if (!File.Exists(presetFilePath))
        {
            return [];
        }

        var presets = JsonSerializer.Deserialize<List<CustomExportPreset>>(File.ReadAllText(presetFilePath))
            ?? throw new InvalidDataException("The custom export preset file is invalid.");
        Validate(presets, availableChannelFormats: availableChannelFormats);
        return presets;
    }

    public static void Save(
        IEnumerable<CustomExportPreset> presets,
        string? filePath = null,
        IReadOnlySet<string>? availableMapNames = null,
        IReadOnlyDictionary<string, TextureChannelFormat>? availableChannelFormats = null)
    {
        var snapshot = presets.Select(preset => preset.Clone()).ToList();
        Validate(snapshot, availableMapNames, availableChannelFormats);
        var presetFilePath = filePath ?? FilePath;
        var directory = Path.GetDirectoryName(presetFilePath)!;
        Directory.CreateDirectory(directory);
        File.WriteAllText(presetFilePath, JsonSerializer.Serialize(snapshot, JsonOptions));
    }

    public static void Validate(
        IReadOnlyCollection<CustomExportPreset> presets,
        IReadOnlySet<string>? availableMapNames = null,
        IReadOnlyDictionary<string, TextureChannelFormat>? availableChannelFormats = null)
    {
        availableChannelFormats ??= TextureChannelDefinition.CreateDefaults()
            .ToDictionary(channel => channel.Id, channel => channel.Format, StringComparer.OrdinalIgnoreCase);
        if (presets.Any(preset => preset is null || string.IsNullOrWhiteSpace(preset.Name) || preset.Textures.Count == 0))
        {
            throw new InvalidDataException("Each custom preset needs a name and at least one output texture.");
        }

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var preset in presets)
        {
            if (!names.Add(preset.Name.Trim()))
            {
                throw new InvalidDataException($"The preset name '{preset.Name}' is used more than once.");
            }

            var suffixes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var texture in preset.Textures)
            {
                if (string.IsNullOrWhiteSpace(texture.Suffix) || texture.Suffix.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
                    || !suffixes.Add(texture.Suffix.Trim()))
                {
                    throw new InvalidDataException($"Preset '{preset.Name}' has an empty, invalid, or duplicate output suffix.");
                }

                var maps = texture.OutputType == CustomExportOutputType.RgbAndAlpha
                    ? new[] { texture.RgbMap, texture.AlphaMap }
                    : new[] { texture.RedMap, texture.GreenMap, texture.BlueMap, texture.AlphaMap };
                if (texture.OutputType == CustomExportOutputType.RgbAndAlpha && string.IsNullOrWhiteSpace(texture.RgbMap)
                    || maps.All(string.IsNullOrWhiteSpace))
                {
                    throw new InvalidDataException($"Output '{texture.Suffix}' in preset '{preset.Name}' must map an RGB input and at least one output channel.");
                }

                if (maps.Any(map => !string.IsNullOrWhiteSpace(map)
                    && (!AtlasCore.TextureMapType.TryParse(map, out var mapType)
                        || availableMapNames is not null && !availableMapNames.Contains(mapType.Name)
                            && mapType != AtlasCore.TextureMapType.PaintedMask))
                    || !Enum.IsDefined(texture.OutputType))
                {
                    throw new InvalidDataException($"Preset '{preset.Name}' contains an unsupported texture map.");
                }

                var assignments = texture.OutputType == CustomExportOutputType.RgbAndAlpha
                    ? new[] { (Map: texture.RgbMap, IsRgb: true, Destination: "RGB"), (Map: texture.AlphaMap, IsRgb: false, Destination: "Alpha") }
                    : new[]
                    {
                        (Map: texture.RedMap, IsRgb: false, Destination: "Red"),
                        (Map: texture.GreenMap, IsRgb: false, Destination: "Green"),
                        (Map: texture.BlueMap, IsRgb: false, Destination: "Blue"),
                        (Map: texture.AlphaMap, IsRgb: false, Destination: "Alpha")
                    };
                foreach (var assignment in assignments.Where(assignment => !string.IsNullOrWhiteSpace(assignment.Map)))
                {
                    var mapType = new AtlasCore.TextureMapType(assignment.Map.Trim());
                    if (mapType == AtlasCore.TextureMapType.PaintedMask)
                    {
                        if (!assignment.IsRgb)
                        {
                            continue;
                        }

                        throw new InvalidDataException($"Painted Mask in preset '{preset.Name}' must use a grayscale channel output, not RGB.");
                    }

                    if (!availableChannelFormats.TryGetValue(mapType.Name, out var format))
                    {
                        if (availableMapNames?.Contains(mapType.Name) == true)
                        {
                            throw new InvalidDataException($"The format for map '{mapType.Name}' in preset '{preset.Name}' is unavailable.");
                        }

                        continue;
                    }

                    var compatible = assignment.IsRgb
                        ? TextureChannelDefinition.IsRgbFormat(format)
                        : TextureChannelDefinition.IsScalarFormat(format);
                    if (!compatible)
                    {
                        var expectedFormat = assignment.IsRgb ? "an RGB-capable" : "a grayscale";
                        throw new InvalidDataException($"Map '{mapType.Name}' in preset '{preset.Name}' must use {expectedFormat} channel format for the {assignment.Destination} output.");
                    }
                }
            }
        }
    }
}
