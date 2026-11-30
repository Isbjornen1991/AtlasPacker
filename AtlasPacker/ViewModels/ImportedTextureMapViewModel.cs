using AtlasCore;
using System.Windows.Media.Imaging;

namespace AtlasPacker.ViewModels;

public sealed class ImportedTextureMapViewModel
{
    public ImportedTextureMapViewModel(ImportedTextureGroupViewModel group, TextureMapType mapType, ImportedTextureViewModel texture)
    {
        Group = group;
        MapType = mapType;
        Texture = texture;
    }

    public ImportedTextureGroupViewModel Group { get; }

    public TextureMapType MapType { get; }

    public ImportedTextureViewModel Texture { get; }

    public bool IsSelected => Group.SelectedMapType == MapType;

    public string ChannelName => MapType switch
    {
        TextureMapType.BaseColor => "Base Color",
        TextureMapType.AmbientOcclusion => "Ambient Occlusion",
        _ => MapType.ToString()
    };

    public string DisplayName => Texture.DisplayName;

    public string DimensionsLabel => Texture.DimensionsLabel;

    public BitmapSource Preview => Texture.Preview;
}
