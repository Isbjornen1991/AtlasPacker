using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AtlasCore;
using AtlasPacker.Commands;

namespace AtlasPacker.ViewModels;

public sealed class MainWindowViewModel : INotifyPropertyChanged
{
    private AtlasGrid atlasGrid = new(4, 4, 1024, 1024);
    private int horizontalSlots = 4;
    private int verticalSlots = 4;
    private int atlasWidth = 1024;
    private int atlasHeight = 1024;
    private double globalScalePercent = 100;
    private int? selectedSlotIndex;
    private string? selectedAssetId;
    private IReadOnlyList<string> selectedAssetIds = [];
    private ExportPresetOption selectedExportPreset = new("Separate map atlases", null);
    private string statusMessage = "Import images to get started. Select an image and a slot to place it.";

    public MainWindowViewModel()
    {
        Slots = new ObservableCollection<AtlasSlotViewModel>(atlasGrid.Slots.Select(slot => new AtlasSlotViewModel(slot)));
        ImportedAssets = new ObservableCollection<ImportedTextureGroupViewModel>();
        UpdateCanvasLayout();
        AtlasResolutions = [256, 512, 1024, 2048, 4096];
        ExportPresets =
        [
            new ExportPresetOption("Separate map atlases", null),
            new ExportPresetOption("Unity ORM (AO / Roughness / Metallic)", ExportTemplate.UnityOrm),
            new ExportPresetOption("Unreal ORM (AO / Roughness / Metallic)", ExportTemplate.UnrealOrm)
        ];
        SelectedExportPreset = ExportPresets[0];

        RemoveAssetCommand = new DelegateCommand(_ => RemoveSelectedAsset(), _ => SelectedAssetId is not null);
        GroupSelectedAssetsCommand = new DelegateCommand(_ => GroupSelectedAssets(selectedAssetIds), _ => selectedAssetIds.Count > 1);
        AddSelectedAssetsToGridCommand = new DelegateCommand(_ => AddSelectedAssetsToGrid(), _ => selectedAssetIds.Count > 0);
        SelectSlotCommand = new DelegateCommand(SelectSlot);
        AssignAssetCommand = new DelegateCommand(_ => AssignSelectedAsset(), _ => SelectedSlot is not null && SelectedAssetId is not null);
        ToggleLockCommand = new DelegateCommand(_ => ToggleSelectedSlotLock(), _ => SelectedSlot is not null);
        ClearSlotCommand = new DelegateCommand(_ => ClearSelectedSlot(), _ => SelectedSlot is { IsOccupied: true, IsLocked: false });
        ResetTransformCommand = new DelegateCommand(_ => ResetSelectedSlotTransform(), _ => SelectedSlot is { IsOccupied: true });
        MoveSelectedSlotCommand = new DelegateCommand(MoveSelectedSlot, _ => SelectedSlot is { IsOccupied: true, IsLocked: false });
        ToggleSlotLockCommand = new DelegateCommand(parameter =>
        {
            if (parameter is int slotIndex)
            {
                ToggleSlotLock(slotIndex);
            }
        }, parameter => parameter is int slotIndex && slotIndex >= 0 && slotIndex < Slots.Count);
        ApplyGridSettingsCommand = new DelegateCommand(_ => ApplyGridSettings());
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<AtlasSlotViewModel> Slots { get; }

    public ObservableCollection<ImportedTextureGroupViewModel> ImportedAssets { get; }

    public IReadOnlyList<int> AtlasResolutions { get; }

    public IReadOnlyList<ExportPresetOption> ExportPresets { get; }

    public ExportPresetOption SelectedExportPreset
    {
        get => selectedExportPreset;
        set => SetField(ref selectedExportPreset, value);
    }

    public DelegateCommand RemoveAssetCommand { get; }

    public DelegateCommand GroupSelectedAssetsCommand { get; }

    public DelegateCommand AddSelectedAssetsToGridCommand { get; }

    public DelegateCommand SelectSlotCommand { get; }

    public DelegateCommand AssignAssetCommand { get; }

    public DelegateCommand ToggleLockCommand { get; }

    public DelegateCommand ClearSlotCommand { get; }

    public DelegateCommand ResetTransformCommand { get; }

    public DelegateCommand MoveSelectedSlotCommand { get; }

    public DelegateCommand ToggleSlotLockCommand { get; }

    public DelegateCommand ApplyGridSettingsCommand { get; }

    public int HorizontalSlots
    {
        get => horizontalSlots;
        set => SetField(ref horizontalSlots, value);
    }

    public int VerticalSlots
    {
        get => verticalSlots;
        set => SetField(ref verticalSlots, value);
    }

    public int AtlasWidth
    {
        get => atlasWidth;
        set => SetField(ref atlasWidth, value);
    }

    public int AtlasHeight
    {
        get => atlasHeight;
        set => SetField(ref atlasHeight, value);
    }

    public double GlobalScalePercent
    {
        get => globalScalePercent;
        set
        {
            if (!double.IsFinite(value))
            {
                OnPropertyChanged();
                return;
            }

            var clampedValue = Math.Clamp(value, 10, 400);
            if (!SetField(ref globalScalePercent, clampedValue))
            {
                return;
            }

            foreach (var slot in Slots)
            {
                slot.SetGlobalScale(clampedValue / 100);
            }
        }
    }

    public bool IsProjectSettingsSelected => SelectedSlot is null;

    public bool IsSlotSelected => SelectedSlot is not null;

    public IReadOnlyList<string> SelectedAssetIds => selectedAssetIds;

    public string? SelectedAssetId
    {
        get => selectedAssetId;
        set
        {
            if (SetField(ref selectedAssetId, value))
            {
                RemoveAssetCommand.NotifyCanExecuteChanged();
                AssignAssetCommand.NotifyCanExecuteChanged();
                OnPropertyChanged(nameof(SelectedAsset));
                OnPropertyChanged(nameof(SelectedAssetDescription));
            }
        }
    }

    public string StatusMessage
    {
        get => statusMessage;
        private set => SetField(ref statusMessage, value);
    }

    public AtlasSlotViewModel? SelectedSlot => selectedSlotIndex is int index && index < Slots.Count ? Slots[index] : null;

    public ImportedTextureGroupViewModel? SelectedAsset => ImportedAssets.FirstOrDefault(asset => string.Equals(asset.Id, SelectedAssetId, StringComparison.Ordinal));

    public string SelectedAssetDescription => SelectedAsset is null
        ? "No asset selected"
        : $"{SelectedAsset.DisplayName} · {SelectedAsset.MapSummary} · {SelectedAsset.DimensionsLabel}";

    public string SelectedSlotDescription => SelectedSlot is null
        ? "No slot selected"
        : $"Slot {SelectedSlot.Index + 1} · {SelectedSlot.AssetLabel}";

    public string GridDescription => $"{AtlasWidth} × {AtlasHeight} px   ·   {HorizontalSlots} × {VerticalSlots} slots   ·   {GetSlotSizeRange(AtlasWidth, HorizontalSlots)} × {GetSlotSizeRange(AtlasHeight, VerticalSlots)} px per slot";

    public void ImportImages(IEnumerable<string> paths)
    {
        var importedCount = 0;
        var groupedCount = 0;
        var duplicateMapCount = 0;
        var rejectedFiles = new List<string>();

        foreach (var path in paths)
        {
            try
            {
                var fullPath = Path.GetFullPath(path);
                if (ImportedAssets.Any(asset => asset.ContainsSourcePath(fullPath)))
                {
                    continue;
                }

                var texture = ImportedTextureViewModel.Load(fullPath);
                ImportedTextureGroupViewModel selectedGroup;
                if (TextureMapNameParser.TryParse(Path.GetFileName(fullPath), out var assetName, out var mapType))
                {
                    var existingGroup = ImportedAssets.FirstOrDefault(group => group.IsAutomaticGroup && string.Equals(group.DisplayName, assetName, StringComparison.OrdinalIgnoreCase));
                    if (existingGroup is not null && existingGroup.TryAdd(mapType, texture))
                    {
                        selectedGroup = existingGroup;
                        groupedCount++;
                    }
                    else if (existingGroup is not null)
                    {
                        duplicateMapCount++;
                        selectedGroup = CreateSingleTextureGroup(texture, Path.GetFileNameWithoutExtension(fullPath), mapType);
                        ImportedAssets.Add(selectedGroup);
                    }
                    else
                    {
                        selectedGroup = new ImportedTextureGroupViewModel($"group:{assetName.ToUpperInvariant()}", assetName, true);
                        selectedGroup.TryAdd(mapType, texture);
                        ImportedAssets.Add(selectedGroup);
                    }
                }
                else
                {
                    selectedGroup = CreateSingleTextureGroup(texture, Path.GetFileNameWithoutExtension(fullPath), null);
                    ImportedAssets.Add(selectedGroup);
                }

                SetSelectedAssets([selectedGroup.Id]);
                importedCount++;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or FormatException)
            {
                rejectedFiles.Add($"{Path.GetFileName(path)}: {exception.Message}");
            }
        }

        var summary = importedCount > 0
            ? $"Imported {importedCount} image(s); joined {groupedCount} map(s) to matching assets."
            : "No new images were imported.";
        if (duplicateMapCount > 0)
        {
            summary += $" {duplicateMapCount} duplicate map(s) kept separate.";
        }

        if (rejectedFiles.Count > 0)
        {
            var additionalCount = rejectedFiles.Count - 1;
            var firstError = rejectedFiles[0];
            summary += $" {rejectedFiles.Count} file(s) could not be loaded. {firstError}{(additionalCount > 0 ? $" (+{additionalCount} more)" : string.Empty)}";
        }

        StatusMessage = summary;
    }

    public void SetSelectedAssets(IEnumerable<string> assetIds)
    {
        selectedAssetIds = assetIds
            .Where(id => ImportedAssets.Any(asset => string.Equals(asset.Id, id, StringComparison.Ordinal)))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        SelectedAssetId = selectedAssetIds.LastOrDefault();
        GroupSelectedAssetsCommand.NotifyCanExecuteChanged();
        AddSelectedAssetsToGridCommand.NotifyCanExecuteChanged();
    }

    public int AddSelectedAssetsToGrid()
    {
        var selectedIds = selectedAssetIds.ToHashSet(StringComparer.Ordinal);
        var selectedGroups = ImportedAssets.Where(asset => selectedIds.Contains(asset.Id)).ToArray();
        if (selectedGroups.Length == 0)
        {
            StatusMessage = "Select one or more imported assets before adding them to the grid.";
            return 0;
        }

        var alreadyPlaced = selectedGroups.Count(group => atlasGrid.Slots.Any(slot => string.Equals(slot.AssetId, group.Id, StringComparison.Ordinal)));
        var newAssetIds = selectedGroups
            .Where(group => !atlasGrid.Slots.Any(slot => string.Equals(slot.AssetId, group.Id, StringComparison.Ordinal)))
            .Select(group => group.Id)
            .ToArray();
        var placedSlots = atlasGrid.TryPlaceMany(newAssetIds, out var unplacedAssetIds);
        foreach (var slotIndex in placedSlots)
        {
            RefreshSlot(slotIndex);
        }

        if (placedSlots.Count > 0)
        {
            SelectSlot(Slots[placedSlots[0]]);
        }

        StatusMessage = unplacedAssetIds.Count > 0
            ? $"Added {placedSlots.Count} asset(s). {unplacedAssetIds.Count} selected asset(s) did not fit in the remaining unlocked slots."
            : alreadyPlaced > 0
                ? $"Added {placedSlots.Count} asset(s); {alreadyPlaced} selected asset(s) were already in the grid."
                : $"Added {placedSlots.Count} selected asset(s) to the grid in imported-list order.";
        return placedSlots.Count;
    }

    public bool GroupSelectedAssets(IEnumerable<string> assetIds)
    {
        var groups = assetIds
            .Select(id => ImportedAssets.FirstOrDefault(asset => string.Equals(asset.Id, id, StringComparison.Ordinal)))
            .Where(asset => asset is not null)
            .Cast<ImportedTextureGroupViewModel>()
            .Distinct()
            .ToArray();
        if (groups.Length < 2)
        {
            StatusMessage = "Select at least two imported assets to group them.";
            return false;
        }

        var selectedIds = groups.Select(group => group.Id).ToHashSet(StringComparer.Ordinal);
        if (atlasGrid.Slots.Any(slot => slot.AssetId is not null && selectedIds.Contains(slot.AssetId)))
        {
            StatusMessage = "Clear the selected assets from their slots before grouping them.";
            return false;
        }

        var duplicateMap = groups
            .SelectMany(group => group.Maps.Keys)
            .GroupBy(mapType => mapType)
            .FirstOrDefault(mapGroup => mapGroup.Count() > 1);
        if (duplicateMap is not null)
        {
            StatusMessage = $"These assets contain more than one {duplicateMap.Key} map. Resolve the duplicate before grouping.";
            return false;
        }

        var firstIndex = groups.Min(group => ImportedAssets.IndexOf(group));
        var sameName = groups.All(group => string.Equals(group.DisplayName, groups[0].DisplayName, StringComparison.OrdinalIgnoreCase));
        var displayName = sameName ? groups[0].DisplayName : $"Combined {groups[0].DisplayName}";
        var combined = new ImportedTextureGroupViewModel($"manual:{Guid.NewGuid():N}", displayName, false);
        foreach (var group in groups)
        {
            foreach (var (mapType, texture) in group.Maps)
            {
                combined.TryAdd(mapType, texture);
            }
        }

        foreach (var group in groups.OrderByDescending(ImportedAssets.IndexOf))
        {
            ImportedAssets.Remove(group);
        }

        ImportedAssets.Insert(firstIndex, combined);
        SetSelectedAssets([combined.Id]);
        StatusMessage = $"Grouped {groups.Length} imported assets as {combined.DisplayName} ({combined.MapSummary}).";
        return true;
    }

    private static ImportedTextureGroupViewModel CreateSingleTextureGroup(
        ImportedTextureViewModel texture,
        string displayName,
        TextureMapType? mapType)
    {
        var group = new ImportedTextureGroupViewModel(texture.Id, displayName, false);
        group.TryAdd(mapType ?? TextureMapType.BaseColor, texture);
        return group;
    }

    public IReadOnlyList<string> GetExportFilePaths(string baseFilePath)
    {
        if (string.IsNullOrWhiteSpace(baseFilePath))
        {
            throw new ArgumentException("Export base path cannot be empty.", nameof(baseFilePath));
        }

        var packedMapTypes = SelectedExportPreset.Template?.ChannelMap.Values.ToHashSet() ?? new HashSet<TextureMapType>();
        var mapTypes = GetPlacedMapTypes()
            .Where(mapType => !packedMapTypes.Contains(mapType))
            .ToArray();
        var directory = Path.GetDirectoryName(Path.GetFullPath(baseFilePath))!;
        var baseName = Path.GetFileNameWithoutExtension(baseFilePath);
        var paths = mapTypes
            .Select(mapType => Path.Combine(directory, $"{baseName}_{mapType}.png"))
            .ToList();

        if (SelectedExportPreset.Template is ExportTemplate template && GetPlacedMapTypes().Any(packedMapTypes.Contains))
        {
            paths.Add(Path.Combine(directory, template.CreateFileName(baseName)));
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
        var writtenPaths = new List<string>(outputPaths.Count);
        var packedMapTypes = SelectedExportPreset.Template?.ChannelMap.Values.ToHashSet() ?? new HashSet<TextureMapType>();
        var mapTypes = GetPlacedMapTypes().Where(mapType => !packedMapTypes.Contains(mapType));
        var directory = Path.GetDirectoryName(Path.GetFullPath(baseFilePath))!;
        var baseName = Path.GetFileNameWithoutExtension(baseFilePath);

        foreach (var mapType in mapTypes)
        {
            var slotImages = new Dictionary<int, TexturePixelBuffer>();
            var slotMasks = new Dictionary<int, AlphaMaskBuffer>();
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
                    if (texture.Asset.ExistingAlphaMask is AlphaMaskBuffer mask)
                    {
                        slotMasks.Add(slot.Index, mask);
                    }
                }
            }

            var atlas = atlasExporter.Compose(atlasGrid, slotImages, slotMasks, GetMapFallback(mapType), GlobalScalePercent / 100);
            var outputPath = Path.Combine(directory, $"{baseName}_{mapType}.png");
            WritePng(atlas, outputPath);
            writtenPaths.Add(outputPath);
        }

        if (SelectedExportPreset.Template is ExportTemplate template && GetPlacedMapTypes().Any(packedMapTypes.Contains))
        {
            var slotMaps = new Dictionary<int, IReadOnlyDictionary<TextureMapType, TexturePixelBuffer>>();
            var packedMasks = new Dictionary<int, AlphaMaskBuffer>();
            foreach (var slot in atlasGrid.Slots.Where(slot => slot.AssetId is not null))
            {
                var group = ImportedAssets.FirstOrDefault(asset => string.Equals(asset.Id, slot.AssetId, StringComparison.Ordinal));
                if (group is not null)
                {
                    slotMaps[slot.Index] = group.Maps.ToDictionary(pair => pair.Key, pair => pair.Value.Pixels);
                    var representative = group.Maps.GetValueOrDefault(TextureMapType.BaseColor)
                        ?? group.Maps.GetValueOrDefault(TextureMapType.Normal)
                        ?? group.Maps.Values.FirstOrDefault();
                    if (representative?.Asset.ExistingAlphaMask is AlphaMaskBuffer mask)
                    {
                        packedMasks.Add(slot.Index, mask);
                    }
                }
            }

            var packedAtlas = atlasExporter.ComposePackedChannels(atlasGrid, slotMaps, template, packedMasks, GlobalScalePercent / 100);
            var packedOutputPath = Path.Combine(directory, template.CreateFileName(baseName));
            WritePng(packedAtlas, packedOutputPath);
            writtenPaths.Add(packedOutputPath);
        }

        StatusMessage = $"Exported {writtenPaths.Count} atlas image(s) to {directory}.";
        return writtenPaths;
    }

