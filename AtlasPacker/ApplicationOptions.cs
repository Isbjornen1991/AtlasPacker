using System.IO;
using System.Text.Json;

namespace AtlasPacker;

public sealed class ApplicationOptions
{
    public int MaximumUndoSteps { get; set; } = 100;
}

public static class ApplicationOptionsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AtlasPacker",
        "Options.json");

    public static ApplicationOptions Load()
    {
        if (!File.Exists(FilePath))
        {
            return new ApplicationOptions();
        }

        var options = JsonSerializer.Deserialize<ApplicationOptions>(File.ReadAllText(FilePath))
            ?? throw new InvalidDataException("The application options file is invalid.");
        Validate(options);
        return options;
    }

    public static void Save(ApplicationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        Validate(options);
        var directory = Path.GetDirectoryName(FilePath)!;
        Directory.CreateDirectory(directory);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(options, JsonOptions));
    }

    private static void Validate(ApplicationOptions options)
    {
        if (options.MaximumUndoSteps is < 1 or > 500)
        {
            throw new InvalidDataException("Maximum undo steps must be between 1 and 500.");
        }
    }
}
