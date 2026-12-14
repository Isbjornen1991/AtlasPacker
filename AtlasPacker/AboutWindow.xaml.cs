using System.Reflection;
using System.Windows;

namespace AtlasPacker;

public partial class AboutWindow : Window
{
    public AboutWindow()
    {
        InitializeComponent();
        var version = Assembly.GetEntryAssembly()?.GetName().Version;
        VersionText.Text = version is null ? "Version unavailable" : $"Version {version.ToString(3)}";
    }
}
