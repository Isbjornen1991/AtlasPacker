using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AtlasCore;
using AtlasPacker.Persistence;

namespace AtlasPacker.ViewModels;

public sealed partial class MainWindowViewModel
{
    public IReadOnlyList<CustomExportPreset> GetCustomExportPresets() => ExportPresets
        .Where(option => option.CustomDefinition is not null)
        .Select(option => option.CustomDefinition!.Clone())
        .ToArray();

    public void SaveCustomExportPresets(IEnumerable<CustomExportPreset> presets)
    {
        var snapshot = presets.Select(preset => preset.Clone()).ToArray();
        var channelFormats = TextureChannels.ToDictionary(channel => channel.Id, channel => channel.Format, StringComparer.OrdinalIgnoreCase);
        var availableMapNames = channelFormats.Keys.Append(nameof(TextureMapType.PaintedMask)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        CustomExportPresetStore.Validate(snapshot, availableMapNames, channelFormats);
        var builtInNames = ExportPresets.Where(option => option.Template is not null || option.CustomDefinition is null)
            .Select(option => option.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (snapshot.Any(preset => builtInNames.Contains(preset.Name.Trim())))
        {
            throw new InvalidDataException("Custom preset names cannot match built-in export presets.");
        }

        var selectedName = SelectedExportPreset.Name;
        CustomExportPresetStore.Save(snapshot, customExportPresetFilePath, availableMapNames, channelFormats);
        foreach (var existing in ExportPresets.Where(option => option.CustomDefinition is not null).ToArray())
        {
            ExportPresets.Remove(existing);
        }

        foreach (var preset in snapshot)
        {
            ExportPresets.Add(new ExportPresetOption(preset.Name, null, preset));
        }

        SelectedExportPreset = ExportPresets.FirstOrDefault(option => string.Equals(option.Name, selectedName, StringComparison.OrdinalIgnoreCase))
            ?? ExportPresets.First(option => option.Template is null && option.CustomDefinition is null);
        StatusMessage = $"Saved {snapshot.Length} custom export preset(s).";
    }

    public IReadOnlyList<string> GetExportFilePaths(string baseFilePath)
    {
        if (string.IsNullOrWhiteSpace(baseFilePath))
        {
            throw new ArgumentException("Export base path cannot be empty.", nameof(baseFilePath));
        }

        var extension = GetExportExtension(baseFilePath);
        var packedMapTypes = SelectedExportPreset.Templates.SelectMany(template => template.SourceMapTypes).ToHashSet();
        var mapTypes = GetPlacedMapTypes()
            .Where(mapType => !packedMapTypes.Contains(mapType))
            .ToArray();
        var directory = Path.GetDirectoryName(Path.GetFullPath(baseFilePath))!;
        var baseName = Path.GetFileNameWithoutExtension(baseFilePath);
        var paths = mapTypes
            .Select(mapType => Path.Combine(directory, $"{baseName}_{mapType}{extension}"))
            .ToList();

        var availableMapTypes = GetAvailableExportMapTypes();
        foreach (var template in SelectedExportPreset.Templates)
        {
            if (template.SourceMapTypes.Any(availableMapTypes.Contains))
            {
                var packedBaseName = Path.GetFileNameWithoutExtension(template.CreateFileName(baseName));
                paths.Add(Path.Combine(directory, $"{packedBaseName}{extension}"));
            }
        }

        if (paths.Distinct(StringComparer.OrdinalIgnoreCase).Count() != paths.Count)
        {
            throw new InvalidOperationException("The selected preset creates duplicate output filenames. Adjust its suffixes before exporting.");
        }

        return paths;
    }

    public IReadOnlyList<string> ExportAtlases(string baseFilePath)
    {
        var outputPaths = GetExportFilePaths(baseFilePath);
        if (outputPaths.Count == 0)
        {
            StatusMessage = "Place at least one image in the grid before exporting.";
            return outputPaths;
        }

        var atlasExporter = new AtlasExporter();
        var stagedOutputs = new List<(string DestinationPath, Action<string> Write)>(outputPaths.Count);
        var packedMapTypes = SelectedExportPreset.Templates.SelectMany(template => template.SourceMapTypes).ToHashSet();
        var mapTypes = GetPlacedMapTypes().Where(mapType => !packedMapTypes.Contains(mapType));
        var directory = Path.GetDirectoryName(Path.GetFullPath(baseFilePath))!;
        var baseName = Path.GetFileNameWithoutExtension(baseFilePath);
        var extension = GetExportExtension(baseFilePath);

        foreach (var mapType in mapTypes)
        {
            var slotImages = new Dictionary<int, TexturePixelBuffer>();
            var slotMasks = new Dictionary<int, AlphaMaskBuffer>();
            var slotBackgrounds = new Dictionary<int, TexturePixelBuffer>();
            if (mapType == TextureMapType.BaseColor)
            {
                foreach (var slot in atlasGrid.Slots)
                {
                    if (GetEffectiveBackground(slot) is { } background)
                    {
                        slotBackgrounds.Add(slot.Index, background.Pixels);
                    }
                }
            }

            foreach (var slot in atlasGrid.Slots.Where(slot => slot.AssetId is not null))
            {
                var group = ImportedAssets.FirstOrDefault(asset => string.Equals(asset.Id, slot.AssetId, StringComparison.Ordinal));
                if (group is null)
                {
                    continue;
                }

                if (group.Maps.TryGetValue(mapType, out var texture))
                {
                    slotImages.Add(slot.Index, texture.Pixels);
                    var mask = BuildEffectiveMask(slot, group, texture);
                    if (mask is not null)
                    {
                        slotMasks.Add(slot.Index, mask);
                    }
                }
            }

            var atlas = atlasExporter.Compose(atlasGrid, slotImages, slotMasks, GetMapFallback(mapType), GlobalScalePercent / 100, AtlasOuterPadding, slotBackgrounds);
            var outputPath = Path.Combine(directory, $"{baseName}_{mapType}{extension}");
            stagedOutputs.Add((outputPath, stagedPath => WriteImage(atlas, stagedPath)));
        }

        var availableMapTypes = GetAvailableExportMapTypes();
        foreach (var template in SelectedExportPreset.Templates.Where(template => template.SourceMapTypes.Any(availableMapTypes.Contains)))
        {
            var slotMaps = new Dictionary<int, IReadOnlyDictionary<TextureMapType, TexturePixelBuffer>>();
            var packedMasks = new Dictionary<int, AlphaMaskBuffer>();
            foreach (var slot in atlasGrid.Slots.Where(slot => slot.AssetId is not null))
            {
                var group = ImportedAssets.FirstOrDefault(asset => string.Equals(asset.Id, slot.AssetId, StringComparison.Ordinal));
                if (group is not null)
                {
                    var slotMapPixels = group.Maps.ToDictionary(pair => pair.Key, pair => pair.Value.Pixels);
                    var paintedMask = BuildPaintedMaskTexture(slot, group);
                    if (paintedMask is not null)
                    {
                        slotMapPixels[TextureMapType.PaintedMask] = paintedMask;
                    }

                    slotMaps[slot.Index] = slotMapPixels;
                    var representative = GetMaskSourceTexture(group);
                    var mask = BuildEffectiveMask(slot, group, representative);
                    if (mask is not null)
                    {
                        packedMasks.Add(slot.Index, mask);
                    }
                }
            }

            var packedAtlas = atlasExporter.ComposePackedChannels(atlasGrid, slotMaps, template, packedMasks, GlobalScalePercent / 100, AtlasOuterPadding, GetTextureFallbackValues());
            var packedBaseName = Path.GetFileNameWithoutExtension(template.CreateFileName(baseName));
            var packedOutputPath = Path.Combine(directory, $"{packedBaseName}{extension}");
            stagedOutputs.Add((packedOutputPath, stagedPath => WriteImage(packedAtlas, stagedPath)));
        }

        var writtenPaths = AtomicFileSet.WriteAll(stagedOutputs);
        StatusMessage = extension == ".jpg"
            ? $"Exported {writtenPaths.Count} JPEG atlas image(s) to {directory}. JPEG is lossy and does not preserve transparency."
            : $"Exported {writtenPaths.Count} atlas image(s) to {directory}.";
        return writtenPaths;
    }

    public bool TryGetMaskingData(int slotIndex, out ImportedTextureViewModel? texture, out IReadOnlyList<AlphaMaskLayer> layers)
    {
        texture = null;
        layers = [];
        if (slotIndex < 0 || slotIndex >= atlasGrid.SlotCount || atlasGrid.Slots[slotIndex].AssetId is not string assetId)
        {
            StatusMessage = "Select an occupied grid slot before opening Masking Mode.";
            return false;
        }

        var group = ImportedAssets.FirstOrDefault(asset => string.Equals(asset.Id, assetId, StringComparison.Ordinal));
        if (group is null || group.Maps.Count == 0)
        {
            StatusMessage = "The selected slot has no imported maps to mask.";
            return false;
        }

        texture = GetMaskSourceTexture(group);
        layers = atlasGrid.Slots[slotIndex].MaskLayers;
        return true;
    }

    public void SetSlotMaskLayers(int slotIndex, IEnumerable<AlphaMaskLayer> layers)
    {
        ArgumentNullException.ThrowIfNull(layers);
        if (slotIndex < 0 || slotIndex >= atlasGrid.SlotCount || atlasGrid.Slots[slotIndex].AssetId is not string assetId)
        {
            throw new ArgumentOutOfRangeException(nameof(slotIndex), "Mask layers can only be saved to an occupied slot.");
        }

        var group = ImportedAssets.FirstOrDefault(asset => string.Equals(asset.Id, assetId, StringComparison.Ordinal))
            ?? throw new InvalidOperationException("The slot references a texture set that is no longer imported.");
        var source = GetMaskSourceTexture(group);
        var clonedLayers = layers.Select(layer => layer.Clone()).ToArray();
        if (clonedLayers.Any(layer => layer.Width != source.Width || layer.Height != source.Height))
        {
            throw new ArgumentException("Every mask layer must match the selected slot image dimensions.", nameof(layers));
        }

        atlasGrid.Slots[slotIndex].MaskLayers.Clear();
        atlasGrid.Slots[slotIndex].MaskLayers.AddRange(clonedLayers);
        RefreshSlot(slotIndex);
        StatusMessage = $"Saved mask layers for slot {slotIndex + 1} in the project. Save the project to persist them to disk.";
    }

    private static ImportedTextureViewModel GetMaskSourceTexture(ImportedTextureGroupViewModel group) =>
        group.Maps.GetValueOrDefault(TextureMapType.BaseColor)
        ?? group.Maps.GetValueOrDefault(TextureMapType.Normal)
        ?? group.Maps.Values.First();

    private static AlphaMaskBuffer? BuildEffectiveMask(AtlasSlot slot, ImportedTextureGroupViewModel group, ImportedTextureViewModel texture)
    {
        var representative = GetMaskSourceTexture(group);
        var sourceAlpha = texture.Asset.ExistingAlphaMask ?? representative.Asset.ExistingAlphaMask;
        return AlphaMaskComposer.ComposeEffectiveMask(slot.MaskLayers, sourceAlpha, texture.Width, texture.Height);
    }

    private IEnumerable<TextureMapType> GetPlacedMapTypes()
    {
        return atlasGrid.Slots
            .Where(slot => slot.AssetId is not null)
            .SelectMany(slot => ImportedAssets.FirstOrDefault(asset => string.Equals(asset.Id, slot.AssetId, StringComparison.Ordinal))?.Maps.Keys ?? [])
            .Distinct()
            .OrderBy(mapType => mapType.Name, StringComparer.OrdinalIgnoreCase);
    }

    private HashSet<TextureMapType> GetAvailableExportMapTypes()
    {
        var mapTypes = GetPlacedMapTypes().ToHashSet();
        if (atlasGrid.Slots.Any(slot => slot.AssetId is not null && slot.MaskLayers.Count > 0))
        {
            mapTypes.Add(TextureMapType.PaintedMask);
        }

        return mapTypes;
    }

    private static TexturePixelBuffer? BuildPaintedMaskTexture(AtlasSlot slot, ImportedTextureGroupViewModel group)
    {
        var source = GetMaskSourceTexture(group);
        return AlphaMaskComposer.ComposePaintedMask(slot.MaskLayers, source.Width, source.Height);
    }

    private static string GetExportExtension(string baseFilePath)
    {
        return Path.GetExtension(baseFilePath).ToLowerInvariant() switch
        {
            "" or ".png" => ".png",
            ".tga" => ".tga",
            ".bmp" => ".bmp",
            ".jpg" or ".jpeg" => ".jpg",
            ".tif" or ".tiff" => ".tif",
            var extension => throw new NotSupportedException($"The export format '{extension}' is not supported. Choose PNG, TGA, BMP, JPEG, or TIFF.")
        };
    }

    private static void WriteImage(TexturePixelBuffer atlas, string outputPath)
    {
        if (Path.GetExtension(outputPath).Equals(".tga", StringComparison.OrdinalIgnoreCase))
        {
            WriteTga(atlas, outputPath);
            return;
        }

        var bgraPixels = new byte[atlas.Pixels.Length];
        for (var offset = 0; offset < bgraPixels.Length; offset += 4)
        {
            bgraPixels[offset] = atlas.Pixels[offset + 2];
            bgraPixels[offset + 1] = atlas.Pixels[offset + 1];
            bgraPixels[offset + 2] = atlas.Pixels[offset];
            bgraPixels[offset + 3] = atlas.Pixels[offset + 3];
        }

        BitmapSource bitmap = BitmapSource.Create(atlas.Width, atlas.Height, 96, 96, PixelFormats.Bgra32, null, bgraPixels, atlas.Width * 4);
        bitmap.Freeze();
        BitmapEncoder encoder = Path.GetExtension(outputPath).ToLowerInvariant() switch
        {
            ".bmp" => new BmpBitmapEncoder(),
            ".jpg" => new JpegBitmapEncoder { QualityLevel = 95 },
            ".tif" => new TiffBitmapEncoder(),
            _ => new PngBitmapEncoder()
        };

        if (encoder is JpegBitmapEncoder)
        {
            var opaqueBitmap = new FormatConvertedBitmap(bitmap, PixelFormats.Bgr24, null, 0);
            opaqueBitmap.Freeze();
            encoder.Frames.Add(BitmapFrame.Create(opaqueBitmap));
        }
        else
        {
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
        }

        using var stream = File.Create(outputPath);
        encoder.Save(stream);
    }

    private static void WriteTga(TexturePixelBuffer atlas, string outputPath)
    {
        var bgraPixels = new byte[atlas.Pixels.Length];
        for (var offset = 0; offset < bgraPixels.Length; offset += 4)
        {
            bgraPixels[offset] = atlas.Pixels[offset + 2];
            bgraPixels[offset + 1] = atlas.Pixels[offset + 1];
            bgraPixels[offset + 2] = atlas.Pixels[offset];
            bgraPixels[offset + 3] = atlas.Pixels[offset + 3];
        }

        using var stream = File.Create(outputPath);
        using var writer = new BinaryWriter(stream);
        writer.Write((byte)0);
        writer.Write((byte)0);
        writer.Write((byte)2);
        writer.Write(new byte[5]);
        writer.Write((ushort)0);
        writer.Write((ushort)0);
        writer.Write((ushort)atlas.Width);
        writer.Write((ushort)atlas.Height);
        writer.Write((byte)32);
        writer.Write((byte)0x28);
        writer.Write(bgraPixels);
    }

    private IReadOnlyDictionary<TextureMapType, byte> GetTextureFallbackValues() => TextureChannels
        .ToDictionary(channel => channel.MapType, channel => channel.Fallback switch
        {
            TextureChannelFallback.Black => (byte)0,
            TextureChannelFallback.White or TextureChannelFallback.NeutralNormal => byte.MaxValue,
            _ => (byte)128
        });

    private Rgba32 GetMapFallback(TextureMapType mapType)
    {
        if (mapType == TextureMapType.Normal)
        {
            return new Rgba32(128, 128, 255);
        }

        var definition = TextureChannels.FirstOrDefault(channel => channel.MapType == mapType);
        var value = definition?.Fallback switch
        {
            TextureChannelFallback.Black => (byte)0,
            TextureChannelFallback.White or TextureChannelFallback.NeutralNormal => byte.MaxValue,
            _ => (byte)128
        };
        return new Rgba32(value, value, value);
    }
}
