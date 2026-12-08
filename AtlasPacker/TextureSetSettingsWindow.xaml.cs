using System.Collections.ObjectModel;
using System.Windows;

namespace AtlasPacker;

public partial class TextureSetSettingsWindow : Window
{
    private static readonly IReadOnlyList<ChannelChoice<TextureChannelFormat>> formatOptions =
    [
        new("sRGB8", TextureChannelFormat.Srgb8),
        new("L8", TextureChannelFormat.L8),
        new("RGB8", TextureChannelFormat.Rgb8),
        new("L16", TextureChannelFormat.L16),
        new("RGB16", TextureChannelFormat.Rgb16),
        new("L16F", TextureChannelFormat.L16F),
        new("RGB16F", TextureChannelFormat.Rgb16F),
        new("L32F", TextureChannelFormat.L32F),
        new("RGB32F", TextureChannelFormat.Rgb32F)
    ];

    private static readonly IReadOnlyList<ChannelChoice<TextureChannelFallback>> fallbackOptions =
    [
        new("Black (0)", TextureChannelFallback.Black),
        new("Mid gray (0.5)", TextureChannelFallback.MidGray),
        new("White (1)", TextureChannelFallback.White),
        new("Neutral normal (0.5, 0.5, 1)", TextureChannelFallback.NeutralNormal)
    ];

    public TextureSetSettingsWindow(IEnumerable<TextureChannelDefinition> channels)
    {
        InitializeComponent();
        Channels = new ObservableCollection<TextureChannelDefinition>(channels.Select(channel => channel.Clone()));
        DataContext = this;
    }

    public ObservableCollection<TextureChannelDefinition> Channels { get; }

    public TextureChannelDefinition? SelectedChannel { get; set; }

    public IReadOnlyList<ChannelChoice<TextureChannelFormat>> FormatOptions => formatOptions;

    public IReadOnlyList<ChannelChoice<TextureChannelFallback>> FallbackOptions => fallbackOptions;

    private void AddChannel_Click(object sender, RoutedEventArgs e)
    {
        var name = NewChannelNameTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            MessageBox.Show(this, "Enter a channel name first.", "Channel name required", MessageBoxButton.OK, MessageBoxImage.Information);
            NewChannelNameTextBox.Focus();
            return;
        }

        if (Channels.Any(channel => string.Equals(channel.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            MessageBox.Show(this, "A channel with that name already exists.", "Duplicate channel", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var channel = new TextureChannelDefinition($"custom:{Guid.NewGuid():N}", name, TextureChannelFormat.L8, TextureChannelFallback.MidGray);
        Channels.Add(channel);
        SelectedChannel = channel;
        NewChannelNameTextBox.Clear();
    }

    private void RemoveChannel_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: TextureChannelDefinition channel })
        {
            Channels.Remove(channel);
        }
    }

    private void Apply_Click(object sender, RoutedEventArgs e)
    {
        if (Channels.Count == 0 || Channels.Any(channel => string.IsNullOrWhiteSpace(channel.Name))
            || Channels.Select(channel => channel.Name.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != Channels.Count)
        {
            MessageBox.Show(this, "Keep at least one channel and give every channel a unique, non-empty name.", "Invalid texture channels", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    public sealed record ChannelChoice<T>(string Name, T Value);
}
