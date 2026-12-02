using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace AtlasCore;

public enum MaskPaintMode
{
    Add,
    Subtract
}

public readonly record struct MaskPoint(int X, int Y);

public sealed class MaskStroke
{
    public MaskStroke(MaskPaintMode mode, int brushSize, byte opacity)
    {
        if (!Enum.IsDefined(mode))
        {
            throw new ArgumentOutOfRangeException(nameof(mode));
        }

        if (brushSize is < 1 or > 512)
        {
            throw new ArgumentOutOfRangeException(nameof(brushSize));
        }

        Mode = mode;
        BrushSize = brushSize;
        Opacity = opacity;
    }

    public MaskPaintMode Mode { get; }

    public int BrushSize { get; }

    public byte Opacity { get; }

    public List<MaskPoint> Points { get; } = [];

    public MaskStroke Clone()
    {
        var clone = new MaskStroke(Mode, BrushSize, Opacity);
        clone.Points.AddRange(Points);
        return clone;
    }
}

public sealed class AlphaMaskLayer : INotifyPropertyChanged
{
    private readonly AlphaMaskBuffer transformScale;
    private readonly AlphaMaskBuffer transformOffset;
    private readonly List<MaskStroke> strokes = [];
    private string name = string.Empty;
    private bool isEnabled = true;

    public AlphaMaskLayer(string name, int width, int height)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Mask layer name cannot be empty.", nameof(name));
        }

        Name = name;
        transformScale = new AlphaMaskBuffer(width, height);
        transformScale.Fill(byte.MaxValue);
        transformOffset = new AlphaMaskBuffer(width, height);
        transformOffset.Clear();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Name
    {
        get => name;
        set
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException("Mask layer name cannot be empty.", nameof(value));
            }

            if (name == value)
            {
                return;
            }

            name = value;
            OnPropertyChanged();
        }
    }

    public bool IsEnabled
    {
        get => isEnabled;
        set
        {
            if (isEnabled == value)
            {
                return;
            }

            isEnabled = value;
            OnPropertyChanged();
        }
    }

    public int Width => transformScale.Width;

    public int Height => transformScale.Height;

    public IReadOnlyList<MaskStroke> Strokes => strokes;

    public AlphaMaskLayer Clone()
    {
        var clone = new AlphaMaskLayer(Name, Width, Height) { IsEnabled = IsEnabled };
        clone.ReplaceStrokes(strokes);
        return clone;
    }

    public MaskStroke BeginStroke(MaskPaintMode mode, int brushSize, byte opacity)
    {
        var stroke = new MaskStroke(mode, brushSize, opacity);
        strokes.Add(stroke);
        return stroke;
    }

    public void AddPoint(MaskStroke stroke, MaskPoint point)
    {
        ArgumentNullException.ThrowIfNull(stroke);
        if (strokes.Count == 0 || !ReferenceEquals(strokes[^1], stroke))
        {
            throw new ArgumentException("The stroke is not the active stroke for this layer.", nameof(stroke));
        }

        if (point.X < 0 || point.X >= Width || point.Y < 0 || point.Y >= Height)
        {
            throw new ArgumentOutOfRangeException(nameof(point), "Paint points must be inside the mask dimensions.");
        }

        stroke.Points.Add(point);
        PaintDab(stroke.Mode, point.X, point.Y, stroke.BrushSize, stroke.Opacity);
    }

    public byte ApplyToMaskValue(byte value, int x, int y)
    {
        var scale = transformScale.GetValue(x, y);
        var offset = transformOffset.GetValue(x, y);
        return (byte)Math.Clamp((scale * value + (offset * 255) + 127) / 255, 0, 255);
    }

    public void ReplaceStrokes(IEnumerable<MaskStroke> newStrokes)
    {
        ArgumentNullException.ThrowIfNull(newStrokes);
        strokes.Clear();
        transformScale.Fill(byte.MaxValue);
        transformOffset.Clear();
        foreach (var stroke in newStrokes)
        {
            if (stroke is null || stroke.Points.Any(point => point.X < 0 || point.X >= Width || point.Y < 0 || point.Y >= Height))
            {
                throw new ArgumentException("Mask layer contains an invalid stroke.", nameof(newStrokes));
            }

            var copy = stroke.Clone();
            strokes.Add(copy);
            foreach (var point in copy.Points)
            {
                PaintDab(copy.Mode, point.X, point.Y, copy.BrushSize, copy.Opacity);
            }
        }

        OnPropertyChanged(nameof(Strokes));
    }

    public static AlphaMaskBuffer Compose(IEnumerable<AlphaMaskLayer> layers, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(layers);
        var composite = new AlphaMaskBuffer(width, height);
        var output = composite.MutableValues;
        output.Fill(byte.MaxValue);
        var activeLayers = layers.Where(layer => layer.IsEnabled).Reverse().ToArray();
        foreach (var layer in activeLayers)
        {
            if (layer.Width != width || layer.Height != height)
            {
                throw new ArgumentException("Every enabled mask layer must have matching dimensions.", nameof(layers));
            }

            var scales = layer.transformScale.Values;
            var offsets = layer.transformOffset.Values;
            for (var pixel = 0; pixel < output.Length; pixel++)
            {
                output[pixel] = (byte)Math.Clamp((scales[pixel] * output[pixel] + (offsets[pixel] * 255) + 127) / 255, 0, 255);
            }
        }

        return composite;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private void PaintDab(MaskPaintMode mode, int centerX, int centerY, int brushSize, byte opacity)
    {
        var radius = Math.Max(0.5, brushSize / 2.0);
        var left = Math.Max(0, (int)Math.Floor(centerX - radius));
        var right = Math.Min(Width - 1, (int)Math.Ceiling(centerX + radius));
        var top = Math.Max(0, (int)Math.Floor(centerY - radius));
        var bottom = Math.Min(Height - 1, (int)Math.Ceiling(centerY + radius));
        for (var y = top; y <= bottom; y++)
        {
            for (var x = left; x <= right; x++)
            {
                var deltaX = x - centerX;
                var deltaY = y - centerY;
                var distance = Math.Sqrt((deltaX * deltaX) + (deltaY * deltaY));
                var edgeCoverage = Math.Clamp(radius + 0.5 - distance, 0, 1);
                if (edgeCoverage <= 0)
                {
                    continue;
                }

                var coverage = (byte)Math.Clamp((int)Math.Round(opacity * edgeCoverage), 0, 255);
                var scale = transformScale.GetValue(x, y);
                var offset = transformOffset.GetValue(x, y);
                var inverseCoverage = 255 - coverage;
                var nextScale = (scale * inverseCoverage + 127) / 255;
                var nextOffset = (offset * inverseCoverage + (mode == MaskPaintMode.Add ? coverage * 255 : 0) + 127) / 255;
                transformScale.SetValue(x, y, (byte)nextScale);
                transformOffset.SetValue(x, y, (byte)Math.Clamp(nextOffset, 0, 255 - nextScale));
            }
        }
    }
}
