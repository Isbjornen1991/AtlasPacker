using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using AtlasCore;
using AtlasPacker.ViewModels;

namespace AtlasPacker;

public partial class TextureMapAssignmentDialog : Window
{
    private static readonly string[] ChannelNames = ["Base Color", "Normal", "Roughness", "Metallic", "Ambient Occlusion", "Alpha"];

    public TextureMapAssignmentDialog(IEnumerable<ImportedTextureViewModel> textures)
    {
        InitializeComponent();
        Assignments = new ObservableCollection<TextureMapAssignmentItem>(textures.Select(texture => new TextureMapAssignmentItem(texture, ChannelNames)));
        DataContext = this;
    }

    public ObservableCollection<TextureMapAssignmentItem> Assignments { get; }

    public IReadOnlyDictionary<string, TextureMapType> GetAssignments()
    {
        return Assignments.ToDictionary(item => item.SourcePath, item => item.SelectedMapType, StringComparer.OrdinalIgnoreCase);
    }

    private void Combine_Click(object sender, RoutedEventArgs e)
    {
        var duplicate = Assignments
            .GroupBy(item => item.SelectedMapType)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicate is not null)
        {
            MessageBox.Show(this, $"Assign each image to a different channel. '{duplicate.First().SelectedChannelName}' is selected more than once.", "Duplicate channel", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}

public sealed class TextureMapAssignmentItem
{
    private readonly IReadOnlyDictionary<string, TextureMapType> channelMap = new Dictionary<string, TextureMapType>(StringComparer.Ordinal)
    {
        ["Base Color"] = TextureMapType.BaseColor,
        ["Normal"] = TextureMapType.Normal,
        ["Roughness"] = TextureMapType.Roughness,
        ["Metallic"] = TextureMapType.Metallic,
        ["Ambient Occlusion"] = TextureMapType.AmbientOcclusion,
        ["Alpha"] = TextureMapType.Alpha
    };

    public TextureMapAssignmentItem(ImportedTextureViewModel texture, IReadOnlyList<string> channelNames)
    {
        Texture = texture;
        ChannelNames = channelNames;
        SelectedChannelName = TextureMapNameParser.TryParse(Path.GetFileName(texture.SourcePath), out _, out var detectedType)
            ? GetChannelName(detectedType)
            : "Base Color";
    }

    public ImportedTextureViewModel Texture { get; }

    public string DisplayName => Texture.DisplayName;

    public string SourcePath => Texture.SourcePath;

    public IReadOnlyList<string> ChannelNames { get; }

    public string SelectedChannelName { get; set; }

    public TextureMapType SelectedMapType => channelMap[SelectedChannelName];

    private static string GetChannelName(TextureMapType mapType) => mapType switch
    {
        TextureMapType.BaseColor => "Base Color",
        TextureMapType.AmbientOcclusion => "Ambient Occlusion",
        _ => mapType.ToString()
    };
}