    private IEnumerable<TextureMapType> GetPlacedMapTypes()
    {
        return atlasGrid.Slots
            .Where(slot => slot.AssetId is not null)
            .SelectMany(slot => ImportedAssets.FirstOrDefault(asset => string.Equals(asset.Id, slot.AssetId, StringComparison.Ordinal))?.Maps.Keys ?? [])
            .Distinct()
            .OrderBy(mapType => mapType);
    }

    private static void WritePng(TexturePixelBuffer atlas, string outputPath)
    {
        var bgraPixels = new byte[atlas.Pixels.Length];
        for (var offset = 0; offset < bgraPixels.Length; offset += 4)
        {
            bgraPixels[offset] = atlas.Pixels[offset + 2];
            bgraPixels[offset + 1] = atlas.Pixels[offset + 1];
            bgraPixels[offset + 2] = atlas.Pixels[offset];
            bgraPixels[offset + 3] = atlas.Pixels[offset + 3];
        }

        var bitmap = BitmapSource.Create(atlas.Width, atlas.Height, 96, 96, PixelFormats.Bgra32, null, bgraPixels, atlas.Width * 4);
        bitmap.Freeze();
        using var stream = File.Create(outputPath);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        encoder.Save(stream);
    }

    private static Rgba32 GetMapFallback(TextureMapType mapType)
    {
        return mapType switch
        {
            TextureMapType.Normal => new Rgba32(128, 128, 255),
            TextureMapType.Roughness or TextureMapType.AmbientOcclusion or TextureMapType.Alpha => new Rgba32(255, 255, 255),
            _ => new Rgba32(0, 0, 0)
        };
    }

