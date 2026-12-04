using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Globalization;
using System.IO;
using System.Text.Json;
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
    private bool isResolutionLocked = true;
    private double globalScalePercent = 100;
    private int globalSlotPadding;
    private int atlasOuterPadding;
    private int? selectedSlotIndex;
    private readonly HashSet<int> selectedSlotIndexes = [];
    private string enginePreset = "Custom";
    private string channelMode = "Multiple channels";
    private string? selectedAssetId;
    private IReadOnlyList<string> selectedAssetIds = [];
    private string? selectedMapGroupId;
    private TextureMapType? selectedMapType;
    private bool isDragReorderMode;
    private bool isMaskingMode;
    private string selectedDisplayChannel = "Base Color";
    private ExportPresetOption selectedExportPreset = new("Separate map atlases", null);
    private string statusMessage = "Import images to get started. Select an image and a slot to place it.";

    public MainWindowViewModel()
    {
        Slots = new ObservableCollection<AtlasSlotViewModel>(atlasGrid.Slots.Select(slot => new AtlasSlotViewModel(slot)));
        ImportedAssets = new ObservableCollection<ImportedTextureGroupViewModel>();
        UpdateCanvasLayout();
        AtlasResolutions = [256, 512, 1024, 2048, 4096];
        DisplayChannels = ["Base Color", "Normal", "Roughness", "Metallic", "Ambient Occlusion", "Alpha"];
        ExportPresets =
        [
            new ExportPresetOption("Separate map atlases", null),
            new ExportPresetOption("Unity ORM (AO / Roughness / Metallic)", ExportTemplate.UnityOrm),
            new ExportPresetOption("Unreal ORM (AO / Roughness / Metallic)", ExportTemplate.UnrealOrm)
        ];
        try
        {
            foreach (var preset in CustomExportPresetStore.Load())
            {
                if (ExportPresets.Any(option => string.Equals(option.Name, preset.Name, StringComparison.OrdinalIgnoreCase)))
                {
                    throw new InvalidDataException($"Custom preset '{preset.Name}' conflicts with a built-in preset name.");
                }

                ExportPresets.Add(new ExportPresetOption(preset.Name, null, preset));
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException)
        {
            statusMessage = $"Could not load custom export presets: {exception.Message}";
        }

        SelectedExportPreset = ExportPresets[0];

        RemoveAssetCommand = new DelegateCommand(_ => RemoveSelectedAsset(), _ => selectedAssetIds.Count == 1);
        GroupSelectedAssetsCommand = new DelegateCommand(_ => GroupSelectedAssets(selectedAssetIds), _ => selectedAssetIds.Count > 1);
        AddSelectedAssetsToGridCommand = new DelegateCommand(_ => AddSelectedAssetsToGrid(), _ => selectedAssetIds.Count > 0);
        SelectSlotCommand = new DelegateCommand(SelectSlot);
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

    public IReadOnlyList<string> DisplayChannels { get; }

    public string SelectedDisplayChannel
    {
        get => selectedDisplayChannel;
        set
        {
            if (DisplayChannels.Contains(value, StringComparer.Ordinal) && SetField(ref selectedDisplayChannel, value))
            {
                RefreshSlotPreviews();
            }
        }
    }

    public ObservableCollection<ExportPresetOption> ExportPresets { get; }

    public ExportPresetOption SelectedExportPreset
    {
        get => selectedExportPreset;
        set => SetField(ref selectedExportPreset, value);
    }

    public DelegateCommand RemoveAssetCommand { get; }

    public DelegateCommand GroupSelectedAssetsCommand { get; }

    public DelegateCommand AddSelectedAssetsToGridCommand { get; }

    public DelegateCommand SelectSlotCommand { get; }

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
        set
        {
            if (SetField(ref atlasWidth, value) && IsResolutionLocked && atlasHeight != value)
            {
                AtlasHeight = value;
            }
        }
    }

    public int AtlasHeight
    {
        get => atlasHeight;
        set
        {
            if (SetField(ref atlasHeight, value) && IsResolutionLocked && atlasWidth != value)
            {
                AtlasWidth = value;
            }
        }
    }

    public bool IsResolutionLocked
    {
        get => isResolutionLocked;
        set
        {
            if (SetField(ref isResolutionLocked, value))
            {
                if (value && AtlasHeight != AtlasWidth)
                {
                    AtlasHeight = AtlasWidth;
                }

                OnPropertyChanged(nameof(IsResolutionUnlocked));
            }
        }
    }

    public bool IsResolutionUnlocked => !IsResolutionLocked;

    public int GlobalSlotPadding
    {
        get => globalSlotPadding;
        set
        {
            var clampedValue = Math.Clamp(value, 0, 256);
            SetField(ref globalSlotPadding, clampedValue);
            foreach (var slot in Slots)
            {
                slot.Padding = clampedValue;
            }

            NotifySelectedPaddingChanged();
        }
    }

    public int AtlasOuterPadding
    {
        get => atlasOuterPadding;
        set
        {
            var clampedValue = Math.Clamp(value, 0, 128);
            if (!SetField(ref atlasOuterPadding, clampedValue))
            {
                return;
            }

            UpdateCanvasLayout();
        }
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

    public bool IsProjectSettingsSelected => SelectedSlot is null && selectedAssetIds.Count == 0;

    public bool IsImportedAssetsSelected => SelectedSlot is null && selectedAssetIds.Count > 0;

    public bool IsSlotSelected => SelectedSlot is not null;

    public string EnginePreset
    {
        get => enginePreset;
        set
        {
            if (SetField(ref enginePreset, value))
            {
                SelectedExportPreset = value switch
                {
                    "Unity" => ExportPresets.First(preset => preset.Template?.Name == "Unity ORM"),
                    "Unreal" => ExportPresets.First(preset => preset.Template?.Name == "Unreal ORM"),
                    _ => ExportPresets[0]
                };
            }
        }
    }

    public string ChannelMode
    {
        get => channelMode;
        set => SetField(ref channelMode, value);
    }

    public int SelectedImportedAssetCount => selectedAssetIds.Count;

    public bool HasSelectedImportedAssets => selectedAssetIds.Count > 0;

    public bool HasSelectedImportedMap => selectedMapGroupId is not null && selectedMapType.HasValue;

    public string SelectedImportedMapDescription => GetSelectedImportedMap() is { } selectedMap
        ? $"{selectedMap.MapType}: {selectedMap.Texture.DisplayName}"
        : "Select a map inside a folder to replace or reimport it.";

    public int UsedSlotCount => atlasGrid.Slots.Count(slot => slot.IsOccupied);

    public int AvailableSlotCount => atlasGrid.Slots.Count(slot => !slot.IsOccupied && !slot.IsLocked);

    public int LockedSlotCount => atlasGrid.Slots.Count(slot => slot.IsLocked);

    public int SelectedSlotCount => selectedSlotIndexes.Count;

    public bool IsSingleSlotSelected => selectedSlotIndexes.Count == 1;

    public bool IsDragReorderMode
    {
        get => isDragReorderMode;
        set
        {
            if (!SetField(ref isDragReorderMode, value))
            {
                return;
            }

            if (value && isMaskingMode)
            {
                isMaskingMode = false;
                OnPropertyChanged(nameof(IsMaskingMode));
            }

            OnPropertyChanged(nameof(ActiveModeDescription));
        }
    }

    public bool IsMaskingMode
    {
        get => isMaskingMode;
        set
        {
            if (!SetField(ref isMaskingMode, value))
            {
                return;
            }

            if (value && isDragReorderMode)
            {
                isDragReorderMode = false;
                OnPropertyChanged(nameof(IsDragReorderMode));
            }

            OnPropertyChanged(nameof(ActiveModeDescription));
        }
    }

    public string ActiveModeDescription => IsMaskingMode ? "Mode: Masking" : IsDragReorderMode ? "Mode: Drag" : "Mode: Select";

    public double SharedScalePercent
    {
        get
        {
            var selected = selectedSlotIndexes.Select(index => Slots[index].ScalePercent).Distinct().Take(2).ToArray();
            return selected.Length == 1 ? selected[0] : 100;
        }
        set
        {
            if (!double.IsFinite(value))
            {
                return;
            }

            foreach (var index in selectedSlotIndexes)
            {
                if (!Slots[index].IsLocked)
                {
                    Slots[index].ScalePercent = value;
                }
            }
            OnPropertyChanged();
            OnPropertyChanged(nameof(SharedScaleDisplay));
        }
    }

    public string SharedScaleDisplay
    {
        get => FormatSharedValue(selectedSlotIndexes.Select(index => Slots[index].ScalePercent));
        set
        {
            if (double.TryParse(value, NumberStyles.Float, CultureInfo.CurrentCulture, out var parsed))
            {
                SharedScalePercent = parsed;
            }
        }
    }

    public double SharedOffsetXPercent
    {
        get
        {
            var selected = selectedSlotIndexes.Select(index => Slots[index].OffsetXPercent).Distinct().Take(2).ToArray();
            return selected.Length == 1 ? selected[0] : 0;
        }
        set
        {
            if (!double.IsFinite(value))
            {
                return;
            }

            foreach (var index in selectedSlotIndexes)
            {
                if (!Slots[index].IsLocked)
                {
                    Slots[index].OffsetXPercent = value;
                }
            }
            OnPropertyChanged();
            OnPropertyChanged(nameof(SharedOffsetXDisplay));
        }
    }

    public string SharedOffsetXDisplay
    {
        get => FormatSharedValue(selectedSlotIndexes.Select(index => Slots[index].OffsetXPercent));
        set
        {
            if (double.TryParse(value, NumberStyles.Float, CultureInfo.CurrentCulture, out var parsed))
            {
                SharedOffsetXPercent = parsed;
            }
        }
    }

    public double SharedOffsetYPercent
    {
        get
        {
            var selected = selectedSlotIndexes.Select(index => Slots[index].OffsetYPercent).Distinct().Take(2).ToArray();
            return selected.Length == 1 ? selected[0] : 0;
        }
        set
        {
            if (!double.IsFinite(value))
            {
                return;
            }

            foreach (var index in selectedSlotIndexes)
            {
                if (!Slots[index].IsLocked)
                {
                    Slots[index].OffsetYPercent = value;
                }
            }
            OnPropertyChanged();
            OnPropertyChanged(nameof(SharedOffsetYDisplay));
        }
    }

    public string SharedOffsetYDisplay
    {
        get => FormatSharedValue(selectedSlotIndexes.Select(index => Slots[index].OffsetYPercent));
        set
        {
            if (double.TryParse(value, NumberStyles.Float, CultureInfo.CurrentCulture, out var parsed))
            {
                SharedOffsetYPercent = parsed;
            }
        }
    }

    public int SharedSlotPadding
    {
        get => GetCommonPaddingValue(slot => slot.Padding);
        set => SetSelectedPadding(slot => slot.Padding = Math.Clamp(value, 0, 256));
    }

    public string SharedSlotPaddingDisplay
    {
        get => FormatCommonPaddingValue(slot => slot.Padding);
        set
        {
            if (int.TryParse(value, NumberStyles.Integer, CultureInfo.CurrentCulture, out var parsed))
            {
                SharedSlotPadding = parsed;
            }
        }
    }

    public IReadOnlyList<string> SelectedAssetIds => selectedAssetIds;

    public string? SelectedAssetId
    {
        get => selectedAssetId;
        set
        {
            if (SetField(ref selectedAssetId, value))
            {
                RemoveAssetCommand.NotifyCanExecuteChanged();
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

    public void StartNewProject(int width, int height, int columns, int rows, string engine, string channelMode, bool lockResolution = true)
    {
        if (width is < 256 or > 4096 || height is < 256 or > 4096 || columns is < 1 or > 16 || rows is < 1 or > 16
            || lockResolution && width != height)
        {
            throw new ArgumentOutOfRangeException("New project settings are outside supported ranges or use different locked resolutions.");
        }

        IsResolutionLocked = lockResolution;
        HorizontalSlots = columns;
        VerticalSlots = rows;
        AtlasWidth = width;
        AtlasHeight = height;
        EnginePreset = engine;
        ChannelMode = channelMode;
        GlobalSlotPadding = 0;
        AtlasOuterPadding = 0;
        selectedSlotIndexes.Clear();
        selectedSlotIndex = null;
        atlasGrid = new AtlasGrid(columns, rows, width, height);
        Slots.Clear();
        foreach (var slot in atlasGrid.Slots)
        {
            var slotViewModel = new AtlasSlotViewModel(slot);
            slot.Padding = GlobalSlotPadding;
            slotViewModel.SetGlobalScale(GlobalScalePercent / 100);
            slotViewModel.SetAtlasLayout(width, height, columns, rows, AtlasOuterPadding);
            Slots.Add(slotViewModel);
        }

        StatusMessage = $"Created {width} × {height} project with {columns} × {rows} slots for {engine}; {channelMode}.";
        NotifySelectedSlotChanged();
        OnPropertyChanged(nameof(UsedSlotCount));
        OnPropertyChanged(nameof(AvailableSlotCount));
        OnPropertyChanged(nameof(LockedSlotCount));
    }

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
                    MapType = (int)pair.Key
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
        File.WriteAllText(fullPath, json);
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
            ?? throw new InvalidDataException("The selected file does not contain a valid AtlasPacker project.");
        ValidateProject(project);

        var projectDirectory = Path.GetDirectoryName(fullPath)!;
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
                if (string.IsNullOrWhiteSpace(textureData.SourcePath)
                    || !Enum.IsDefined(typeof(TextureMapType), textureData.MapType)
                    || !usedMapTypes.Add((TextureMapType)textureData.MapType))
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

                group.TryAdd((TextureMapType)textureData.MapType, ImportedTextureViewModel.Load(sourcePath));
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
            CustomExportPresetStore.Validate([projectCustomPreset]);
            var conflictingPreset = ExportPresets.FirstOrDefault(option => string.Equals(option.Name, projectCustomPreset.Name, StringComparison.OrdinalIgnoreCase));
            if (conflictingPreset is not null && conflictingPreset.Template is not null)
            {
                throw new InvalidDataException($"The project custom preset '{projectCustomPreset.Name}' conflicts with a built-in preset.");
            }
        }

        ImportedAssets.Clear();
        foreach (var group in stagedGroups)
        {
            ImportedAssets.Add(group);
        }

        atlasGrid = stagedGrid;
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
        if (project.Version != 1)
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

    private static readonly HashSet<string> ExportPresetsForValidation =
    [
        "Separate map atlases",
        "Unity ORM (AO / Roughness / Metallic)",
        "Unreal ORM (AO / Roughness / Metallic)"
    ];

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
                        RefreshSlotsForAsset(existingGroup.Id);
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

    public IReadOnlyList<ImportedTextureGroupViewModel> GetImportedAssetsNotInGrid()
    {
        var placedAssetIds = atlasGrid.Slots
            .Where(slot => slot.AssetId is not null)
            .Select(slot => slot.AssetId!)
            .ToHashSet(StringComparer.Ordinal);
        return ImportedAssets.Where(asset => !placedAssetIds.Contains(asset.Id)).ToArray();
    }

    public bool ToggleImportedAssetFoldersExpanded()
    {
        var expand = ImportedAssets.Any(asset => !asset.IsExpanded);
        foreach (var asset in ImportedAssets)
        {
            asset.IsExpanded = expand;
        }

        return expand;
    }

    public void SetSelectedAssets(IEnumerable<string> assetIds)
    {
        selectedAssetIds = assetIds
            .Where(id => ImportedAssets.Any(asset => string.Equals(asset.Id, id, StringComparison.Ordinal)))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var selectedIds = selectedAssetIds.ToHashSet(StringComparer.Ordinal);
        foreach (var group in ImportedAssets)
        {
            group.IsSelected = selectedIds.Contains(group.Id);
        }

        if (selectedMapGroupId is not null
            && (selectedAssetIds.Count != 1 || !selectedAssetIds.Contains(selectedMapGroupId, StringComparer.Ordinal)))
        {
            var previousGroup = ImportedAssets.FirstOrDefault(asset => string.Equals(asset.Id, selectedMapGroupId, StringComparison.Ordinal));
            if (previousGroup is not null)
            {
                previousGroup.SelectedMapType = null;
            }

            selectedMapGroupId = null;
            selectedMapType = null;
            OnPropertyChanged(nameof(HasSelectedImportedMap));
            OnPropertyChanged(nameof(SelectedImportedMapDescription));
        }

        if (selectedAssetIds.Count > 0 && selectedSlotIndexes.Count > 0)
        {
            ClearSelectedSlots();
        }

        SelectedAssetId = selectedAssetIds.LastOrDefault();
        OnPropertyChanged(nameof(SelectedImportedAssetCount));
        OnPropertyChanged(nameof(HasSelectedImportedAssets));
        OnPropertyChanged(nameof(IsImportedAssetsSelected));
        OnPropertyChanged(nameof(IsProjectSettingsSelected));
        GroupSelectedAssetsCommand.NotifyCanExecuteChanged();
        AddSelectedAssetsToGridCommand.NotifyCanExecuteChanged();
        RemoveAssetCommand.NotifyCanExecuteChanged();
    }

    public void SelectImportedMap(string groupId, TextureMapType mapType)
    {
        var group = ImportedAssets.FirstOrDefault(asset => string.Equals(asset.Id, groupId, StringComparison.Ordinal));
        if (group is null || !group.Maps.ContainsKey(mapType))
        {
            StatusMessage = "The selected map is no longer available.";
            return;
        }

        var previousGroup = ImportedAssets.FirstOrDefault(asset => string.Equals(asset.Id, selectedMapGroupId, StringComparison.Ordinal));
        if (previousGroup is not null)
        {
            previousGroup.SelectedMapType = null;
        }

        selectedMapGroupId = groupId;
        selectedMapType = mapType;
        group.SelectedMapType = mapType;
        OnPropertyChanged(nameof(HasSelectedImportedMap));
        OnPropertyChanged(nameof(SelectedImportedMapDescription));
        SetSelectedAssets([groupId]);
    }

    public bool UngroupSelectedImportedMap()
    {
        var selectedMap = GetSelectedImportedMap();
        if (selectedMap is null)
        {
            StatusMessage = "Select a map inside a texture folder before ungrouping it.";
            return false;
        }

        var selected = selectedMap.Value;
        var occupiedSlot = atlasGrid.Slots.FirstOrDefault(slot => string.Equals(slot.AssetId, selected.Group.Id, StringComparison.Ordinal));
        if (occupiedSlot is not null && occupiedSlot.IsLocked)
        {
            StatusMessage = "Unlock the texture set's slot before ungrouping one of its maps.";
            return false;
        }

        var groupIndex = ImportedAssets.IndexOf(selected.Group);
        var displayName = Path.GetFileNameWithoutExtension(selected.Texture.DisplayName);
        selected.Group.RemoveMap(selected.MapType);

        ImportedTextureGroupViewModel standaloneGroup;
        if (selected.Group.Maps.Count == 0)
        {
            ImportedAssets.Remove(selected.Group);
            standaloneGroup = new ImportedTextureGroupViewModel(selected.Group.Id, displayName, false);
            standaloneGroup.TryAdd(selected.MapType, selected.Texture);
            ImportedAssets.Insert(groupIndex, standaloneGroup);
        }
        else
        {
            standaloneGroup = new ImportedTextureGroupViewModel($"ungrouped:{Guid.NewGuid():N}", displayName, false);
            standaloneGroup.TryAdd(selected.MapType, selected.Texture);
            ImportedAssets.Insert(groupIndex + 1, standaloneGroup);
        }

        RefreshSlotsForAsset(selected.Group.Id);
        selectedMapGroupId = null;
        selectedMapType = null;
        SetSelectedAssets([standaloneGroup.Id]);
        SelectImportedMap(standaloneGroup.Id, selected.MapType);
        StatusMessage = $"Ungrouped {selected.MapType} as {standaloneGroup.DisplayName}; the image remains in the project.";
        return true;
    }

    public bool RemoveSelectedImportedMap()
    {
        var selectedMap = GetSelectedImportedMap();
        if (selectedMap is null)
        {
            StatusMessage = "Select a map inside a texture folder before removing it.";
            return false;
        }

        var selected = selectedMap.Value;
        var occupiedSlot = atlasGrid.Slots.FirstOrDefault(slot => string.Equals(slot.AssetId, selected.Group.Id, StringComparison.Ordinal));
        if (occupiedSlot is not null && occupiedSlot.IsLocked)
        {
            StatusMessage = "Unlock the texture set's slot before removing one of its maps.";
            return false;
        }

        selected.Group.RemoveMap(selected.MapType);
        selectedMapGroupId = null;
        selectedMapType = null;
        OnPropertyChanged(nameof(HasSelectedImportedMap));
        OnPropertyChanged(nameof(SelectedImportedMapDescription));

        if (selected.Group.Maps.Count == 0)
        {
            if (occupiedSlot is not null)
            {
                atlasGrid.Remove(selected.Group.Id);
                Slots[occupiedSlot.Index].Refresh();
            }

            ImportedAssets.Remove(selected.Group);
            SetSelectedAssets(selectedAssetIds.Where(id => !string.Equals(id, selected.Group.Id, StringComparison.Ordinal)));
            StatusMessage = $"Removed the last map and empty texture folder {selected.Group.DisplayName}.";
        }
        else
        {
            RefreshSlotsForAsset(selected.Group.Id);
            StatusMessage = $"Removed {selected.MapType} from {selected.Group.DisplayName}.";
        }

        return true;
    }

    public bool ReimportSelectedImportedMap()
    {
        var selectedMap = GetSelectedImportedMap();
        if (selectedMap is null)
        {
            StatusMessage = "Select a map inside a texture folder before reimporting it.";
            return false;
        }

        return ReplaceSelectedImportedMap(selectedMap.Value.Texture.SourcePath);
    }

    public bool ReplaceSelectedImportedMap(string path)
    {
        var selectedMap = GetSelectedImportedMap();
        if (selectedMap is null)
        {
            StatusMessage = "Select a map inside a texture folder before replacing or reimporting it.";
            return false;
        }

        try
        {
            var fullPath = Path.GetFullPath(path);
            var selected = selectedMap.Value;
            var isSameSource = string.Equals(selected.Texture.SourcePath, fullPath, StringComparison.OrdinalIgnoreCase);
            if (!isSameSource && ImportedAssets.Any(group => group.Textures.Any(texture => string.Equals(texture.SourcePath, fullPath, StringComparison.OrdinalIgnoreCase))))
            {
                StatusMessage = "That image is already imported. Choose a different image to replace this map.";
                return false;
            }

            var replacement = ImportedTextureViewModel.Load(fullPath);
            selected.Group.SetMap(selected.MapType, replacement);
            RefreshSlotsForAsset(selected.Group.Id);
            OnPropertyChanged(nameof(SelectedImportedMapDescription));
            StatusMessage = isSameSource
                ? $"Reimported {selected.MapType} from {replacement.DisplayName}."
                : $"Replaced {selected.MapType} in {selected.Group.DisplayName} with {replacement.DisplayName}.";
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or FormatException)
        {
            StatusMessage = $"Could not load the replacement image: {exception.Message}";
            return false;
        }
    }

    private (ImportedTextureGroupViewModel Group, TextureMapType MapType, ImportedTextureViewModel Texture)? GetSelectedImportedMap()
    {
        if (selectedMapGroupId is null || selectedMapType is not TextureMapType mapType)
        {
            return null;
        }

        var group = ImportedAssets.FirstOrDefault(asset => string.Equals(asset.Id, selectedMapGroupId, StringComparison.Ordinal));
        return group is not null && group.Maps.TryGetValue(mapType, out var texture)
            ? (group, mapType, texture)
            : null;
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

    public bool GroupSelectedAssets(
        IEnumerable<string> assetIds,
        IReadOnlyDictionary<string, TextureMapType>? mapAssignments = null)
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

        var assignedMaps = groups
            .SelectMany(group => group.Maps.Select(pair => new
            {
                Texture = pair.Value,
                MapType = mapAssignments is not null && mapAssignments.TryGetValue(pair.Value.SourcePath, out var assignedMap)
                    ? assignedMap
                    : pair.Key
            }))
            .ToArray();
        var duplicateMap = assignedMaps
            .GroupBy(item => item.MapType)
            .FirstOrDefault(mapGroup => mapGroup.Count() > 1);
        if (duplicateMap is not null)
        {
            StatusMessage = $"These assets contain more than one {duplicateMap.Key} map. Assign each image to a unique channel.";
            return false;
        }

        var firstIndex = groups.Min(group => ImportedAssets.IndexOf(group));
        var sameName = groups.All(group => string.Equals(group.DisplayName, groups[0].DisplayName, StringComparison.OrdinalIgnoreCase));
        var displayName = sameName ? groups[0].DisplayName : $"Combined {groups[0].DisplayName}";
        var combined = new ImportedTextureGroupViewModel($"manual:{Guid.NewGuid():N}", displayName, false);
        foreach (var item in assignedMaps)
        {
            combined.TryAdd(item.MapType, item.Texture);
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

    public IReadOnlyList<CustomExportPreset> GetCustomExportPresets() => ExportPresets
        .Where(option => option.CustomDefinition is not null)
        .Select(option => option.CustomDefinition!.Clone())
        .ToArray();

    public void SaveCustomExportPresets(IEnumerable<CustomExportPreset> presets)
    {
        var snapshot = presets.Select(preset => preset.Clone()).ToArray();
        CustomExportPresetStore.Validate(snapshot);
        var builtInNames = ExportPresets.Where(option => option.Template is not null || option.CustomDefinition is null)
            .Select(option => option.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (snapshot.Any(preset => builtInNames.Contains(preset.Name.Trim())))
        {
            throw new InvalidDataException("Custom preset names cannot match built-in export presets.");
        }

        var selectedName = SelectedExportPreset.Name;
        CustomExportPresetStore.Save(snapshot);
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
        var writtenPaths = new List<string>(outputPaths.Count);
        var packedMapTypes = SelectedExportPreset.Templates.SelectMany(template => template.SourceMapTypes).ToHashSet();
        var mapTypes = GetPlacedMapTypes().Where(mapType => !packedMapTypes.Contains(mapType));
        var directory = Path.GetDirectoryName(Path.GetFullPath(baseFilePath))!;
        var baseName = Path.GetFileNameWithoutExtension(baseFilePath);
        var extension = GetExportExtension(baseFilePath);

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
                    var mask = BuildEffectiveMask(slot, group, texture);
                    if (mask is not null)
                    {
                        slotMasks.Add(slot.Index, mask);
                    }
                }
            }

            var atlas = atlasExporter.Compose(atlasGrid, slotImages, slotMasks, GetMapFallback(mapType), GlobalScalePercent / 100, AtlasOuterPadding);
            var outputPath = Path.Combine(directory, $"{baseName}_{mapType}{extension}");
            WriteImage(atlas, outputPath);
            writtenPaths.Add(outputPath);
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

            var packedAtlas = atlasExporter.ComposePackedChannels(atlasGrid, slotMaps, template, packedMasks, GlobalScalePercent / 100, AtlasOuterPadding);
            var packedBaseName = Path.GetFileNameWithoutExtension(template.CreateFileName(baseName));
            var packedOutputPath = Path.Combine(directory, $"{packedBaseName}{extension}");
            WriteImage(packedAtlas, packedOutputPath);
            writtenPaths.Add(packedOutputPath);
        }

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
        var sourceMask = texture.Asset.ExistingAlphaMask ?? representative.Asset.ExistingAlphaMask;
        var slotMask = slot.MaskLayers.Count == 0
            ? null
            : AlphaMaskLayer.Compose(slot.MaskLayers, representative.Width, representative.Height);
        if (slotMask is null && sourceMask is null)
        {
            return null;
        }

        var result = slotMask is null
            ? ResizeMask(sourceMask!, texture.Width, texture.Height)
            : ResizeMask(slotMask, texture.Width, texture.Height);
        if (sourceMask is not null)
        {
            var resizedSourceMask = ResizeMask(sourceMask, texture.Width, texture.Height);
            for (var y = 0; y < result.Height; y++)
            {
                for (var x = 0; x < result.Width; x++)
                {
                    result.SetValue(x, y, (byte)((result.GetValue(x, y) * resizedSourceMask.GetValue(x, y) + 127) / 255));
                }
            }
        }

        return result;
    }

    private static AlphaMaskBuffer ResizeMask(AlphaMaskBuffer source, int width, int height)
    {
        if (source.Width == width && source.Height == height)
        {
            return source.Clone();
        }

        var resized = new AlphaMaskBuffer(width, height);
        for (var y = 0; y < height; y++)
        {
            var sourceY = Math.Min(source.Height - 1, (int)((long)y * source.Height / height));
            for (var x = 0; x < width; x++)
            {
                var sourceX = Math.Min(source.Width - 1, (int)((long)x * source.Width / width));
                resized.SetValue(x, y, source.GetValue(sourceX, sourceY));
            }
        }

        return resized;
    }

    private IEnumerable<TextureMapType> GetPlacedMapTypes()
    {
        return atlasGrid.Slots
            .Where(slot => slot.AssetId is not null)
            .SelectMany(slot => ImportedAssets.FirstOrDefault(asset => string.Equals(asset.Id, slot.AssetId, StringComparison.Ordinal))?.Maps.Keys ?? [])
            .Distinct()
            .OrderBy(mapType => mapType);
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
        if (slot.MaskLayers.Count == 0)
        {
            return null;
        }

        var source = GetMaskSourceTexture(group);
        var compositeMask = AlphaMaskLayer.Compose(slot.MaskLayers, source.Width, source.Height);
        var pixels = new byte[checked(source.Width * source.Height * 4)];
        for (var pixel = 0; pixel < source.Width * source.Height; pixel++)
        {
            var value = compositeMask.GetValue(pixel % source.Width, pixel / source.Width);
            var offset = pixel * 4;
            pixels[offset] = value;
            pixels[offset + 1] = value;
            pixels[offset + 2] = value;
            pixels[offset + 3] = byte.MaxValue;
        }

        return new TexturePixelBuffer(source.Width, source.Height, pixels);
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

        SetSelectedAssets(selectedAssetIds.Where(id => !string.Equals(id, assetId, StringComparison.Ordinal)));
        StatusMessage = $"Removed {asset?.DisplayName ?? assetId}.";
        NotifySelectedSlotChanged();
    }

    public void SelectProjectSettings()
    {
        ClearSelectedSlots();
        SetSelectedAssets([]);
        NotifySelectedSlotChanged();
    }

    public void SelectSlots(IEnumerable<int> indexes, bool extendSelection)
    {
        SetSelectedAssets([]);
        if (!extendSelection)
        {
            foreach (var index in selectedSlotIndexes)
            {
                if (index >= 0 && index < Slots.Count)
                {
                    Slots[index].IsSelected = false;
                }
            }
            selectedSlotIndexes.Clear();
        }

        foreach (var index in indexes)
        {
            if (index >= 0 && index < Slots.Count)
            {
                selectedSlotIndexes.Add(index);
                Slots[index].IsSelected = true;
            }
        }

        selectedSlotIndex = selectedSlotIndexes.LastOrDefault();
        if (!selectedSlotIndexes.Contains(selectedSlotIndex ?? -1))
        {
            selectedSlotIndex = null;
        }
        NotifySelectedSlotChanged();
    }

    private void SelectSlot(object? parameter)
    {
        if (parameter is not AtlasSlotViewModel slot || slot.Index >= Slots.Count)
        {
            return;
        }

        SetSelectedAssets([]);
        if (selectedSlotIndex is int previousIndex && previousIndex < Slots.Count)
        {
            Slots[previousIndex].IsSelected = false;
        }

        selectedSlotIndexes.Clear();
        selectedSlotIndexes.Add(slot.Index);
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

        var targetSlot = atlasGrid.Slots[targetIndex];
        if (targetSlot.IsOccupied)
        {
            var targetAsset = ImportedAssets.FirstOrDefault(importedAsset => string.Equals(importedAsset.Id, targetSlot.AssetId, StringComparison.Ordinal));
            if (targetAsset is null)
            {
                StatusMessage = "The occupied slot references an unavailable texture set.";
                return false;
            }

            var texturesToMerge = asset.Maps.Count == 1
                ? new[] { new KeyValuePair<TextureMapType, ImportedTextureViewModel>(GetSelectedDisplayMapType(), asset.Maps.Values.Single()) }
                : asset.Maps.ToArray();
            foreach (var (mapType, texture) in texturesToMerge)
            {
                targetAsset.SetMap(mapType, texture);
            }

            RefreshSlot(targetIndex);
            StatusMessage = $"Added or replaced {string.Join(", ", texturesToMerge.Select(pair => pair.Key))} channel(s) from {asset.DisplayName} in slot {targetIndex + 1}; other channels were preserved.";
            return true;
        }

        if (atlasGrid.Slots[targetIndex].IsLocked)
        {
            StatusMessage = "That slot is locked. Unlock it before assigning an image.";
            return false;
        }

        if (asset.Maps.Count == 1
            && !TextureMapNameParser.TryParse(Path.GetFileName(asset.Maps.Values.Single().SourcePath), out _, out _))
        {
            asset.RemapSingleMap(GetSelectedDisplayMapType());
        }

        var placed = atlasGrid.TryPlace(assetId, targetIndex);
        if (!placed)
        {
            StatusMessage = atlasGrid.Slots[targetIndex].IsLocked
                ? "That slot is locked. Unlock it before assigning an image."
                : "That image could not be assigned to the selected slot.";
            return false;
        }

        Slots[targetIndex].Refresh(asset, GetSelectedDisplayMapType());
        SelectSlot(Slots[targetIndex]);
        StatusMessage = $"Assigned {asset.DisplayName} to slot {targetIndex + 1}.";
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
        Slots[slotIndex].Refresh(asset, GetSelectedDisplayMapType());
    }

    private void RefreshSlotsForAsset(string assetId)
    {
        foreach (var slot in atlasGrid.Slots.Where(slot => string.Equals(slot.AssetId, assetId, StringComparison.Ordinal)))
        {
            RefreshSlot(slot.Index);
        }
    }

    private void RefreshSlotPreviews()
    {
        foreach (var slot in atlasGrid.Slots)
        {
            RefreshSlot(slot.Index);
        }
    }

    private TextureMapType GetSelectedDisplayMapType() => SelectedDisplayChannel switch
    {
        "Base Color" => TextureMapType.BaseColor,
        "Normal" => TextureMapType.Normal,
        "Roughness" => TextureMapType.Roughness,
        "Metallic" => TextureMapType.Metallic,
        "Ambient Occlusion" => TextureMapType.AmbientOcclusion,
        "Alpha" => TextureMapType.Alpha,
        _ => throw new InvalidOperationException($"Unsupported display channel '{SelectedDisplayChannel}'.")
    };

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
        OnPropertyChanged(nameof(SharedScalePercent));
        OnPropertyChanged(nameof(SharedScaleDisplay));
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
        selectedSlot.Refresh(asset, GetSelectedDisplayMapType());
        StatusMessage = shouldLock
            ? $"Slot {selectedSlot.Index + 1} is locked in place."
            : $"Slot {selectedSlot.Index + 1} is unlocked.";
        NotifySelectedSlotChanged();
    }

    private void ResetSelectedSlotTransform()
    {
        var resetSlots = selectedSlotIndexes
            .Select(index => Slots[index])
            .Where(slot => slot.IsOccupied && !slot.IsLocked)
            .ToArray();
        if (resetSlots.Length == 0)
        {
            return;
        }

        foreach (var slot in resetSlots)
        {
            slot.OffsetX = 0;
            slot.OffsetY = 0;
            slot.Scale = 1;
        }

        StatusMessage = resetSlots.Length == 1
            ? $"Reset slot {resetSlots[0].Index + 1} to centered fit."
            : $"Reset {resetSlots.Length} selected slots to centered fit.";
        NotifySelectedSlotChanged();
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
        foreach (var slot in newGrid.Slots)
        {
            slot.Padding = GlobalSlotPadding;
        }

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
            newGrid.Slots[index].Padding = oldSlots[index].Padding;
            newGrid.Slots[index].MaskLayers.AddRange(oldSlots[index].MaskLayers.Select(layer => layer.Clone()));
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
            slotViewModel.SetAtlasLayout(AtlasWidth, AtlasHeight, HorizontalSlots, VerticalSlots, AtlasOuterPadding);
            slotViewModel.Refresh(ImportedAssets.FirstOrDefault(asset => string.Equals(asset.Id, slot.AssetId, StringComparison.Ordinal)), GetSelectedDisplayMapType());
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
            slot.SetAtlasLayout(AtlasWidth, AtlasHeight, HorizontalSlots, VerticalSlots, AtlasOuterPadding);
        }
    }

    private static string FormatSharedValue(IEnumerable<double> values)
    {
        var selected = values.Distinct().Take(2).ToArray();
        return selected.Length == 1 ? selected[0].ToString("F0", CultureInfo.CurrentCulture) : "Mixed";
    }

    private int GetCommonPaddingValue(Func<AtlasSlotViewModel, int> selector)
    {
        var values = selectedSlotIndexes.Select(index => selector(Slots[index])).Distinct().Take(2).ToArray();
        return values.Length == 1 ? values[0] : 0;
    }

    private string FormatCommonPaddingValue(Func<AtlasSlotViewModel, int> selector)
    {
        var values = selectedSlotIndexes.Select(index => selector(Slots[index])).Distinct().Take(2).ToArray();
        return values.Length == 1 ? values[0].ToString(CultureInfo.CurrentCulture) : "Mixed";
    }

    private void SetSelectedPadding(Action<AtlasSlotViewModel> update)
    {
        foreach (var index in selectedSlotIndexes)
        {
            if (!Slots[index].IsLocked)
            {
                update(Slots[index]);
            }
        }

        NotifySelectedPaddingChanged();
    }

    private void NotifySelectedPaddingChanged()
    {
        OnPropertyChanged(nameof(SharedSlotPadding));
        OnPropertyChanged(nameof(SharedSlotPaddingDisplay));
    }

    private void ClearSelectedSlots()
    {
        foreach (var index in selectedSlotIndexes)
        {
            if (index >= 0 && index < Slots.Count)
            {
                Slots[index].IsSelected = false;
            }
        }

        selectedSlotIndexes.Clear();
        selectedSlotIndex = null;
        NotifySelectedSlotChanged();
    }

    private void NotifySelectedSlotChanged()
    {
        OnPropertyChanged(nameof(SelectedSlot));
        OnPropertyChanged(nameof(SelectedSlotDescription));
        OnPropertyChanged(nameof(IsProjectSettingsSelected));
        OnPropertyChanged(nameof(IsImportedAssetsSelected));
        OnPropertyChanged(nameof(IsSlotSelected));
        OnPropertyChanged(nameof(IsSingleSlotSelected));
        OnPropertyChanged(nameof(SelectedSlotCount));
        OnPropertyChanged(nameof(SharedScalePercent));
        OnPropertyChanged(nameof(SharedScaleDisplay));
        OnPropertyChanged(nameof(SharedOffsetXPercent));
        OnPropertyChanged(nameof(SharedOffsetXDisplay));
        OnPropertyChanged(nameof(SharedOffsetYPercent));
        OnPropertyChanged(nameof(SharedOffsetYDisplay));
        NotifySelectedPaddingChanged();
        OnPropertyChanged(nameof(UsedSlotCount));
        OnPropertyChanged(nameof(AvailableSlotCount));
        OnPropertyChanged(nameof(LockedSlotCount));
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
