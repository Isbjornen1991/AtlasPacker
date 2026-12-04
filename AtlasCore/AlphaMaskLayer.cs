using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace AtlasCore;

public enum MaskPaintMode
{
    Add,
    Subtract
}

public enum MaskBrushShape
{
    Round,
    Square
}

public readonly record struct MaskPoint(int X, int Y);

public sealed class MaskStroke
{
    public MaskStroke(MaskPaintMode mode, int brushSize, byte opacity, MaskBrushShape brushShape = MaskBrushShape.Round)
    {
        if (!Enum.IsDefined(mode))
        {
            throw new ArgumentOutOfRangeException(nameof(mode));
        }

        if (brushSize is < 1 or > 512)
        {
            throw new ArgumentOutOfRangeException(nameof(brushSize));
        }

        if (!Enum.IsDefined(brushShape))
        {
            throw new ArgumentOutOfRangeException(nameof(brushShape));
        }

        Mode = mode;
        BrushSize = brushSize;
        Opacity = opacity;
        BrushShape = brushShape;
    }

    public MaskPaintMode Mode { get; }

    public int BrushSize { get; }

    public byte Opacity { get; }

    public MaskBrushShape BrushShape { get; }

    public List<MaskPoint> Points { get; } = [];

    public MaskStroke Clone()
    {
        var clone = new MaskStroke(Mode, BrushSize, Opacity, BrushShape);
        clone.Points.AddRange(Points);
        return clone;
    }
}

public sealed class MaskStrokeDelta
{
    private Dictionary<int, MaskPixelTransform>? changes = [];
    private int[] pixelIndexes = [];
    private MaskPixelTransform[] before = [];

    internal MaskStrokeDelta(AlphaMaskLayer layer, MaskStroke stroke)
    {
        Layer = layer;
        Stroke = stroke;
    }

    internal AlphaMaskLayer Layer { get; }

    internal MaskStroke Stroke { get; }

    internal bool IsApplied { get; set; } = true;

    internal bool IsSealed { get; private set; }

    public int ChangedPixelCount => pixelIndexes.Length == 0 ? changes?.Count ?? 0 : pixelIndexes.Length;

    internal void RecordBefore(int index, byte scale, byte offset)
    {
        changes?.TryAdd(index, new MaskPixelTransform(scale, offset));
    }

    internal void Seal()
    {
        if (IsSealed)
        {
            return;
        }

        IsSealed = true;
        if (changes is null)
        {
            return;
        }

        pixelIndexes = new int[changes.Count];
        before = new MaskPixelTransform[changes.Count];
        var index = 0;
        foreach (var (pixel, state) in changes)
        {
            pixelIndexes[index] = pixel;
            before[index] = state;
            index++;
        }

        changes = null;
    }

    internal ReadOnlySpan<int> PixelIndexes => pixelIndexes;

    internal ReadOnlySpan<MaskPixelTransform> Before => before;
}

