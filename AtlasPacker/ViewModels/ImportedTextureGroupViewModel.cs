using AtlasCore;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media.Imaging;

namespace AtlasPacker.ViewModels;

public sealed class ImportedTextureGroupViewModel : INotifyPropertyChanged
{
    private readonly Dictionary<TextureMapType, ImportedTextureViewModel> maps = [];
    private bool isSelected;
    private bool isExpanded = true;
    private TextureMapType? selectedMapType;
    public Func<TextureMapType, string>? ChannelNameResolver { get; set; }

    public ImportedTextureGroupViewModel(string id, string displayName, bool isAutomaticGroup)
    {
        Id = id;
        DisplayName = displayName;
        IsAutomaticGroup = isAutomaticGroup;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Id { get; }

    public string DisplayName { get; }

    public bool IsAutomaticGroup { get; }

    public bool IsSelected
    {
        get => isSelected;
        internal set => SetField(ref isSelected, value);
    }

    public bool IsExpanded
    {
        get => isExpanded;
        set => SetField(ref isExpanded, value);
    }

    public TextureMapType? SelectedMapType
    {
        get => selectedMapType;
        internal set
        {
            if (selectedMapType != value)
            {
                SetField(ref selectedMapType, value);
                OnPropertyChanged(nameof(MapItems));
            }
        }
    }

    public IReadOnlyDictionary<TextureMapType, ImportedTextureViewModel> Maps => maps;

    public int Width => RepresentativeAsset?.Width ?? 0;

    public int Height => RepresentativeAsset?.Height ?? 0;

    public string DimensionsLabel => Maps.Count == 0 ? string.Empty : $"{Width} × {Height}";

    public string MapSummary => !IsAutomaticGroup && maps.Count == 1
        ? "Single image"
        : string.Join(" · ", maps.Keys.OrderBy(type => type.ToString(), StringComparer.OrdinalIgnoreCase).Select(GetChannelName));

    public BitmapSource? Preview => RepresentativeAsset?.Preview;

    public IEnumerable<ImportedTextureViewModel> Textures => maps.Values;

    public IEnumerable<ImportedTextureMapViewModel> MapItems => maps
        .OrderBy(pair => pair.Key.ToString(), StringComparer.OrdinalIgnoreCase)
        .Select(pair => new ImportedTextureMapViewModel(this, pair.Key, pair.Value, GetChannelName(pair.Key)))
        .ToArray();

    public bool ContainsSourcePath(string path) => maps.Values.Any(asset => string.Equals(asset.SourcePath, path, StringComparison.OrdinalIgnoreCase));

    public bool TryAdd(TextureMapType mapType, ImportedTextureViewModel texture)
    {
        if (maps.ContainsKey(mapType))
        {
            return false;
        }

        maps.Add(mapType, texture);
        NotifyMapsChanged();
        return true;
    }

    public void SetMap(TextureMapType mapType, ImportedTextureViewModel texture)
    {
        maps[mapType] = texture;
        NotifyMapsChanged();
    }

    public bool RemoveMap(TextureMapType mapType)
    {
        if (!maps.Remove(mapType))
        {
            return false;
        }

        if (SelectedMapType == mapType)
        {
            SelectedMapType = null;
        }

        NotifyMapsChanged();
        return true;
    }

    public void RemapSingleMap(TextureMapType mapType)
    {
        if (maps.Count != 1)
        {
            throw new InvalidOperationException("Only a single-map texture set can be remapped.");
        }

        var texture = maps.Values.Single();
        maps.Clear();
        maps.Add(mapType, texture);
        NotifyMapsChanged();
    }

    private void NotifyMapsChanged()
    {
        OnPropertyChanged(nameof(Maps));
        OnPropertyChanged(nameof(MapItems));
        OnPropertyChanged(nameof(Width));
        OnPropertyChanged(nameof(Height));
        OnPropertyChanged(nameof(DimensionsLabel));
        OnPropertyChanged(nameof(MapSummary));
        OnPropertyChanged(nameof(Preview));
    }

    private ImportedTextureViewModel? RepresentativeAsset =>
        maps.GetValueOrDefault(TextureMapType.BaseColor)
        ?? maps.GetValueOrDefault(TextureMapType.Normal)
        ?? maps.Values.FirstOrDefault();

    public void RefreshChannelNames()
    {
        OnPropertyChanged(nameof(MapSummary));
        OnPropertyChanged(nameof(MapItems));
    }

    private string GetChannelName(TextureMapType type) => ChannelNameResolver?.Invoke(type) ?? type switch
    {
        var map when map == TextureMapType.BaseColor => "Base Color",
        var map when map == TextureMapType.AmbientOcclusion => "AO",
        _ => type.ToString()
    };

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        OnPropertyChanged(propertyName);
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
