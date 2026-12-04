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

    public static IReadOnlyList<CustomExportPreset> Load(string? filePath = null)
    {
        var presetFilePath = filePath ?? FilePath;
        if (!File.Exists(presetFilePath))
        {
            return [];
        }

        var presets = JsonSerializer.Deserialize<List<CustomExportPreset>>(File.ReadAllText(presetFilePath))
            ?? throw new InvalidDataException("The custom export preset file is invalid.");
        Validate(presets);
        return presets;
    }

    public static void Save(IEnumerable<CustomExportPreset> presets, string? filePath = null)
    {
        var snapshot = presets.Select(preset => preset.Clone()).ToList();
        Validate(snapshot);
        var presetFilePath = filePath ?? FilePath;
        var directory = Path.GetDirectoryName(presetFilePath)!;
        Directory.CreateDirectory(directory);
        File.WriteAllText(presetFilePath, JsonSerializer.Serialize(snapshot, JsonOptions));
    }

    public static void Validate(IReadOnlyCollection<CustomExportPreset> presets)
    {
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
                    && (!Enum.TryParse<AtlasCore.TextureMapType>(map, out var mapType) || !Enum.IsDefined(mapType)))
                    || !Enum.IsDefined(texture.OutputType))
                {
                    throw new InvalidDataException($"Preset '{preset.Name}' contains an unsupported texture map.");
                }
            }
        }
    }
}