    private void RemoveSelectedAsset()
    {
        if (SelectedAssetId is not string assetId)
        {
            return;
        }

        var asset = ImportedAssets.FirstOrDefault(importedAsset => string.Equals(importedAsset.Id, assetId, StringComparison.Ordinal));
        var occupiedSlot = atlasGrid.Slots.FirstOrDefault(slot => string.Equals(slot.AssetId, assetId, StringComparison.Ordinal));
        if (occupiedSlot is not null && occupiedSlot.IsLocked)
        {
            StatusMessage = "Unlock the asset's slot before removing it.";
            return;
        }

        if (occupiedSlot is not null)
        {
            atlasGrid.Remove(assetId);
            Slots[occupiedSlot.Index].Refresh();
        }

        if (asset is not null)
        {
            ImportedAssets.Remove(asset);
        }

        SelectedAssetId = null;
        StatusMessage = $"Removed {asset?.DisplayName ?? assetId}.";
        NotifySelectedSlotChanged();
    }

    public void SelectProjectSettings()
    {
        if (selectedSlotIndex is int previousIndex && previousIndex >= 0 && previousIndex < Slots.Count)
        {
            Slots[previousIndex].IsSelected = false;
        }

        selectedSlotIndex = null;
        NotifySelectedSlotChanged();
    }

