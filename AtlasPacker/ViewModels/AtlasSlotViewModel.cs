using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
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
    private int atlasOuterPadding;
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
    private readonly RectangleGeometry imageClip = new();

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

    public int Padding
    {
        get => slot.Padding;
        set
        {
            slot.Padding = value;
            OnPropertyChanged();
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

    public Geometry ImageClip => imageClip;

    public double BaseImageWidth => imageSourceWidth <= 0 || cellWidth <= 0 || cellHeight <= 0
        ? 0
        : imageSourceWidth * Math.Min(1.0, Math.Min(ContentWidth / imageSourceWidth, ContentHeight / imageSourceHeight)) * globalScale;

    public double BaseImageHeight => imageSourceWidth <= 0 || cellWidth <= 0 || cellHeight <= 0
        ? 0
        : imageSourceHeight * Math.Min(1.0, Math.Min(ContentWidth / imageSourceWidth, ContentHeight / imageSourceHeight)) * globalScale;

    private double ContentWidth => Math.Max(1, cellWidth - (Math.Min(Padding, Math.Max(0, (int)(cellWidth - 1) / 2)) * 2));

    private double ContentHeight => Math.Max(1, cellHeight - (Math.Min(Padding, Math.Max(0, (int)(cellHeight - 1) / 2)) * 2));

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

    public void SetAtlasLayout(int width, int height, int columns, int rows, int outerPadding = 0)
    {
        atlasWidth = width;
        atlasHeight = height;
        horizontalSlots = columns;
        verticalSlots = rows;
        atlasOuterPadding = outerPadding;
        UpdateCellMetrics();
    }

    public void Refresh(ImportedTextureGroupViewModel? asset = null, TextureMapType? displayMapType = null)
    {
        assetLabel = asset?.DisplayName;
        var displayedTexture = displayMapType is TextureMapType mapType
            ? asset?.Maps.GetValueOrDefault(mapType)
            : asset?.Textures.FirstOrDefault();
        preview = displayedTexture is null ? null : CreateMaskedPreview(displayedTexture, asset);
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

    private BitmapSource CreateMaskedPreview(ImportedTextureViewModel texture, ImportedTextureGroupViewModel? group)
    {
        var activeLayers = slot.MaskLayers.Where(layer => layer.IsEnabled && layer.Strokes.Count > 0).Reverse().ToArray();
        var representativeTexture = group?.Maps.GetValueOrDefault(TextureMapType.BaseColor)
            ?? group?.Maps.GetValueOrDefault(TextureMapType.Normal)
            ?? group?.Textures.FirstOrDefault();
        var sourceMask = texture.Asset.ExistingAlphaMask ?? representativeTexture?.Asset.ExistingAlphaMask;
        if (activeLayers.Length == 0 && sourceMask is null)
        {
            return texture.Preview;
        }

        var source = new FormatConvertedBitmap(texture.Preview, PixelFormats.Bgra32, null, 0);
        var width = source.PixelWidth;
        var height = source.PixelHeight;
        var pixels = new byte[checked(width * height * 4)];
        source.CopyPixels(pixels, width * 4, 0);
        var maskWidth = activeLayers.FirstOrDefault()?.Width ?? sourceMask?.Width ?? texture.Width;
        var maskHeight = activeLayers.FirstOrDefault()?.Height ?? sourceMask?.Height ?? texture.Height;

        for (var y = 0; y < height; y++)
        {
            var sourceY = Math.Min(texture.Height - 1, (int)((long)y * texture.Height / height));
            var layerY = Math.Min(maskHeight - 1, (int)((long)sourceY * maskHeight / texture.Height));
            var sourceMaskY = sourceMask is null ? 0 : Math.Min(sourceMask.Height - 1, (int)((long)sourceY * sourceMask.Height / texture.Height));
            for (var x = 0; x < width; x++)
            {
                var sourceX = Math.Min(texture.Width - 1, (int)((long)x * texture.Width / width));
                var layerX = Math.Min(maskWidth - 1, (int)((long)sourceX * maskWidth / texture.Width));
                var alpha = pixels[((y * width) + x) * 4 + 3];
                if (sourceMask is not null)
                {
                    var sourceMaskX = Math.Min(sourceMask.Width - 1, (int)((long)sourceX * sourceMask.Width / texture.Width));
                    alpha = (byte)((alpha * sourceMask.GetValue(sourceMaskX, sourceMaskY) + 127) / 255);
                }

                foreach (var layer in activeLayers)
                {
                    alpha = layer.ApplyToMaskValue(alpha, layerX, layerY);
                }

                pixels[((y * width) + x) * 4 + 3] = alpha;
            }
        }

        var bitmap = BitmapSource.Create(width, height, source.DpiX, source.DpiY, PixelFormats.Bgra32, null, pixels, width * 4);
        bitmap.Freeze();
        return bitmap;
    }

    private void UpdateCellMetrics()
    {
        if (atlasWidth <= 0 || atlasHeight <= 0 || horizontalSlots <= 0 || verticalSlots <= 0)
        {
            return;
        }

        var marginX = Math.Min(atlasOuterPadding, Math.Max(0, (atlasWidth - 1) / 2));
        var marginY = Math.Min(atlasOuterPadding, Math.Max(0, (atlasHeight - 1) / 2));
        var contentWidth = atlasWidth - (marginX * 2);
        var contentHeight = atlasHeight - (marginY * 2);
        var column = Index % horizontalSlots;
        var row = Index / horizontalSlots;
        var left = marginX + (column * contentWidth / horizontalSlots);
        var right = marginX + ((column + 1) * contentWidth / horizontalSlots);
        var top = marginY + (row * contentHeight / verticalSlots);
        var bottom = marginY + ((row + 1) * contentHeight / verticalSlots);
        cellLeft = left;
        cellTop = top;
        cellWidth = right - left;
        cellHeight = bottom - top;
        OnPropertyChanged(nameof(CellLeft));
        OnPropertyChanged(nameof(CellTop));
        OnPropertyChanged(nameof(CellWidth));
        OnPropertyChanged(nameof(CellHeight));
        UpdateImageMetrics();
    }

    private void UpdateImageMetrics()
    {
        if (cellWidth <= 0 || cellHeight <= 0)
        {
            imageWidth = 0;
            imageHeight = 0;
            imageOffsetLeft = 0;
            imageOffsetTop = 0;
            imageClip.Rect = Rect.Empty;
        }
        else
        {
            var horizontalPadding = Math.Min(Padding, Math.Max(0, (int)(cellWidth - 1) / 2));
            var verticalPadding = Math.Min(Padding, Math.Max(0, (int)(cellHeight - 1) / 2));
            var contentWidth = Math.Max(1, cellWidth - (horizontalPadding * 2));
            var contentHeight = Math.Max(1, cellHeight - (verticalPadding * 2));
            imageClip.Rect = new Rect(horizontalPadding, verticalPadding, contentWidth, contentHeight);

            if (imageSourceWidth <= 0 || imageSourceHeight <= 0)
            {
                imageWidth = 0;
                imageHeight = 0;
                imageOffsetLeft = 0;
                imageOffsetTop = 0;
            }
            else
            {
                var fitScale = Math.Min(1.0, Math.Min(contentWidth / imageSourceWidth, contentHeight / imageSourceHeight));
                imageWidth = imageSourceWidth * fitScale * Scale * globalScale;
                imageHeight = imageSourceHeight * fitScale * Scale * globalScale;
                imageOffsetLeft = horizontalPadding + ((cellWidth - (horizontalPadding * 2) - imageWidth) / 2) + (OffsetX * cellWidth);
                imageOffsetTop = verticalPadding + ((cellHeight - (verticalPadding * 2) - imageHeight) / 2) + (OffsetY * cellHeight);
            }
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
