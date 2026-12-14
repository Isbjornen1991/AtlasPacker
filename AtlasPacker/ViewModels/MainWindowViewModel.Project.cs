using System.IO;
using System.Text.Json;
using AtlasCore;
using AtlasPacker.Persistence;

namespace AtlasPacker.ViewModels;

public sealed partial class MainWindowViewModel
{
    public void SaveProject(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("Project file path cannot be empty.", nameof(filePath));
        }

        var fullPath = Path.GetFullPath(filePath);
        var projectDirectory = Path.GetDirectoryName(fullPath)!;
        var project = new AtlasProjectFile
        {
            Version = 2,
            TextureChannels = TextureChannels.Select(channel => new AtlasProjectChannel
            {
                Id = channel.Id,
                Name = channel.Name,
                Format = channel.Format,
                Fallback = channel.Fallback
            }).ToList(),
            AtlasWidth = AtlasWidth,
            AtlasHeight = AtlasHeight,
            IsResolutionLocked = IsResolutionLocked,
            HorizontalSlots = HorizontalSlots,
            VerticalSlots = VerticalSlots,
            GlobalScalePercent = GlobalScalePercent,
            GlobalSlotPadding = GlobalSlotPadding,
            AtlasOuterPadding = AtlasOuterPadding,
            EnginePreset = EnginePreset,
            ChannelMode = ChannelMode,
            ExportPresetName = SelectedExportPreset.Name,
            GlobalBackgroundPath = globalBackgroundPath is null ? null : Path.GetRelativePath(projectDirectory, globalBackgroundPath),
            CustomExportPreset = SelectedExportPreset.CustomDefinition is { } customPreset
                ? CustomExportPresetProjectData.FromPreset(customPreset)
                : null,
            AssetGroups = ImportedAssets.Select(group => new AtlasProjectAssetGroup
            {
                Id = group.Id,
                DisplayName = group.DisplayName,
                IsAutomaticGroup = group.IsAutomaticGroup,
                Textures = group.Maps.Select(pair => new AtlasProjectTexture
                {
                    SourcePath = Path.GetRelativePath(projectDirectory, pair.Value.SourcePath),
                    MapName = pair.Key.Name
                }).ToList()
            }).ToList(),
            Slots = atlasGrid.Slots.Select(slot => new AtlasProjectSlot
            {
                Index = slot.Index,
                AssetId = slot.AssetId,
                IsLocked = slot.IsLocked,
                OffsetX = slot.OffsetX,
                OffsetY = slot.OffsetY,
                Scale = slot.Scale,
                Padding = slot.Padding,
                BackgroundMode = slot.BackgroundMode,
                CustomBackgroundPath = slot.CustomBackgroundPath is null ? null : Path.GetRelativePath(projectDirectory, slot.CustomBackgroundPath),
                MaskLayers = slot.MaskLayers.Select(layer => new AtlasProjectMaskLayer
                {
                    Name = layer.Name,
                    IsEnabled = layer.IsEnabled,
                    Strokes = layer.Strokes.Select(stroke => new AtlasProjectMaskStroke
                    {
                        Mode = (int)stroke.Mode,
                        BrushSize = stroke.BrushSize,
                        BrushShape = (int)stroke.BrushShape,
                        Opacity = stroke.Opacity,
                        Points = stroke.Points.Select(point => new AtlasProjectMaskPoint { X = point.X, Y = point.Y }).ToList()
                    }).ToList()
                }).ToList()
            }).ToList()
        };