    private void SelectSlot(object? parameter)
    {
        if (parameter is not AtlasSlotViewModel slot || slot.Index >= Slots.Count)
        {
            return;
        }

        if (selectedSlotIndex is int previousIndex && previousIndex < Slots.Count)
        {
            Slots[previousIndex].IsSelected = false;
        }

        selectedSlotIndex = slot.Index;
        Slots[slot.Index].IsSelected = true;
        NotifySelectedSlotChanged();
    }

    private void MoveSelectedSlot(object? parameter)
    {
        if (SelectedSlot is not AtlasSlotViewModel selectedSlot || parameter is not string direction)
        {
            return;
        }

        var row = selectedSlot.Index / HorizontalSlots;
        var column = selectedSlot.Index % HorizontalSlots;
        var targetIndex = direction switch
        {
            "Left" when column > 0 => selectedSlot.Index - 1,
            "Right" when column < HorizontalSlots - 1 => selectedSlot.Index + 1,
            "Up" when row > 0 => selectedSlot.Index - HorizontalSlots,
            "Down" when row < VerticalSlots - 1 => selectedSlot.Index + HorizontalSlots,
            _ => -1
        };

        if (targetIndex < 0)
        {
            StatusMessage = $"Cannot move slot {direction.ToLowerInvariant()} from the atlas edge.";
            return;
        }

        MoveSlot(selectedSlot.Index, targetIndex);
    }

