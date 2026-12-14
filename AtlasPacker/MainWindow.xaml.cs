using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using AtlasCore;
using AtlasPacker.ViewModels;

namespace AtlasPacker;

public partial class MainWindow : Window
{
    private const string AssetDragFormat = "AtlasPacker.AssetId";
    private const string SlotDragFormat = "AtlasPacker.SlotIndex";
    private Point dragStartPoint;
    private bool synchronizingImportedSelection;
    private int maximumUndoSteps = 100;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainWindowViewModel();
        LoadApplicationOptions();
        Loaded += (_, _) => ShowNewProjectDialog();
    }

    private void NewProjectMenu_Click(object sender, RoutedEventArgs e)
    {
        ShowNewProjectDialog();
    }

    private void OpenProjectMenu_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Open AtlasPacker project",
            Filter = "AtlasPacker project (*.atlaspack)|*.atlaspack|All files (*.*)|*.*",
            DefaultExt = ".atlaspack",
            CheckFileExists = true
        };

        if (dialog.ShowDialog(this) != true || DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        try
        {
            viewModel.LoadProject(dialog.FileName);
        }
        catch (Exception exception)
        {
            MessageBox.Show(this, $"Could not open the project: {exception.Message}", "Open project failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void SaveProjectMenu_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "Save AtlasPacker project",
            Filter = "AtlasPacker project (*.atlaspack)|*.atlaspack",
            DefaultExt = ".atlaspack",
            AddExtension = true,
            OverwritePrompt = true,
            FileName = "AtlasProject.atlaspack"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            viewModel.SaveProject(dialog.FileName);
        }
        catch (Exception exception)
        {
            MessageBox.Show(this, $"Could not save the project: {exception.Message}", "Save project failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ExportPresetsMenu_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        var dialog = new ExportPresetEditorWindow(viewModel.GetCustomExportPresets(), viewModel.TextureChannels) { Owner = this };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            viewModel.SaveCustomExportPresets(dialog.Presets);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException)
        {
            MessageBox.Show(this, $"Could not save custom export presets: {exception.Message}", "Export preset save failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void GlobalBackgroundButton_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        var dialog = CreateBackgroundImageDialog("Choose global Base Color background");
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            viewModel.SetGlobalBackground(dialog.FileName);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or FormatException)
        {
            MessageBox.Show(this, $"Could not load the global background image: {exception.Message}", "Background image failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ClearGlobalBackgroundButton_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
        {
            viewModel.ClearGlobalBackground();
        }
    }

    private void SlotBackgroundButton_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel || viewModel.SelectedSlot is not { } slot || !viewModel.IsSingleSlotSelected)
        {
            return;
        }

        var dialog = CreateBackgroundImageDialog($"Choose background for slot {slot.Index + 1}");
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            viewModel.SetSlotCustomBackground(slot.Index, dialog.FileName);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or FormatException)
        {
            MessageBox.Show(this, $"Could not load the slot background image: {exception.Message}", "Background image failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ClearSlotBackgroundButton_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel && viewModel.SelectedSlot is { } slot && viewModel.IsSingleSlotSelected)
        {
            viewModel.ClearSlotCustomBackground(slot.Index);
        }
    }

    private static OpenFileDialog CreateBackgroundImageDialog(string title) => new()
    {
        Title = title,
        Filter = "Image files (*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff;*.tga)|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff;*.tga|All files (*.*)|*.*",
        CheckFileExists = true
    };

    private void TextureSetSettingsMenu_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        var dialog = new TextureSetSettingsWindow(viewModel.TextureChannels) { Owner = this };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            viewModel.ApplyTextureChannels(dialog.Channels);
        }
        catch (Exception exception) when (exception is InvalidDataException or InvalidOperationException)
        {
            MessageBox.Show(this, exception.Message, "Texture channel settings failed", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OptionsMenu_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OptionsWindow(maximumUndoSteps) { Owner = this };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var options = new ApplicationOptions { MaximumUndoSteps = dialog.MaximumUndoSteps };
        try
        {
            ApplicationOptionsStore.Save(options);
            maximumUndoSteps = options.MaximumUndoSteps;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException)
        {
            MessageBox.Show(this, $"Could not save application options: {exception.Message}", "Options save failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void LoadApplicationOptions()
    {
        try
        {
            maximumUndoSteps = ApplicationOptionsStore.Load().MaximumUndoSteps;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException)
        {
            MessageBox.Show(this, $"Could not load application options; using the default undo limit of {maximumUndoSteps}: {exception.Message}", "Options load failed", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ExitMenu_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void ShowNewProjectDialog()
    {
        var dialog = new NewProjectDialog { Owner = this };
        if (dialog.ShowDialog() == true && DataContext is MainWindowViewModel viewModel)
        {
            viewModel.StartNewProject(dialog.AtlasWidth, dialog.AtlasHeight, dialog.HorizontalSlots, dialog.VerticalSlots, dialog.Engine, dialog.ChannelMode, dialog.IsResolutionLocked);
        }
    }

    private void ImportImagesButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Import texture images",
            Filter = "Image files (*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff;*.tga)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff;*.tga|All files (*.*)|*.*",
            Multiselect = true,
            CheckFileExists = true
        };

        if (dialog.ShowDialog(this) == true && DataContext is MainWindowViewModel viewModel)
        {
            viewModel.ImportImages(dialog.FileNames);
            if (viewModel.SelectedAsset is not null)
            {
                SetImportedListSelection([viewModel.SelectedAsset]);
                ImportedAssetsList.ScrollIntoView(viewModel.SelectedAsset);
            }
        }
    }

    private void ImportedAssets_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!synchronizingImportedSelection && DataContext is MainWindowViewModel viewModel && sender is ListBox listBox)
        {
            viewModel.SetSelectedAssets(listBox.SelectedItems.OfType<ImportedTextureGroupViewModel>().Select(asset => asset.Id));
        }
    }

    private void SetImportedListSelection(IEnumerable<ImportedTextureGroupViewModel> groups)
    {
        synchronizingImportedSelection = true;
        try
        {
            ImportedAssetsList.SelectedItems.Clear();
            foreach (var group in groups)
            {
                ImportedAssetsList.SelectedItems.Add(group);
            }
        }
        finally
        {
            synchronizingImportedSelection = false;
        }
    }

    private void SelectAllImportedAssets_Click(object sender, RoutedEventArgs e)
    {
        SetImportedAssetSelection(ImportedAssetsList.Items.OfType<ImportedTextureGroupViewModel>());
    }

    private void InvertImportedAssetSelection_Click(object sender, RoutedEventArgs e)
    {
        var selectedGroups = ImportedAssetsList.SelectedItems.OfType<ImportedTextureGroupViewModel>()
            .ToHashSet();
        SetImportedAssetSelection(ImportedAssetsList.Items.OfType<ImportedTextureGroupViewModel>()
            .Where(group => !selectedGroups.Contains(group)));
    }

    private void SelectUnplacedImportedAssets_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
        {
            SetImportedAssetSelection(viewModel.GetImportedAssetsNotInGrid());
        }
    }

    private void DeselectImportedAssets_Click(object sender, RoutedEventArgs e)
    {
        SetImportedAssetSelection([]);
    }

    private void ToggleImportedAssetFolders_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        var expanded = viewModel.ToggleImportedAssetFoldersExpanded();
        ToggleImportedFoldersButton.Content = expanded ? "▾" : "▸";
        ToggleImportedFoldersButton.ToolTip = expanded ? "Collapse all folders" : "Expand all folders";
    }

    private void SetImportedAssetSelection(IEnumerable<ImportedTextureGroupViewModel> groups)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        var selection = groups.ToArray();
        SetImportedListSelection(selection);
        viewModel.SetSelectedAssets(selection.Select(group => group.Id));
    }

    private void ImportedMap_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not ImportedTextureMapViewModel map
            || DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        viewModel.SelectImportedMap(map.Group.Id, map.MapType);
        SetImportedListSelection([map.Group]);
        ImportedAssetsList.ScrollIntoView(map.Group);
    }

    private void RemoveSelectedMapButton_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
        {
            viewModel.RemoveSelectedImportedMap();
        }
    }

    private void UngroupSelectedMapButton_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel || !viewModel.UngroupSelectedImportedMap())
        {
            return;
        }

        if (viewModel.SelectedAsset is { } selectedAsset)
        {
            SetImportedListSelection([selectedAsset]);
            ImportedAssetsList.ScrollIntoView(selectedAsset);
        }
    }

    private void ReplaceSelectedMapButton_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        var dialog = new OpenFileDialog
        {
            Title = "Replace selected texture map",
            Filter = "Image files (*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff;*.tga)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff;*.tga|All files (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };

        if (dialog.ShowDialog(this) == true)
        {
            viewModel.ReplaceSelectedImportedMap(dialog.FileName);
        }
    }

    private void ReimportSelectedMapButton_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
        {
            viewModel.ReimportSelectedImportedMap();
        }
    }

    private void GroupSelectedAssetsButton_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        var selectedIds = viewModel.SelectedAssetIds.ToHashSet(StringComparer.Ordinal);
        var selectedGroups = viewModel.ImportedAssets.Where(group => selectedIds.Contains(group.Id)).ToArray();
        var textures = selectedGroups.SelectMany(group => group.Textures).DistinctBy(texture => texture.SourcePath).ToArray();
        if (textures.Length < 2)
        {
            viewModel.GroupSelectedAssets(viewModel.SelectedAssetIds);
            return;
        }

        var filenameChannels = viewModel.TextureChannels.Select(channel => new KeyValuePair<string, TextureMapType>(channel.Name, channel.MapType));
        var detectedChannels = textures
            .Select(texture => AtlasCore.TextureMapNameParser.TryParse(Path.GetFileName(texture.SourcePath), filenameChannels, out _, out var mapType)
                ? (Texture: texture, MapType: (TextureMapType?)mapType)
                : (Texture: texture, MapType: (TextureMapType?)null))
            .ToArray();
        var needsChannelAssignment = detectedChannels.Any(item => item.MapType is null)
            || detectedChannels.Where(item => item.MapType.HasValue).GroupBy(item => item.MapType).Any(group => group.Count() > 1);
        if (needsChannelAssignment)
        {
            var dialog = new TextureMapAssignmentDialog(textures, viewModel.TextureChannels) { Owner = this };
            if (dialog.ShowDialog() != true
                || !viewModel.GroupSelectedAssets(viewModel.SelectedAssetIds, dialog.GetAssignments()))
            {
                return;
            }
        }
        else if (!viewModel.GroupSelectedAssets(viewModel.SelectedAssetIds))
        {
            return;
        }

        if (viewModel.SelectedAsset is not null)
        {
            SetImportedListSelection([viewModel.SelectedAsset]);
            ImportedAssetsList.ScrollIntoView(viewModel.SelectedAsset);
        }
    }

    private void ExportAtlasesButton_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "Choose atlas output name, format, and folder",
            Filter = "PNG image (*.png)|*.png|Targa image (*.tga)|*.tga|Bitmap image (*.bmp)|*.bmp|JPEG image (*.jpg)|*.jpg|TIFF image (*.tif)|*.tif",
            DefaultExt = ".png",
            AddExtension = true,
            OverwritePrompt = false,
            FileName = "Atlas"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        var extensions = new[] { ".png", ".tga", ".bmp", ".jpg", ".tif" };
        var outputPath = Path.ChangeExtension(dialog.FileName, extensions[dialog.FilterIndex - 1]);
        IReadOnlyList<string> outputPaths;
        try
        {
            outputPaths = viewModel.GetExportFilePaths(outputPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or InvalidOperationException)
        {
            MessageBox.Show(this, $"Could not prepare atlas export: {exception.Message}", "Export failed", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        var existingPaths = outputPaths.Where(File.Exists).ToArray();
        if (existingPaths.Length > 0)
        {
            var fileList = string.Join(Environment.NewLine, existingPaths.Select(Path.GetFileName));
            var response = MessageBox.Show(
                this,
                $"These atlas files already exist. Overwrite them?{Environment.NewLine}{Environment.NewLine}{fileList}",
                "Confirm overwrite",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (response != MessageBoxResult.Yes)
            {
                return;
            }
        }

        try
        {
            viewModel.ExportAtlases(outputPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException or InvalidOperationException)
        {
            MessageBox.Show(this, $"Could not export atlas images: {exception.Message}", "Export failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ImportedAssets_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        dragStartPoint = e.GetPosition(null);
        if (FindVisualAncestor<CheckBox>(e.OriginalSource as DependencyObject) is not { DataContext: ImportedTextureGroupViewModel group }
            || sender is not ListBox listBox
            || DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        var selectedIds = viewModel.SelectedAssetIds.ToHashSet(StringComparer.Ordinal);
        if (!selectedIds.Add(group.Id))
        {
            selectedIds.Remove(group.Id);
        }

        viewModel.SetSelectedAssets(selectedIds);
        SetImportedListSelection(viewModel.ImportedAssets.Where(asset => selectedIds.Contains(asset.Id)));
        e.Handled = true;
    }

    private void ImportedAssets_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || sender is not ListBox listBox
            || FindVisualAncestor<CheckBox>(e.OriginalSource as DependencyObject) is not null)
        {
            return;
        }

        var currentPosition = e.GetPosition(null);
        if (!HasExceededDragThreshold(currentPosition))
        {
            return;
        }

        var asset = (e.OriginalSource as FrameworkElement)?.DataContext as ImportedTextureGroupViewModel;
        if (asset is null)
        {
            return;
        }

        var data = new DataObject(AssetDragFormat, asset.Id);
        DragDrop.DoDragDrop(listBox, data, DragDropEffects.Copy | DragDropEffects.Move);
    }

    private void Workspace_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (ReferenceEquals(sender, e.OriginalSource) && DataContext is MainWindowViewModel viewModel)
        {
            viewModel.SelectProjectSettings();
        }
    }

    private void SlotLockButton_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is AtlasSlotViewModel slot && DataContext is MainWindowViewModel viewModel)
        {
            viewModel.ToggleSlotLock(slot.Index);
        }
    }

    private void MaskSlotButton_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not AtlasSlotViewModel slot
            || DataContext is not MainWindowViewModel viewModel
            || !viewModel.TryGetMaskingData(slot.Index, out var texture, out var layers)
            || texture is null)
        {
            return;
        }

        var dialog = new MaskingEditorWindow(texture, layers, maximumUndoSteps) { Owner = this };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            viewModel.SetSlotMaskLayers(slot.Index, dialog.ResultLayers);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            MessageBox.Show(this, $"Could not apply the mask layers: {exception.Message}", "Masking failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void TransformHandle_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (sender is not Thumb thumb || thumb.DataContext is not AtlasSlotViewModel slot || DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        var widthDelta = slot.BaseImageWidth > 0 ? e.HorizontalChange / slot.BaseImageWidth : 0;
        var heightDelta = slot.BaseImageHeight > 0 ? e.VerticalChange / slot.BaseImageHeight : 0;
        var scaleDelta = (widthDelta + heightDelta) / 2;
        viewModel.AdjustSlotScale(slot.Index, scaleDelta);
    }

    private void TransformTextBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && sender is TextBox textBox)
        {
            textBox.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
            e.Handled = true;
        }
    }

    private void Slot_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        dragStartPoint = e.GetPosition(null);
        var originalSource = e.OriginalSource as DependencyObject;
        if (FindVisualAncestor<Button>(originalSource) is not null || FindVisualAncestor<Thumb>(originalSource) is not null)
        {
            return;
        }

        if (sender is not FrameworkElement element || element.DataContext is not AtlasSlotViewModel slot || DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        if (FindVisualAncestor<Image>(originalSource) is { Source: not null })
        {
            var extend = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            viewModel.SelectSlots([slot.Index], extend);
        }
        else
        {
            viewModel.SelectProjectSettings();
        }

        e.Handled = true;
    }

    private static T? FindVisualAncestor<T>(DependencyObject? element) where T : DependencyObject
    {
        while (element is not null)
        {
            if (element is T ancestor)
            {
                return ancestor;
            }

            element = VisualTreeHelper.GetParent(element);
        }

        return null;
    }

    private void Slot_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel || !viewModel.IsDragReorderMode
            || e.LeftButton != MouseButtonState.Pressed || sender is not FrameworkElement element
            || element.DataContext is not AtlasSlotViewModel slot || !slot.IsOccupied || slot.IsLocked)
        {
            return;
        }

        if (FindVisualAncestor<Image>(e.OriginalSource as DependencyObject) is not { Source: not null })
        {
            return;
        }

        var currentPosition = e.GetPosition(null);
        if (!HasExceededDragThreshold(currentPosition))
        {
            return;
        }

        var data = new DataObject(SlotDragFormat, slot.Index);
        DragDrop.DoDragDrop(element, data, DragDropEffects.Move);
    }

    private void Slot_DragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(AssetDragFormat))
        {
            e.Effects = DragDropEffects.Copy;
        }
        else if (e.Data.GetDataPresent(SlotDragFormat)
            && DataContext is MainWindowViewModel viewModel && viewModel.IsDragReorderMode)
        {
            e.Effects = DragDropEffects.Move;
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }

        e.Handled = true;
    }

    private void Slot_Drop(object sender, DragEventArgs e)
    {
        if (sender is not FrameworkElement element || element.DataContext is not AtlasSlotViewModel target || DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        if (e.Data.GetDataPresent(AssetDragFormat) && e.Data.GetData(AssetDragFormat) is string assetId)
        {
            viewModel.PlaceAssetInSlot(assetId, target.Index);
        }
        else if (viewModel.IsDragReorderMode && e.Data.GetDataPresent(SlotDragFormat) && e.Data.GetData(SlotDragFormat) is int sourceIndex)
        {
            viewModel.MoveSlot(sourceIndex, target.Index);
        }

        e.Handled = true;
    }

    private bool HasExceededDragThreshold(Point currentPosition)
    {
        return Math.Abs(currentPosition.X - dragStartPoint.X) >= SystemParameters.MinimumHorizontalDragDistance
            || Math.Abs(currentPosition.Y - dragStartPoint.Y) >= SystemParameters.MinimumVerticalDragDistance;
    }
}
