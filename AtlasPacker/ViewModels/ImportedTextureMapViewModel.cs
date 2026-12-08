using AtlasCore;
using System.Windows.Media.Imaging;

namespace AtlasPacker.ViewModels;

public sealed class ImportedTextureMapViewModel
{
    public ImportedTextureMapViewModel(ImportedTextureGroupViewModel group, TextureMapType mapType, ImportedTextureViewModel texture, string? channelName = null)
    {
        Group = group;
        MapType = mapType;
        Texture = texture;
        ChannelName = channelName ?? mapType.ToString();
    }

    public ImportedTextureGroupViewModel Group { get; }

    public TextureMapType MapType { get; }

    public ImportedTextureViewModel Texture { get; }

    public bool IsSelected => Group.SelectedMapType == MapType;

    public string ChannelName { get; }

    public string DisplayName => Texture.DisplayName;

    public string DimensionsLabel => Texture.DimensionsLabel;

    public BitmapSource Preview => Texture.Preview;
}