    private void AssignSelectedAsset()
    {
        if (SelectedSlot is not AtlasSlotViewModel selectedSlot || SelectedAssetId is not string assetId)
        {
            return;
        }

        PlaceAssetInSlot(assetId, selectedSlot.Index);
    }

    public bool PlaceAssetInSlot(string assetId, int targetIndex)
    {
        var asset = ImportedAssets.FirstOrDefault(importedAsset => string.Equals(importedAsset.Id, assetId, StringComparison.Ordinal));
        if (asset is null)
        {
            StatusMessage = "The selected asset is no longer in Imported Assets.";
            return false;
        }

        if (targetIndex < 0 || targetIndex >= Slots.Count)
        {
            StatusMessage = "The drop target is not a valid slot.";
            return false;
        }

        var sourceSlot = atlasGrid.Slots.FirstOrDefault(slot => string.Equals(slot.AssetId, assetId, StringComparison.Ordinal));
        if (sourceSlot is not null)
        {
            return MoveSlot(sourceSlot.Index, targetIndex);
        }

        var targetWasOccupied = atlasGrid.Slots[targetIndex].IsOccupied;
        var placed = targetWasOccupied
            ? atlasGrid.TryReplace(assetId, targetIndex, out _)
            : atlasGrid.TryPlace(assetId, targetIndex);
        if (!placed)
        {
            StatusMessage = atlasGrid.Slots[targetIndex].IsLocked
                ? "That slot is locked. Unlock it before assigning an image."
                : "That image could not be assigned to the selected slot.";
            return false;
        }

        Slots[targetIndex].Refresh(asset);
        SelectSlot(Slots[targetIndex]);
        StatusMessage = targetWasOccupied
            ? $"Replaced the image in slot {targetIndex + 1} with {asset.DisplayName}."
            : $"Assigned {asset.DisplayName} to slot {targetIndex + 1}.";
        return true;
    }

