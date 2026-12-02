using AtlasCore;
using System.Collections.ObjectModel;
using System.IO;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;

namespace AtlasPacker;

public partial class ExportPresetEditorWindow : Window, INotifyPropertyChanged
{
    private static readonly IReadOnlyList<MapOption> mapOptions =
    [
        new("Unused", string.Empty),
        new("Base Color", nameof(TextureMapType.BaseColor)),
        new("Normal", nameof(TextureMapType.Normal)),
        new("Roughness", nameof(TextureMapType.Roughness)),
        new("Metallic", nameof(TextureMapType.Metallic)),
        new("Ambient Occlusion", nameof(TextureMapType.AmbientOcclusion)),
        new("Alpha", nameof(TextureMapType.Alpha)),
        new("Painted Mask", nameof(TextureMapType.PaintedMask))
    ];

    private static readonly IReadOnlyList<OutputTypeOption> outputTypeOptions =
    [
        new("Separate R / G / B / A", CustomExportOutputType.SeparateChannels),
        new("RGB + Alpha", CustomExportOutputType.RgbAndAlpha)
    ];

    private CustomExportPreset? selectedPreset;
    private CustomExportTexture? selectedTexture;

    public ExportPresetEditorWindow(IEnumerable<CustomExportPreset> presets)
    {
        InitializeComponent();
        var workArea = SystemParameters.WorkArea;
        Width = workArea.Width * 0.9;
        Height = workArea.Height * 0.9;
        Presets = new ObservableCollection<CustomExportPreset>(presets.Select(preset => preset.Clone()));
        DataContext = this;
        SelectedPreset = Presets.FirstOrDefault();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public static IReadOnlyList<MapOption> MapOptions => mapOptions;

    public static IReadOnlyList<OutputTypeOption> OutputTypeOptions => outputTypeOptions;

    public ObservableCollection<CustomExportPreset> Presets { get; }

    public CustomExportPreset? SelectedPreset
    {
        get => selectedPreset;
        set
        {
            if (SetField(ref selectedPreset, value))
            {
                SelectedTexture = value?.Textures.FirstOrDefault();
                OnPropertyChanged(nameof(HasSelectedPreset));
            }
        }
    }

    public CustomExportTexture? SelectedTexture
    {
        get => selectedTexture;
        set
        {
            if (SetField(ref selectedTexture, value))
            {
                OnPropertyChanged(nameof(HasSelectedTexture));
            }
        }
    }

    public bool HasSelectedPreset => SelectedPreset is not null;

    public bool HasSelectedTexture => SelectedTexture is not null;

    private void AddPreset_Click(object sender, RoutedEventArgs e)
    {
        var preset = new CustomExportPreset("New preset", [new CustomExportTexture()]);
        Presets.Add(preset);
        SelectedPreset = preset;
    }

    private void RemovePreset_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedPreset is not { } preset)
        {
            return;
        }

        var index = Presets.IndexOf(preset);
        Presets.Remove(preset);
        SelectedPreset = Presets.Count == 0 ? null : Presets[Math.Min(index, Presets.Count - 1)];
    }

    private void AddTexture_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedPreset is not { } preset)
        {
            return;
        }

        var texture = new CustomExportTexture { Suffix = $"_Packed{preset.Textures.Count + 1}" };
        preset.Textures.Add(texture);
        SelectedTexture = texture;
    }

    private void RemoveTexture_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedPreset is not { } preset || SelectedTexture is not { } texture)
        {
            return;
        }

        var index = preset.Textures.IndexOf(texture);
        preset.Textures.Remove(texture);
        SelectedTexture = preset.Textures.Count == 0 ? null : preset.Textures[Math.Min(index, preset.Textures.Count - 1)];
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            CustomExportPresetStore.Validate(Presets);
            DialogResult = true;
        }
        catch (InvalidDataException exception)
        {
            MessageBox.Show(this, exception.Message, "Invalid export preset", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    public sealed record MapOption(string Name, string Value);

    public sealed record OutputTypeOption(string Name, CustomExportOutputType Value);
}
