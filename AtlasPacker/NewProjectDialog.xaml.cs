using System.Windows;
using System.Windows.Controls;

namespace AtlasPacker;

public partial class NewProjectDialog : Window
{
    private static readonly int[] Resolutions = [256, 512, 1024, 2048, 4096];
    private bool syncingResolution;

    public NewProjectDialog()
    {
        InitializeComponent();

        WidthComboBox.ItemsSource = Resolutions;
        HeightComboBox.ItemsSource = Resolutions;
        WidthComboBox.SelectedItem = 1024;
        HeightComboBox.SelectedItem = 1024;
        LockResolutionCheckBox.IsChecked = true;

        EngineComboBox.ItemsSource = new[] { "Unity", "Unreal", "Custom" };
        EngineComboBox.SelectedIndex = 2;

        ChannelModeComboBox.ItemsSource = new[] { "Multiple channels", "Single channel" };
        ChannelModeComboBox.SelectedIndex = 0;
    }

    public int AtlasWidth => (int)WidthComboBox.SelectedItem;

    public int AtlasHeight => (int)HeightComboBox.SelectedItem;

    public bool IsResolutionLocked => LockResolutionCheckBox.IsChecked == true;

    public int HorizontalSlots => int.Parse(ColumnsTextBox.Text);

    public int VerticalSlots => int.Parse(RowsTextBox.Text);

    public string Engine => (string)EngineComboBox.SelectedItem;

    public string ChannelMode => (string)ChannelModeComboBox.SelectedItem;

    private void ResolutionLock_Changed(object sender, RoutedEventArgs e)
    {
        HeightComboBox.IsEnabled = LockResolutionCheckBox.IsChecked != true;
        if (LockResolutionCheckBox.IsChecked == true && WidthComboBox.SelectedItem is int width)
        {
            HeightComboBox.SelectedItem = width;
        }
    }

    private void WidthComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!syncingResolution && LockResolutionCheckBox?.IsChecked == true && WidthComboBox.SelectedItem is int width)
        {
            syncingResolution = true;
            HeightComboBox.SelectedItem = width;
            syncingResolution = false;
        }
    }

    private void HeightComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!syncingResolution && LockResolutionCheckBox?.IsChecked == true && HeightComboBox.SelectedItem is int height)
        {
            syncingResolution = true;
            WidthComboBox.SelectedItem = height;
            syncingResolution = false;
        }
    }

    private void Create_Click(object sender, RoutedEventArgs e)
    {
        if (WidthComboBox.SelectedItem is not int width || HeightComboBox.SelectedItem is not int height
            || !int.TryParse(ColumnsTextBox.Text, out var columns) || !int.TryParse(RowsTextBox.Text, out var rows)
            || columns is < 1 or > 16 || rows is < 1 or > 16
            || width is < 256 or > 4096 || height is < 256 or > 4096
            || EngineComboBox.SelectedItem is null || ChannelModeComboBox.SelectedItem is null)
        {
            MessageBox.Show(this, "Choose a resolution and enter grid dimensions between 1 and 16.", "Invalid project settings", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
