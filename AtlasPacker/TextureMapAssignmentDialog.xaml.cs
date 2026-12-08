using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using AtlasCore;
using AtlasPacker.ViewModels;

namespace AtlasPacker;

public partial class TextureMapAssignmentDialog : Window
{
    public TextureMapAssignmentDialog(IEnumerable<ImportedTextureViewModel> textures, IEnumerable<TextureChannelDefinition> channels)
    {
        InitializeComponent();
        var channelSnapshot = channels.Select(channel => channel.Clone()).ToArray();
        Assignments = new ObservableCollection<TextureMapAssignmentItem>(textures.Select(texture => new TextureMapAssignmentItem(texture, channelSnapshot)));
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
    private readonly IReadOnlyDictionary<string, TextureMapType> channelMap;

    public TextureMapAssignmentItem(ImportedTextureViewModel texture, IReadOnlyList<TextureChannelDefinition> channels)
    {
        Texture = texture;
        ChannelNames = channels.Select(channel => channel.Name).ToArray();
        channelMap = channels.ToDictionary(channel => channel.Name, channel => channel.MapType, StringComparer.Ordinal);
        var filenameChannels = channels.Select(channel => new KeyValuePair<string, TextureMapType>(channel.Name, channel.MapType));
        SelectedChannelName = TextureMapNameParser.TryParse(Path.GetFileName(texture.SourcePath), filenameChannels, out _, out var detectedType)
            ? channels.First(channel => channel.MapType == detectedType).Name
            : channels.FirstOrDefault(channel => channel.MapType == TextureMapType.BaseColor)?.Name ?? channels[0].Name;
    }

    public ImportedTextureViewModel Texture { get; }

    public string DisplayName => Texture.DisplayName;

    public string SourcePath => Texture.SourcePath;

    public IReadOnlyList<string> ChannelNames { get; }

    public string SelectedChannelName { get; set; }

    public TextureMapType SelectedMapType => channelMap[SelectedChannelName];
}