        var json = JsonSerializer.Serialize(project, new JsonSerializerOptions { WriteIndented = true });
        AtomicFileSet.WriteAll([(fullPath, stagedPath => File.WriteAllText(stagedPath, json))]);
        StatusMessage = $"Saved project to {fullPath}. Texture files remain linked at their current paths.";
    }

    public void LoadProject(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("Project file path cannot be empty.", nameof(filePath));
        }

        var fullPath = Path.GetFullPath(filePath);
        var project = JsonSerializer.Deserialize<AtlasProjectFile>(File.ReadAllText(fullPath))
            ?? throw new InvalidDataException("The selected file does not contain a valid Atlas Packer Core project.");
        ValidateProject(project);

        var projectDirectory = Path.GetDirectoryName(fullPath)!;
        var stagedBackgrounds = new Dictionary<string, ImportedTextureViewModel>(StringComparer.OrdinalIgnoreCase);
        var stagedGlobalBackgroundPath = ResolveBackgroundPath(project.GlobalBackgroundPath, projectDirectory);
        var stagedGlobalBackground = stagedGlobalBackgroundPath is null
            ? null
            : LoadProjectBackground(stagedGlobalBackgroundPath, stagedBackgrounds);
        var stagedChannels = project.Version == 1
            ? TextureChannelDefinition.CreateDefaults().Select(channel => channel.Clone()).ToArray()
            : project.TextureChannels.Select(channel => new TextureChannelDefinition(channel.Id, channel.Name.Trim(), channel.Format, channel.Fallback)).ToArray();
        var validChannelIds = stagedChannels.Select(channel => channel.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var stagedGroups = new List<ImportedTextureGroupViewModel>(project.AssetGroups.Count);
        var stagedGroupIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var groupData in project.AssetGroups)
        {
            if (string.IsNullOrWhiteSpace(groupData.Id) || string.IsNullOrWhiteSpace(groupData.DisplayName)
                || !stagedGroupIds.Add(groupData.Id) || groupData.Textures.Count == 0)
            {
                throw new InvalidDataException("The project contains an invalid or duplicate imported texture group.");
            }

            var group = new ImportedTextureGroupViewModel(groupData.Id, groupData.DisplayName, groupData.IsAutomaticGroup);
            var usedMapTypes = new HashSet<TextureMapType>();
            foreach (var textureData in groupData.Textures)
            {
                TextureMapType mapType;
                var validMapType = project.Version == 1
                    ? TextureMapType.TryFromLegacyValue(textureData.MapType, out mapType)
                    : TextureMapType.TryParse(textureData.MapName, out mapType) && validChannelIds.Contains(mapType.Name);
                if (string.IsNullOrWhiteSpace(textureData.SourcePath) || !validMapType || !usedMapTypes.Add(mapType))
                {
                    throw new InvalidDataException($"Texture group '{groupData.DisplayName}' contains invalid map data.");
                }

                var sourcePath = Path.IsPathRooted(textureData.SourcePath)
                    ? textureData.SourcePath
                    : Path.Combine(projectDirectory, textureData.SourcePath);
                if (!File.Exists(sourcePath))
                {
                    throw new FileNotFoundException($"A source texture referenced by '{groupData.DisplayName}' could not be found.", sourcePath);
                }

                group.TryAdd(mapType, ImportedTextureViewModel.Load(sourcePath));
            }

            stagedGroups.Add(group);
        }

        var stagedGrid = new AtlasGrid(project.HorizontalSlots, project.VerticalSlots, project.AtlasWidth, project.AtlasHeight);
        var stagedSlots = project.Slots.OrderBy(slot => slot.Index).ToArray();
        var assetIds = stagedGroups.Select(group => group.Id).ToHashSet(StringComparer.Ordinal);
        for (var index = 0; index < stagedSlots.Length; index++)
        {
            var slotData = stagedSlots[index];
            if (slotData.Index != index || slotData.AssetId is not null && !assetIds.Contains(slotData.AssetId))
            {
                throw new InvalidDataException("The project contains an invalid slot assignment.");
            }

            if (slotData.AssetId is string assetId && !stagedGrid.TryPlace(assetId, index))
            {
                throw new InvalidDataException($"Could not restore the asset in slot {index + 1}.");
            }

            stagedGrid.Slots[index].OffsetX = slotData.OffsetX;
            stagedGrid.Slots[index].OffsetY = slotData.OffsetY;
            stagedGrid.Slots[index].Scale = slotData.Scale;
            stagedGrid.Slots[index].Padding = slotData.Padding >= 0
                ? slotData.Padding
                : Math.Clamp(slotData.InnerPadding + slotData.OuterPadding, 0, 256);
            stagedGrid.Slots[index].BackgroundMode = slotData.BackgroundMode;
            stagedGrid.Slots[index].CustomBackgroundPath = ResolveBackgroundPath(slotData.CustomBackgroundPath, projectDirectory);
            if (slotData.BackgroundMode == SlotBackgroundMode.Custom && stagedGrid.Slots[index].CustomBackgroundPath is string customBackgroundPath)
            {
                LoadProjectBackground(customBackgroundPath, stagedBackgrounds);
            }
            if (slotData.MaskLayers.Count > 0)
            {
                if (slotData.AssetId is not string maskAssetId)
                {
                    throw new InvalidDataException("An unoccupied slot cannot contain mask layers.");
                }

                var group = stagedGroups.First(item => string.Equals(item.Id, maskAssetId, StringComparison.Ordinal));
                var sourceTexture = GetMaskSourceTexture(group);
                foreach (var layerData in slotData.MaskLayers)
                {
                    var layer = new AlphaMaskLayer(layerData.Name, sourceTexture.Width, sourceTexture.Height) { IsEnabled = layerData.IsEnabled };
                    var strokes = layerData.Strokes.Select(strokeData =>
                    {
                        if (strokeData.Points.Any(point => point.X < 0 || point.X >= sourceTexture.Width || point.Y < 0 || point.Y >= sourceTexture.Height))
                        {
                            throw new InvalidDataException("A saved mask stroke contains coordinates outside its source image.");
                        }

                        var stroke = new MaskStroke((MaskPaintMode)strokeData.Mode, strokeData.BrushSize, strokeData.Opacity, (MaskBrushShape)strokeData.BrushShape);
                        foreach (var point in strokeData.Points)
                        {
                            stroke.Points.Add(new MaskPoint(point.X, point.Y));
                        }

                        return stroke;
                    }).ToArray();
                    layer.ReplaceStrokes(strokes);
                    stagedGrid.Slots[index].MaskLayers.Add(layer);
                }
            }

            if (slotData.IsLocked)
            {
                stagedGrid.SetSlotLocked(index, true);
            }
        }

        CustomExportPreset? projectCustomPreset = null;
        if (project.CustomExportPreset is not null)
        {
            projectCustomPreset = project.CustomExportPreset.ToPreset();
            var channelFormats = stagedChannels.ToDictionary(channel => channel.Id, channel => channel.Format, StringComparer.OrdinalIgnoreCase);
            var availableMapNames = channelFormats.Keys.Append(nameof(TextureMapType.PaintedMask))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            CustomExportPresetStore.Validate([projectCustomPreset], availableMapNames, channelFormats);
            var conflictingPreset = ExportPresets.FirstOrDefault(option => string.Equals(option.Name, projectCustomPreset.Name, StringComparison.OrdinalIgnoreCase));
            if (conflictingPreset is not null && conflictingPreset.Template is not null)
            {
                throw new InvalidDataException($"The project custom preset '{projectCustomPreset.Name}' conflicts with a built-in preset.");
            }
        }

        SetTextureChannels(stagedChannels);
        ImportedAssets.Clear();
        foreach (var group in stagedGroups)
        {
            ImportedAssets.Add(group);
        }

        atlasGrid = stagedGrid;
        globalBackgroundPath = stagedGlobalBackgroundPath;
        globalBackgroundTexture = stagedGlobalBackground;
        backgroundTextureCache.Clear();
        foreach (var (backgroundPath, texture) in stagedBackgrounds)
        {
            backgroundTextureCache.Add(backgroundPath, texture);
        }
        OnPropertyChanged(nameof(GlobalBackgroundPath));
        OnPropertyChanged(nameof(GlobalBackgroundDescription));
        OnPropertyChanged(nameof(GlobalBackgroundPreview));
        IsResolutionLocked = project.IsResolutionLocked;
        HorizontalSlots = project.HorizontalSlots;
        VerticalSlots = project.VerticalSlots;
        AtlasWidth = project.AtlasWidth;
        AtlasHeight = project.AtlasHeight;
        GlobalScalePercent = project.GlobalScalePercent;
        globalSlotPadding = project.GlobalSlotPadding >= 0
            ? project.GlobalSlotPadding
            : Math.Clamp(project.GlobalInnerPadding + project.GlobalOuterPadding, 0, 256);
        atlasOuterPadding = project.AtlasOuterPadding;
        OnPropertyChanged(nameof(GlobalSlotPadding));
        OnPropertyChanged(nameof(AtlasOuterPadding));
        EnginePreset = project.EnginePreset;
        ChannelMode = project.ChannelMode;
        if (projectCustomPreset is not null)
        {
            var previousPreset = ExportPresets.FirstOrDefault(option => string.Equals(option.Name, projectCustomPreset.Name, StringComparison.OrdinalIgnoreCase));
            if (previousPreset is not null)
            {
                ExportPresets.Remove(previousPreset);
            }

            var projectPresetOption = new ExportPresetOption(projectCustomPreset.Name, null, projectCustomPreset);
            ExportPresets.Add(projectPresetOption);
            SelectedExportPreset = projectPresetOption;
        }
        else
        {
            SelectedExportPreset = ExportPresets.Single(option => option.Name == project.ExportPresetName);
        }

        Slots.Clear();
        foreach (var slot in atlasGrid.Slots)
        {
            var slotViewModel = new AtlasSlotViewModel(slot);
            slotViewModel.SetGlobalScale(GlobalScalePercent / 100);
            slotViewModel.SetAtlasLayout(AtlasWidth, AtlasHeight, HorizontalSlots, VerticalSlots, AtlasOuterPadding);
            slotViewModel.Refresh(ImportedAssets.FirstOrDefault(group => string.Equals(group.Id, slot.AssetId, StringComparison.Ordinal)), GetSelectedDisplayMapType());
            Slots.Add(slotViewModel);
        }

        selectedSlotIndexes.Clear();
        selectedSlotIndex = null;
        SetSelectedAssets([]);
        StatusMessage = $"Opened project '{Path.GetFileNameWithoutExtension(fullPath)}'.";
        NotifySelectedSlotChanged();
    }

    private static void ValidateProject(AtlasProjectFile project)
    {
        if (project.Version is not (1 or 2))
        {
            throw new InvalidDataException($"Project version {project.Version} is not supported.");
        }

        if (project.AtlasWidth is < 256 or > 4096 || project.AtlasHeight is < 256 or > 4096
            || project.IsResolutionLocked && project.AtlasWidth != project.AtlasHeight
            || project.HorizontalSlots is < 1 or > 16 || project.VerticalSlots is < 1 or > 16
            || !double.IsFinite(project.GlobalScalePercent) || project.GlobalScalePercent is < 10 or > 400
            || project.GlobalSlotPadding is < -1 or > 256
            || project.GlobalInnerPadding is < 0 or > 128 || project.GlobalOuterPadding is < 0 or > 128
            || project.AtlasOuterPadding is < 0 or > 128
            || !EngineOptions.Values.Contains(project.EnginePreset, StringComparer.Ordinal)
            || !ChannelModeOptions.Values.Contains(project.ChannelMode, StringComparer.Ordinal)
            || project.AssetGroups is null || project.AssetGroups.Any(group => group is null || group.Textures is null)
            || project.Slots is null || project.Slots.Any(slot => slot is null)
            || project.Version == 2 && (project.TextureChannels is null || project.TextureChannels.Count == 0
                || project.TextureChannels.Any(channel => channel is null || string.IsNullOrWhiteSpace(channel.Id)
                    || string.IsNullOrWhiteSpace(channel.Name) || !Enum.IsDefined(channel.Format) || !Enum.IsDefined(channel.Fallback))
                || project.TextureChannels.Select(channel => channel.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() != project.TextureChannels.Count
                || project.TextureChannels.Select(channel => channel.Name.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != project.TextureChannels.Count)
            || project.Slots.Count != project.HorizontalSlots * project.VerticalSlots
            || (!ExportPresetsForValidation.Contains(project.ExportPresetName)
                && (project.CustomExportPreset is null || !string.Equals(project.CustomExportPreset.Name, project.ExportPresetName, StringComparison.Ordinal)))
            || (project.CustomExportPreset is not null && ExportPresetsForValidation.Contains(project.ExportPresetName))
            || project.Slots.Any(slot => !double.IsFinite(slot.OffsetX) || slot.OffsetX is < -0.25 or > 0.25
                || !double.IsFinite(slot.OffsetY) || slot.OffsetY is < -0.25 or > 0.25
                || !double.IsFinite(slot.Scale) || slot.Scale is < 0.1 or > 4.0
                || slot.Padding is < -1 or > 256
                || slot.InnerPadding is < 0 or > 128 || slot.OuterPadding is < 0 or > 128
                || slot.MaskLayers is null || slot.MaskLayers.Count > 256
                || !Enum.IsDefined(slot.BackgroundMode)
                || slot.BackgroundMode == SlotBackgroundMode.Custom && string.IsNullOrWhiteSpace(slot.CustomBackgroundPath)
                || slot.AssetId is null && slot.MaskLayers.Count > 0
                || slot.MaskLayers.Any(layer => layer is null || string.IsNullOrWhiteSpace(layer.Name)
                    || layer.Strokes is null || layer.Strokes.Count > 100_000
                    || layer.Strokes.Any(stroke => stroke is null || stroke.Mode is < 0 or > 1
                        || stroke.BrushSize is < 1 or > 512 || stroke.BrushShape is < 0 or > 1
                        || stroke.Points is null || stroke.Points.Count is < 1 or > 1_000_000
                        || stroke.Points.Any(point => point is null)))))
        {
            throw new InvalidDataException("The project settings or slot transforms are missing or outside supported limits.");
        }
    }

    private static string? ResolveBackgroundPath(string? path, string projectDirectory)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        var resolvedPath = Path.IsPathRooted(path) ? path : Path.Combine(projectDirectory, path);
        if (!File.Exists(resolvedPath))
        {
            throw new FileNotFoundException("A background image referenced by the project could not be found.", resolvedPath);
        }

        return Path.GetFullPath(resolvedPath);
    }

    private static ImportedTextureViewModel LoadProjectBackground(
        string path,
        IDictionary<string, ImportedTextureViewModel> stagedBackgrounds)
    {
        if (!stagedBackgrounds.TryGetValue(path, out var texture))
        {
            texture = ImportedTextureViewModel.Load(path);
            stagedBackgrounds.Add(path, texture);
        }

        return texture;
    }

    private static readonly HashSet<string> ExportPresetsForValidation =
    [
        "Separate map atlases",
        "Unity ORM (AO / Roughness / Metallic)",
        "Unreal ORM (AO / Roughness / Metallic)"
    ];
}
