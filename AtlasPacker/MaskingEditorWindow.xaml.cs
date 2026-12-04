using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AtlasCore;
using AtlasPacker.ViewModels;

namespace AtlasPacker;

public partial class MaskingEditorWindow : Window
{
    private readonly ImportedTextureViewModel texture;
    private readonly Stack<UndoRecord> undoStack = new();
    private readonly Stack<UndoRecord> redoStack = new();
    private readonly int maximumUndoSteps;
    private bool isPainting;
    private MaskPaintMode paintMode = MaskPaintMode.Add;
    private readonly int previewWidth;
    private readonly int previewHeight;
    private readonly byte[] maskPreviewPixels;
    private readonly WriteableBitmap maskPreviewBitmap;
    private AlphaMaskLayer? currentLayer;
    private MaskStroke? currentStroke;
    private MaskStrokeDelta? currentStrokeDelta;
    private Point lastPaintPoint;
    private Point lastCompletedPaintPoint;
    private bool hasLastCompletedPaintPoint;
    private MaskBrushShape brushShape = MaskBrushShape.Round;

    public MaskingEditorWindow(ImportedTextureViewModel texture, IEnumerable<AlphaMaskLayer> layers, int maximumUndoSteps = 100)
    {
        this.texture = texture ?? throw new ArgumentNullException(nameof(texture));
        ArgumentNullException.ThrowIfNull(layers);
        if (maximumUndoSteps is < 1 or > 500)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumUndoSteps), "Maximum undo steps must be between 1 and 500.");
        }

        this.maximumUndoSteps = maximumUndoSteps;
        InitializeComponent();
        DataContext = this;
        Layers = new ObservableCollection<AlphaMaskLayer>(layers.Select(layer => layer.Clone()));
        if (Layers.Count == 0)
        {
            Layers.Add(new AlphaMaskLayer("Mask Layer 1", texture.Width, texture.Height));
        }

        LayersList.SelectedIndex = 0;
        TextureTitle.Text = $"{texture.DisplayName}  ·  {texture.Width} × {texture.Height}";
        PaintCanvas.Width = texture.Width;
        PaintCanvas.Height = texture.Height;
        TextureImage.Width = texture.Width;
        TextureImage.Height = texture.Height;
        MaskOverlayImage.Width = texture.Width;
        MaskOverlayImage.Height = texture.Height;
        var previewScale = Math.Min(1.0, 1024.0 / Math.Max(texture.Width, texture.Height));
        previewWidth = Math.Max(1, (int)Math.Round(texture.Width * previewScale));
        previewHeight = Math.Max(1, (int)Math.Round(texture.Height * previewScale));
        maskPreviewPixels = new byte[checked(previewWidth * previewHeight * 4)];
        maskPreviewBitmap = new WriteableBitmap(previewWidth, previewHeight, 96, 96, PixelFormats.Bgra32, null);
        MaskOverlayImage.Source = maskPreviewBitmap;
        TextureImage.Source = CreateTextureBitmap(texture.Pixels);
        ZoomSlider.Value = Math.Clamp(75.0 * 1024 / Math.Max(texture.Width, texture.Height), 20, 100);
        UpdateZoom();
        UpdateBrushLabels();
        UpdatePaintModeButtons();
        UpdateMaskPreview();
        var workArea = SystemParameters.WorkArea;
        Width = workArea.Width * 0.9;
        Height = workArea.Height * 0.9;
        PreviewKeyDown += Window_PreviewKeyDown;
    }

    public ObservableCollection<AlphaMaskLayer> Layers { get; }

    public IReadOnlyList<AlphaMaskLayer> ResultLayers => Layers;

    private void AddModeButton_Click(object sender, RoutedEventArgs e)
    {
        paintMode = MaskPaintMode.Add;
        UpdatePaintModeButtons();
    }

    private void SubtractModeButton_Click(object sender, RoutedEventArgs e)
    {
        paintMode = MaskPaintMode.Subtract;
        UpdatePaintModeButtons();
    }

    private void BrushShapeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        brushShape = BrushShapeComboBox.SelectedIndex == 1 ? MaskBrushShape.Square : MaskBrushShape.Round;
        if (IsInitialized && PaintCanvas.IsMouseOver)
        {
            UpdateBrushCursor(Mouse.GetPosition(PaintCanvas));
        }
    }

    private void AddLayerButton_Click(object sender, RoutedEventArgs e)
    {
        ResetHistory();
        var layerNumber = 1;
        while (Layers.Any(layer => string.Equals(layer.Name, $"Mask Layer {layerNumber}", StringComparison.Ordinal)))
        {
            layerNumber++;
        }

        var layer = new AlphaMaskLayer($"Mask Layer {layerNumber}", texture.Width, texture.Height);
        Layers.Insert(0, layer);
        LayersList.SelectedItem = layer;
        UpdateMaskPreview();
    }

    private void DeleteLayerButton_Click(object sender, RoutedEventArgs e)
    {
        if (LayersList.SelectedItem is not AlphaMaskLayer layer)
        {
            return;
        }

        ResetHistory();
        var index = Layers.IndexOf(layer);
        Layers.Remove(layer);
        LayersList.SelectedIndex = Layers.Count == 0 ? -1 : Math.Min(index, Layers.Count - 1);
        UpdateMaskPreview();
    }

    private void ToggleLayerButton_Click(object sender, RoutedEventArgs e)
    {
        if (LayersList.SelectedItem is AlphaMaskLayer layer)
        {
            ResetHistory();
            layer.IsEnabled = !layer.IsEnabled;
            UpdateMaskPreview();
        }
    }

    private void MoveLayerUpButton_Click(object sender, RoutedEventArgs e) => MoveSelectedLayer(-1);

    private void MoveLayerDownButton_Click(object sender, RoutedEventArgs e) => MoveSelectedLayer(1);

    private void MoveSelectedLayer(int offset)
    {
        if (LayersList.SelectedItem is not AlphaMaskLayer layer)
        {
            return;
        }

        var index = Layers.IndexOf(layer);
        var target = index + offset;
        if (target < 0 || target >= Layers.Count)
        {
            return;
        }

        ResetHistory();
        Layers.Move(index, target);
        LayersList.SelectedItem = layer;
        UpdateMaskPreview();
    }

    private void LayersList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        currentLayer = LayersList.SelectedItem as AlphaMaskLayer;
        hasLastCompletedPaintPoint = false;
    }

    private void PaintCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (currentLayer is null || isPainting)
        {
            return;
        }

        var point = e.GetPosition(PaintCanvas);
        if (!IsInsideTexture(point))
        {
            return;
        }

        var strokeMode = paintMode == MaskPaintMode.Add ? MaskPaintMode.Subtract : MaskPaintMode.Add;
        currentStroke = currentLayer.BeginStroke(strokeMode, (int)Math.Round(BrushSizeSlider.Value), (byte)Math.Round(BrushStrengthSlider.Value * 255 / 100), brushShape);
        currentStrokeDelta = currentLayer.BeginStrokeEdit(currentStroke);
        isPainting = true;
        PaintCanvas.CaptureMouse();
        var lineStart = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) && hasLastCompletedPaintPoint
            ? lastCompletedPaintPoint
            : point;
        AddPaintPoint(lineStart, point);
        UpdateBrushCursor(point);
        e.Handled = true;
    }

    private void PaintCanvas_MouseMove(object sender, MouseEventArgs e)
    {
        var point = e.GetPosition(PaintCanvas);
        UpdateBrushCursor(point);
        if (!isPainting || currentStroke is null || currentLayer is null || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        AddPaintPoint(lastPaintPoint, point);
        e.Handled = true;
    }

    private void PaintCanvas_MouseLeave(object sender, MouseEventArgs e)
    {
        RoundBrushCursor.Visibility = Visibility.Collapsed;
        SquareBrushCursor.Visibility = Visibility.Collapsed;
    }

    private void PaintCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        FinishStroke();
        e.Handled = true;
    }

    private void PaintCanvas_LostMouseCapture(object sender, MouseEventArgs e)
    {
        FinishStroke();
    }

    private void AddPaintPoint(Point from, Point to)
    {
        if (currentStroke is null || currentLayer is null)
        {
            return;
        }

        var radius = Math.Max(0.5, currentStroke.BrushSize / 2.0);
        var dx = to.X - from.X;
        var dy = to.Y - from.Y;
        var distance = Math.Sqrt((dx * dx) + (dy * dy));
        var steps = Math.Max(1, (int)Math.Ceiling(distance / Math.Max(1, radius * 0.3)));
        var minimumX = texture.Width - 1;
        var minimumY = texture.Height - 1;
        var maximumX = 0;
        var maximumY = 0;
        for (var step = 0; step <= steps; step++)
        {
            var x = from.X + (dx * step / steps);
            var y = from.Y + (dy * step / steps);
            var pixel = new MaskPoint(
                Math.Clamp((int)Math.Round(x), 0, texture.Width - 1),
                Math.Clamp((int)Math.Round(y), 0, texture.Height - 1));
            if (currentStroke.Points.Count == 0 || currentStroke.Points[^1] != pixel)
            {
                currentLayer.AddPoint(currentStroke, pixel, currentStrokeDelta);
                minimumX = Math.Min(minimumX, pixel.X);
                minimumY = Math.Min(minimumY, pixel.Y);
                maximumX = Math.Max(maximumX, pixel.X);
                maximumY = Math.Max(maximumY, pixel.Y);
            }
        }

        lastPaintPoint = new Point(
            Math.Clamp(to.X, 0, texture.Width - 1),
            Math.Clamp(to.Y, 0, texture.Height - 1));
        if (maximumX >= minimumX && maximumY >= minimumY)
        {
            var margin = (int)Math.Ceiling(radius) + 1;
            UpdateMaskPreview(new Rect(minimumX - margin, minimumY - margin, maximumX - minimumX + (margin * 2) + 1, maximumY - minimumY + (margin * 2) + 1));
        }
    }

    private void FinishStroke()
    {
        if (!isPainting)
        {
            return;
        }

        isPainting = false;
        if (PaintCanvas.IsMouseCaptured)
        {
            PaintCanvas.ReleaseMouseCapture();
        }

        if (currentLayer is not null && currentStroke is not null && currentStrokeDelta is not null && currentStroke.Points.Count > 0)
        {
            currentLayer.CompleteStrokeEdit(currentStrokeDelta);
            PushUndoRecord(new UndoRecord(currentLayer, currentStrokeDelta));
            redoStack.Clear();
            UpdateHistoryButtons();
            lastCompletedPaintPoint = lastPaintPoint;
            hasLastCompletedPaintPoint = true;
        }

        currentStroke = null;
        currentStrokeDelta = null;
        UpdateMaskPreview();
    }

    private void UndoButton_Click(object sender, RoutedEventArgs e)
    {
        FinishStroke();
        if (undoStack.Count == 0)
        {
            return;
        }

        var record = undoStack.Pop();
        record.Layer.UndoStroke(record.Delta);
        redoStack.Push(record);
        UpdateHistoryButtons();
        UpdateMaskPreview();
    }

    private void RedoButton_Click(object sender, RoutedEventArgs e)
    {
        FinishStroke();
        if (redoStack.Count == 0)
        {
            return;
        }

        var record = redoStack.Pop();
        record.Layer.RedoStroke(record.Delta);
        PushUndoRecord(record);
        UpdateHistoryButtons();
        UpdateMaskPreview();
    }

    private void ZoomSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (IsInitialized)
        {
            UpdateZoom();
        }
    }

    private void PaintCanvas_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) == 0)
        {
            return;
        }

        ZoomSlider.Value = Math.Clamp(ZoomSlider.Value + (e.Delta > 0 ? 10 : -10), ZoomSlider.Minimum, ZoomSlider.Maximum);
        e.Handled = true;
    }

    private void BrushSettings_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (IsInitialized)
        {
            UpdateBrushLabels();
            if (PaintCanvas.IsMouseOver)
            {
                UpdateBrushCursor(Mouse.GetPosition(PaintCanvas));
            }
        }
    }

    private void DoneButton_Click(object sender, RoutedEventArgs e)
    {
        FinishStroke();
        DialogResult = true;
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.X && (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Alt)) == 0)
        {
            paintMode = paintMode == MaskPaintMode.Add ? MaskPaintMode.Subtract : MaskPaintMode.Add;
            UpdatePaintModeButtons();
            e.Handled = true;
            return;
        }

        if ((Keyboard.Modifiers & ModifierKeys.Control) == 0)
        {
            return;
        }

        if (e.Key == Key.Z)
        {
            UndoButton_Click(this, new RoutedEventArgs());
            e.Handled = true;
        }
        else if (e.Key == Key.Y)
        {
            RedoButton_Click(this, new RoutedEventArgs());
            e.Handled = true;
        }
    }

    private bool IsInsideTexture(Point point) => point.X >= 0 && point.Y >= 0 && point.X < texture.Width && point.Y < texture.Height;

    private void UpdateZoom()
    {
        var scale = ZoomSlider.Value / 100;
        PaintCanvas.LayoutTransform = new ScaleTransform(scale, scale);
        ZoomLabel.Text = $"{ZoomSlider.Value:0}%";
    }

    private void UpdateBrushLabels()
    {
        BrushSizeLabel.Text = $"{BrushSizeSlider.Value:0}px";
        BrushStrengthLabel.Text = $"{BrushStrengthSlider.Value:0}%";
    }

    private void UpdateBrushCursor(Point point)
    {
        var size = isPainting && currentStroke is not null
            ? currentStroke.BrushSize
            : Math.Round(BrushSizeSlider.Value);
        var shape = isPainting && currentStroke is not null ? currentStroke.BrushShape : brushShape;
        FrameworkElement cursor = shape == MaskBrushShape.Round ? RoundBrushCursor : SquareBrushCursor;
        RoundBrushCursor.Visibility = Visibility.Collapsed;
        SquareBrushCursor.Visibility = Visibility.Collapsed;
        cursor.Width = size;
        cursor.Height = size;
        Canvas.SetLeft(cursor, point.X - (size / 2));
        Canvas.SetTop(cursor, point.Y - (size / 2));
        cursor.Visibility = IsInsideTexture(point) ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdatePaintModeButtons()
    {
        AddModeButton.Background = paintMode == MaskPaintMode.Add ? new SolidColorBrush(Color.FromRgb(45, 98, 70)) : new SolidColorBrush(Color.FromRgb(38, 52, 72));
        SubtractModeButton.Background = paintMode == MaskPaintMode.Subtract ? new SolidColorBrush(Color.FromRgb(120, 55, 55)) : new SolidColorBrush(Color.FromRgb(38, 52, 72));
    }

    private void PushUndoRecord(UndoRecord record)
    {
        undoStack.Push(record);
        if (undoStack.Count <= maximumUndoSteps)
        {
            return;
        }

        var retainedRecords = undoStack.Take(maximumUndoSteps).Reverse().ToArray();
        undoStack.Clear();
        foreach (var retainedRecord in retainedRecords)
        {
            undoStack.Push(retainedRecord);
        }
    }

    private void UpdateHistoryButtons()
    {
        UndoButton.IsEnabled = undoStack.Count > 0;
        RedoButton.IsEnabled = redoStack.Count > 0;
    }

    private void ResetHistory()
    {
        undoStack.Clear();
        redoStack.Clear();
        UpdateHistoryButtons();
    }

    private void UpdateMaskPreview(Rect? changedSourceRegion = null)
    {
        var left = 0;
        var top = 0;
        var right = previewWidth;
        var bottom = previewHeight;
        if (changedSourceRegion is Rect region)
        {
            left = Math.Clamp((int)Math.Floor(region.Left * previewWidth / texture.Width), 0, previewWidth - 1);
            top = Math.Clamp((int)Math.Floor(region.Top * previewHeight / texture.Height), 0, previewHeight - 1);
            right = Math.Clamp((int)Math.Ceiling(region.Right * previewWidth / texture.Width) + 1, left + 1, previewWidth);
            bottom = Math.Clamp((int)Math.Ceiling(region.Bottom * previewHeight / texture.Height) + 1, top + 1, previewHeight);
        }

        for (var y = top; y < bottom; y++)
        {
            var sourceY = Math.Min(texture.Height - 1, (int)((long)y * texture.Height / previewHeight));
            for (var x = left; x < right; x++)
            {
                var sourceX = Math.Min(texture.Width - 1, (int)((long)x * texture.Width / previewWidth));
                var value = GetCompositeMaskValue(sourceX, sourceY);
                var offset = ((y * previewWidth) + x) * 4;
                maskPreviewPixels[offset] = 24;
                maskPreviewPixels[offset + 1] = 36;
                maskPreviewPixels[offset + 2] = 255;
                maskPreviewPixels[offset + 3] = (byte)(((255 - value) * 150) / 255);
            }
        }

        var dirty = new Int32Rect(left, top, right - left, bottom - top);
        maskPreviewBitmap.WritePixels(dirty, maskPreviewPixels, previewWidth * 4, (top * previewWidth + left) * 4);
        UpdateBrushLabels();
        UpdateHistoryButtons();
    }

    private byte GetCompositeMaskValue(int x, int y)
    {
        var value = byte.MaxValue;
        foreach (var layer in Layers.Reverse())
        {
            if (!layer.IsEnabled)
            {
                continue;
            }

            value = layer.ApplyToMaskValue(value, x, y);
        }

        return value;
    }

    private static BitmapSource CreateTextureBitmap(TexturePixelBuffer source)
    {
        var rgba = source.Pixels.ToArray();
        for (var offset = 0; offset < rgba.Length; offset += 4)
        {
            (rgba[offset], rgba[offset + 2]) = (rgba[offset + 2], rgba[offset]);
        }

        var bitmap = BitmapSource.Create(source.Width, source.Height, 96, 96, PixelFormats.Bgra32, null, rgba, source.Width * 4);
        bitmap.Freeze();
        return bitmap;
    }

    private sealed record UndoRecord(AlphaMaskLayer Layer, MaskStrokeDelta Delta);
}
