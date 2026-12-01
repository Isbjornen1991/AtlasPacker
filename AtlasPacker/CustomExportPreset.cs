using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace AtlasPacker;

public sealed class CustomExportPreset : INotifyPropertyChanged
{
    private string name = "New preset";

    public CustomExportPreset()
    {
    }

    public CustomExportPreset(string name, IEnumerable<CustomExportTexture> textures)
    {
        Name = name;
        foreach (var texture in textures)
        {
            Textures.Add(texture);
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Name
    {
        get => name;
        set
        {
            var next = value ?? string.Empty;
            if (name == next)
            {
                return;
            }

            name = next;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
        }
    }

    public ObservableCollection<CustomExportTexture> Textures { get; set; } = [];

    public CustomExportPreset Clone() => new(Name, Textures.Select(texture => texture.Clone()));

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