internal readonly record struct MaskPixelTransform(byte Scale, byte Offset);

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
        transformScale.Values.CopyTo(clone.transformScale.MutableValues);
        transformOffset.Values.CopyTo(clone.transformOffset.MutableValues);
        clone.strokes.AddRange(strokes.Select(stroke => stroke.Clone()));
        return clone;
    }

    public MaskStroke BeginStroke(MaskPaintMode mode, int brushSize, byte opacity, MaskBrushShape brushShape = MaskBrushShape.Round)
    {
        var stroke = new MaskStroke(mode, brushSize, opacity, brushShape);
        strokes.Add(stroke);
        return stroke;
    }

    public MaskStrokeDelta BeginStrokeEdit(MaskStroke stroke)
    {
        ArgumentNullException.ThrowIfNull(stroke);
        if (strokes.Count == 0 || !ReferenceEquals(strokes[^1], stroke))
        {
            throw new ArgumentException("The stroke is not active on this layer.", nameof(stroke));
        }

        return new MaskStrokeDelta(this, stroke);
    }

    public void AddPoint(MaskStroke stroke, MaskPoint point) => AddPoint(stroke, point, null);

    public void AddPoint(MaskStroke stroke, MaskPoint point, MaskStrokeDelta? edit)
    {
        ArgumentNullException.ThrowIfNull(stroke);
        if (strokes.Count == 0 || !ReferenceEquals(strokes[^1], stroke))
        {
            throw new ArgumentException("The stroke is not the active stroke for this layer.", nameof(stroke));
        }

        if (edit is not null && (edit.Layer != this || !ReferenceEquals(edit.Stroke, stroke) || !edit.IsApplied || edit.IsSealed))
        {
            throw new ArgumentException("The stroke edit does not match the active stroke.", nameof(edit));
        }

        if (point.X < 0 || point.X >= Width || point.Y < 0 || point.Y >= Height)
        {
            throw new ArgumentOutOfRangeException(nameof(point), "Paint points must be inside the mask dimensions.");
        }

        stroke.Points.Add(point);
        PaintDab(stroke.Mode, point.X, point.Y, stroke.BrushSize, stroke.Opacity, stroke.BrushShape, edit);
    }

    public void CompleteStrokeEdit(MaskStrokeDelta edit)
    {
        ArgumentNullException.ThrowIfNull(edit);
        if (edit.Layer != this || !edit.IsApplied || edit.IsSealed)
        {
            throw new ArgumentException("The stroke edit cannot be completed in its current state.", nameof(edit));
        }

        edit.Seal();
    }

    public void UndoStroke(MaskStrokeDelta edit)
    {
        ValidateEdit(edit, isApplied: true);
        if (strokes.Count == 0 || !ReferenceEquals(strokes[^1], edit.Stroke))
        {
            throw new InvalidOperationException("Only the most recent stroke on this layer can be undone.");
        }

        ApplyTransformChanges(edit, edit.Before);
        strokes.RemoveAt(strokes.Count - 1);
        edit.IsApplied = false;
        OnPropertyChanged(nameof(Strokes));
    }

    public void RedoStroke(MaskStrokeDelta edit)
    {
        ValidateEdit(edit, isApplied: false);
        strokes.Add(edit.Stroke);
        foreach (var point in edit.Stroke.Points)
        {
            PaintDab(edit.Stroke.Mode, point.X, point.Y, edit.Stroke.BrushSize, edit.Stroke.Opacity, edit.Stroke.BrushShape, null);
        }

        edit.IsApplied = true;
        OnPropertyChanged(nameof(Strokes));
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
                PaintDab(copy.Mode, point.X, point.Y, copy.BrushSize, copy.Opacity, copy.BrushShape, null);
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

    private void ValidateEdit(MaskStrokeDelta edit, bool isApplied)
    {
        ArgumentNullException.ThrowIfNull(edit);
        if (edit.Layer != this || edit.IsApplied != isApplied || !edit.IsSealed
            || edit.ChangedPixelCount == 0 && edit.Stroke.Points.Count == 0)
        {
            throw new ArgumentException("The stroke edit is not in the expected state for this operation.", nameof(edit));
        }
    }

    private void ApplyTransformChanges(MaskStrokeDelta edit, ReadOnlySpan<MaskPixelTransform> states)
    {
        var indexes = edit.PixelIndexes;
        for (var index = 0; index < indexes.Length; index++)
        {
            var pixel = indexes[index];
            transformScale.MutableValues[pixel] = states[index].Scale;
            transformOffset.MutableValues[pixel] = states[index].Offset;
        }
    }

    private void PaintDab(MaskPaintMode mode, int centerX, int centerY, int brushSize, byte opacity, MaskBrushShape brushShape, MaskStrokeDelta? edit)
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
                var deltaX = Math.Abs(x - centerX);
                var deltaY = Math.Abs(y - centerY);
                var distance = brushShape == MaskBrushShape.Round
                    ? Math.Sqrt((deltaX * deltaX) + (deltaY * deltaY))
                    : Math.Max(deltaX, deltaY);
                var edgeCoverage = Math.Clamp(radius + 0.5 - distance, 0, 1);
                if (edgeCoverage <= 0)
                {
                    continue;
                }

                var coverage = (byte)Math.Clamp((int)Math.Round(opacity * edgeCoverage), 0, 255);
                var pixel = (y * Width) + x;
                var scale = transformScale.MutableValues[pixel];
                var offset = transformOffset.MutableValues[pixel];
                var inverseCoverage = 255 - coverage;
                var nextScale = (scale * inverseCoverage + 127) / 255;
                var nextOffset = (offset * inverseCoverage + (mode == MaskPaintMode.Add ? coverage * 255 : 0) + 127) / 255;
                var nextState = new MaskPixelTransform((byte)nextScale, (byte)Math.Clamp(nextOffset, 0, 255 - nextScale));
                if (edit is not null)
                {
                    edit.RecordBefore(pixel, scale, offset);
                }

                transformScale.MutableValues[pixel] = nextState.Scale;
                transformOffset.MutableValues[pixel] = nextState.Offset;
            }
        }
    }
}
