using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Media.Imaging;
using AtlasCore;

namespace AtlasPacker.ViewModels;

public sealed class ImportedTextureGroupViewModel : INotifyPropertyChanged
{
    private readonly Dictionary<TextureMapType, ImportedTextureViewModel> maps = [];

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

    public IReadOnlyDictionary<TextureMapType, ImportedTextureViewModel> Maps => maps;

    public int Width => RepresentativeAsset?.Width ?? 0;

    public int Height => RepresentativeAsset?.Height ?? 0;

    public string DimensionsLabel => Maps.Count == 0 ? string.Empty : $"{Width} × {Height}";

    public string MapSummary => !IsAutomaticGroup && maps.Count == 1
        ? "Single image"
        : string.Join(" · ", maps.Keys.OrderBy(type => type).Select(FormatMapName));

    public BitmapSource? Preview => RepresentativeAsset?.Preview;

    public IEnumerable<ImportedTextureViewModel> Textures => maps.Values;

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

    private static string FormatMapName(TextureMapType type) => type switch
    {
        TextureMapType.BaseColor => "Base Color",
        TextureMapType.AmbientOcclusion => "AO",
        _ => type.ToString()
    };

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