    public bool MoveSlot(int sourceIndex, int targetIndex)
    {
        if (sourceIndex < 0 || sourceIndex >= Slots.Count || targetIndex < 0 || targetIndex >= Slots.Count)
        {
            StatusMessage = "The source or target is not a valid slot.";
            return false;
        }

        if (!atlasGrid.TryMove(sourceIndex, targetIndex))
        {
            StatusMessage = atlasGrid.Slots[sourceIndex].IsLocked || atlasGrid.Slots[targetIndex].IsLocked
                ? "Unlock both slots before moving or swapping their images."
                : "Only occupied slots can be dragged.";
            return false;
        }

        RefreshSlot(sourceIndex);
        RefreshSlot(targetIndex);
        SelectSlot(Slots[targetIndex]);
        StatusMessage = sourceIndex == targetIndex
            ? $"Selected slot {targetIndex + 1}."
            : $"Moved placement from slot {sourceIndex + 1} to slot {targetIndex + 1}.";
        return true;
    }

    private void RefreshSlot(int slotIndex)
    {
        var assetId = atlasGrid.Slots[slotIndex].AssetId;
        var asset = ImportedAssets.FirstOrDefault(importedAsset => string.Equals(importedAsset.Id, assetId, StringComparison.Ordinal));
        Slots[slotIndex].Refresh(asset);
    }

