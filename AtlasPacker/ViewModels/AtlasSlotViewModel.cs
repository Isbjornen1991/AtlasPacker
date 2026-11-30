using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Media.Imaging;
using AtlasCore;

namespace AtlasPacker.ViewModels;

public sealed class AtlasSlotViewModel : INotifyPropertyChanged
{
    private readonly AtlasSlot slot;
    private bool isSelected;
    private string? assetLabel;
    private BitmapSource? preview;
    private bool isDisplayMapMissing;
    private string? displayMapMissingLabel;
    private int atlasWidth;
    private int atlasHeight;
    private int horizontalSlots;
    private int verticalSlots;
    private int imageSourceWidth;
    private int imageSourceHeight;
    private double cellLeft;
    private double cellTop;
    private double cellWidth;
    private double cellHeight;
    private double imageWidth;
    private double imageHeight;
    private double imageOffsetLeft;
    private double imageOffsetTop;
    private double globalScale = 1.0;

    public AtlasSlotViewModel(AtlasSlot slot)
    {
        this.slot = slot;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public int Index => slot.Index;

    public string SlotLabel => $"SLOT {Index + 1:00}";

    public string AssetLabel => slot.IsOccupied ? assetLabel ?? Path.GetFileName(slot.AssetId) : "Empty";

    public BitmapSource? Preview => preview;

    public bool IsDisplayMapMissing => isDisplayMapMissing;

    public string? DisplayMapMissingLabel => displayMapMissingLabel;

    public string LockLabel => slot.IsLocked ? "LOCKED" : "UNLOCKED";

    public string LockIcon => slot.IsLocked ? "🔒" : "🔓";

    public bool IsOccupied => slot.IsOccupied;

    public bool IsLocked => slot.IsLocked;

    public double OffsetX
    {
        get => slot.OffsetX;
        set
        {
            slot.OffsetX = Math.Clamp(value, -0.25, 0.25);
            OnPropertyChanged();
            OnPropertyChanged(nameof(OffsetXPercent));
            OnPropertyChanged(nameof(OffsetDescription));
            UpdateImageMetrics();
        }
    }

    public double OffsetY
    {
        get => slot.OffsetY;
        set
        {
            slot.OffsetY = Math.Clamp(value, -0.25, 0.25);
            OnPropertyChanged();
            OnPropertyChanged(nameof(OffsetYPercent));
            OnPropertyChanged(nameof(OffsetDescription));
            UpdateImageMetrics();
        }
    }

    public double Scale
    {
        get => slot.Scale;
        set
        {
            slot.Scale = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ScalePercent));
            OnPropertyChanged(nameof(ScaleDescription));
            UpdateImageMetrics();
        }
    }

    public string OffsetDescription => $"X {OffsetX:P0} · Y {OffsetY:P0}";

    public string ScaleDescription => $"{Scale:P0}";

    public double OffsetXPercent
    {
        get => OffsetX * 100;
        set
        {
            if (!double.IsFinite(value))
            {
                return;
            }

            OffsetX = Math.Clamp(value, -25, 25) / 100;
            OnPropertyChanged();
        }
    }

    public double OffsetYPercent
    {
        get => OffsetY * 100;
        set
        {
            if (!double.IsFinite(value))
            {
                return;
            }

            OffsetY = Math.Clamp(value, -25, 25) / 100;
            OnPropertyChanged();
        }
    }

    public double ScalePercent
    {
        get => Scale * 100;
        set
        {
            if (!double.IsFinite(value))
            {
                return;
            }

            Scale = Math.Clamp(value, 10, 400) / 100;
            OnPropertyChanged();
        }
    }

    public double CellLeft => cellLeft;

    public double CellTop => cellTop;

    public double CellWidth => cellWidth;

    public double CellHeight => cellHeight;

    public double ImageWidth => imageWidth;

    public double ImageHeight => imageHeight;

    public double ImageOffsetLeft => imageOffsetLeft;

    public double ImageOffsetTop => imageOffsetTop;

    public double BaseImageWidth => imageSourceWidth <= 0 || cellWidth <= 0 || cellHeight <= 0
        ? 0
        : imageSourceWidth * Math.Min(1.0, Math.Min(cellWidth / imageSourceWidth, cellHeight / imageSourceHeight)) * globalScale;

    public double BaseImageHeight => imageSourceWidth <= 0 || cellWidth <= 0 || cellHeight <= 0
        ? 0
        : imageSourceHeight * Math.Min(1.0, Math.Min(cellWidth / imageSourceWidth, cellHeight / imageSourceHeight)) * globalScale;

    public double TransformHandleLeft => ImageOffsetLeft + ImageWidth - 7;

    public double TransformHandleTop => ImageOffsetTop + ImageHeight - 7;

    public bool IsSelected
    {
        get => isSelected;
        set
        {
            if (isSelected == value)
            {
                return;
            }

            isSelected = value;
            OnPropertyChanged();
        }
    }

    public void SetGlobalScale(double scale)
    {
        globalScale = scale;
        UpdateImageMetrics();
    }

    public void SetAtlasLayout(int width, int height, int columns, int rows)
    {
        atlasWidth = width;
        atlasHeight = height;
        horizontalSlots = columns;
        verticalSlots = rows;
        UpdateCellMetrics();
    }

    public void Refresh(ImportedTextureGroupViewModel? asset = null, TextureMapType? displayMapType = null)
    {
        assetLabel = asset?.DisplayName;
        var displayedTexture = displayMapType is TextureMapType mapType
            ? asset?.Maps.GetValueOrDefault(mapType)
            : asset?.Textures.FirstOrDefault();
        preview = displayedTexture?.Preview;
        imageSourceWidth = displayedTexture?.Width ?? 0;
        imageSourceHeight = displayedTexture?.Height ?? 0;
        isDisplayMapMissing = asset is not null && displayMapType is TextureMapType requestedMap && displayedTexture is null;
        displayMapMissingLabel = isDisplayMapMissing ? $"NO {FormatMapName(displayMapType!.Value).ToUpperInvariant()} MAP" : null;
        UpdateImageMetrics();
        OnPropertyChanged(nameof(AssetLabel));
        OnPropertyChanged(nameof(Preview));
        OnPropertyChanged(nameof(IsDisplayMapMissing));
        OnPropertyChanged(nameof(DisplayMapMissingLabel));
        OnPropertyChanged(nameof(LockLabel));
        OnPropertyChanged(nameof(LockIcon));
        OnPropertyChanged(nameof(IsOccupied));
        OnPropertyChanged(nameof(IsLocked));
        OnPropertyChanged(nameof(OffsetX));
        OnPropertyChanged(nameof(OffsetY));
        OnPropertyChanged(nameof(Scale));
        OnPropertyChanged(nameof(OffsetDescription));
        OnPropertyChanged(nameof(OffsetXPercent));
        OnPropertyChanged(nameof(OffsetYPercent));
        OnPropertyChanged(nameof(ScaleDescription));
        OnPropertyChanged(nameof(ScalePercent));
    }

    private void UpdateCellMetrics()
    {
        if (atlasWidth <= 0 || atlasHeight <= 0 || horizontalSlots <= 0 || verticalSlots <= 0)
        {
            return;
        }

        var column = Index % horizontalSlots;
        var row = Index / horizontalSlots;
        cellLeft = (double)column * atlasWidth / horizontalSlots;
        cellTop = (double)row * atlasHeight / verticalSlots;
        cellWidth = (double)atlasWidth / horizontalSlots;
        cellHeight = (double)atlasHeight / verticalSlots;
        OnPropertyChanged(nameof(CellLeft));
        OnPropertyChanged(nameof(CellTop));
        OnPropertyChanged(nameof(CellWidth));
        OnPropertyChanged(nameof(CellHeight));
        UpdateImageMetrics();
    }

    private void UpdateImageMetrics()
    {
        if (cellWidth <= 0 || cellHeight <= 0 || imageSourceWidth <= 0 || imageSourceHeight <= 0)
        {
            imageWidth = 0;
            imageHeight = 0;
            imageOffsetLeft = 0;
            imageOffsetTop = 0;
        }
        else
        {
            var fitScale = Math.Min(1.0, Math.Min(cellWidth / imageSourceWidth, cellHeight / imageSourceHeight));
            imageWidth = imageSourceWidth * fitScale * Scale * globalScale;
            imageHeight = imageSourceHeight * fitScale * Scale * globalScale;
            imageOffsetLeft = ((cellWidth - imageWidth) / 2) + (OffsetX * cellWidth);
            imageOffsetTop = ((cellHeight - imageHeight) / 2) + (OffsetY * cellHeight);
        }

        OnPropertyChanged(nameof(ImageWidth));
        OnPropertyChanged(nameof(ImageHeight));
        OnPropertyChanged(nameof(ImageOffsetLeft));
        OnPropertyChanged(nameof(ImageOffsetTop));
        OnPropertyChanged(nameof(BaseImageWidth));
        OnPropertyChanged(nameof(BaseImageHeight));
        OnPropertyChanged(nameof(TransformHandleLeft));
        OnPropertyChanged(nameof(TransformHandleTop));
    }

    private static string FormatMapName(TextureMapType mapType) => mapType switch
    {
        TextureMapType.BaseColor => "Base Color",
        TextureMapType.AmbientOcclusion => "Ambient Occlusion",
        _ => mapType.ToString()
    };

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