    private void ToggleSelectedSlotLock()
    {
        if (SelectedSlot is AtlasSlotViewModel selectedSlot)
        {
            ToggleSlotLock(selectedSlot.Index);
        }
    }

    public void AdjustSlotScale(int slotIndex, double scaleDelta)
    {
        if (slotIndex < 0 || slotIndex >= Slots.Count || !double.IsFinite(scaleDelta))
        {
            return;
        }

        var slot = Slots[slotIndex];
        if (!slot.IsOccupied || slot.IsLocked)
        {
            return;
        }

        slot.Scale = Math.Clamp(slot.Scale + scaleDelta, 0.1, 4.0);
    }

    public void ToggleSlotLock(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= Slots.Count)
        {
            return;
        }

        SelectSlot(Slots[slotIndex]);
        var selectedSlot = Slots[slotIndex];
        var shouldLock = !selectedSlot.IsLocked;
        atlasGrid.SetSlotLocked(selectedSlot.Index, shouldLock);
        var assetId = atlasGrid.Slots[selectedSlot.Index].AssetId;
        var asset = ImportedAssets.FirstOrDefault(importedAsset => string.Equals(importedAsset.Id, assetId, StringComparison.Ordinal));
        selectedSlot.Refresh(asset);
        StatusMessage = shouldLock
            ? $"Slot {selectedSlot.Index + 1} is locked in place."
            : $"Slot {selectedSlot.Index + 1} is unlocked.";
        NotifySelectedSlotChanged();
    }

    private void ResetSelectedSlotTransform()
    {
        if (SelectedSlot is not AtlasSlotViewModel selectedSlot || !selectedSlot.IsOccupied)
        {
            return;
        }

        selectedSlot.OffsetX = 0;
        selectedSlot.OffsetY = 0;
        selectedSlot.Scale = 1;
        StatusMessage = $"Reset slot {selectedSlot.Index + 1} to centered fit.";
    }

    private void ClearSelectedSlot()
    {
        var selectedSlot = SelectedSlot;
        if (selectedSlot is null || selectedSlot.IsLocked || !selectedSlot.IsOccupied)
        {
            return;
        }

        var removedAssetId = atlasGrid.Slots[selectedSlot.Index].AssetId;
        atlasGrid.Remove(removedAssetId!);
        selectedSlot.Refresh();
        var removedAssetName = ImportedAssets.FirstOrDefault(asset => string.Equals(asset.Id, removedAssetId, StringComparison.Ordinal))?.DisplayName ?? removedAssetId;
        StatusMessage = $"Cleared slot {selectedSlot.Index + 1}. {removedAssetName} remains in Imported Assets.";
        NotifySelectedSlotChanged();
    }

    private void ApplyGridSettings()
    {
        if (HorizontalSlots is < 1 or > 16 || VerticalSlots is < 1 or > 16)
        {
            StatusMessage = "Grid dimensions must be between 1 and 16 slots on each axis.";
            return;
        }

        if (AtlasWidth is < 256 or > 4096 || AtlasHeight is < 256 or > 4096)
        {
            StatusMessage = "Atlas dimensions must be between 256 and 4096 pixels.";
            return;
        }

        var newSlotCount = HorizontalSlots * VerticalSlots;
        if (atlasGrid.Slots.Skip(newSlotCount).Any(slot => slot.IsOccupied || slot.IsLocked))
        {
            StatusMessage = "The new grid would remove an occupied or locked slot. Move or unlock it first.";
            return;
        }

        var oldSlots = atlasGrid.Slots.ToArray();
        var newGrid = new AtlasGrid(HorizontalSlots, VerticalSlots, AtlasWidth, AtlasHeight);
        for (var index = 0; index < Math.Min(oldSlots.Length, newGrid.SlotCount); index++)
        {
            if (oldSlots[index].AssetId is string assetId && !newGrid.TryPlace(assetId, index))
            {
                StatusMessage = "Could not preserve an asset while applying grid settings.";
                return;
            }

            newGrid.Slots[index].OffsetX = oldSlots[index].OffsetX;
            newGrid.Slots[index].OffsetY = oldSlots[index].OffsetY;
            newGrid.Slots[index].Scale = oldSlots[index].Scale;
            if (oldSlots[index].IsLocked)
            {
                newGrid.SetSlotLocked(index, true);
            }
        }

        atlasGrid = newGrid;
        Slots.Clear();
        foreach (var slot in atlasGrid.Slots)
        {
            var slotViewModel = new AtlasSlotViewModel(slot);
            slotViewModel.SetGlobalScale(GlobalScalePercent / 100);
            slotViewModel.SetAtlasLayout(AtlasWidth, AtlasHeight, HorizontalSlots, VerticalSlots);
            slotViewModel.Refresh(ImportedAssets.FirstOrDefault(asset => string.Equals(asset.Id, slot.AssetId, StringComparison.Ordinal)));
            Slots.Add(slotViewModel);
        }

        if (selectedSlotIndex is int selectedIndex && selectedIndex < Slots.Count)
        {
            Slots[selectedIndex].IsSelected = true;
        }
        else
        {
            selectedSlotIndex = null;
        }

        StatusMessage = "Grid settings applied. Existing placements and locks were preserved.";
        OnPropertyChanged(nameof(GridDescription));
        OnPropertyChanged(nameof(AtlasWidth));
        OnPropertyChanged(nameof(AtlasHeight));
        NotifySelectedSlotChanged();
    }

    private static string GetSlotSizeRange(int atlasSize, int slotCount)
    {
        var minimum = atlasSize / slotCount;
        var maximum = (atlasSize + slotCount - 1) / slotCount;
        return minimum == maximum ? minimum.ToString() : $"{minimum}–{maximum}";
    }

    private void UpdateCanvasLayout()
    {
        foreach (var slot in Slots)
        {
            slot.SetAtlasLayout(AtlasWidth, AtlasHeight, HorizontalSlots, VerticalSlots);
        }
    }

    private void NotifySelectedSlotChanged()
    {
        OnPropertyChanged(nameof(SelectedSlot));
        OnPropertyChanged(nameof(SelectedSlotDescription));
        OnPropertyChanged(nameof(IsProjectSettingsSelected));
        OnPropertyChanged(nameof(IsSlotSelected));
        AssignAssetCommand.NotifyCanExecuteChanged();
        ToggleLockCommand.NotifyCanExecuteChanged();
        ClearSlotCommand.NotifyCanExecuteChanged();
        ResetTransformCommand.NotifyCanExecuteChanged();
        MoveSelectedSlotCommand.NotifyCanExecuteChanged();
        AddSelectedAssetsToGridCommand.NotifyCanExecuteChanged();
    }

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        if (propertyName is nameof(HorizontalSlots) or nameof(VerticalSlots) or nameof(AtlasWidth) or nameof(AtlasHeight))
        {
            OnPropertyChanged(nameof(GridDescription));
        }

        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
