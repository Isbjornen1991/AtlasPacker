namespace AtlasPacker;

public sealed class CustomExportTextureProjectData
{
    public string Suffix { get; set; } = string.Empty;

    public CustomExportOutputType OutputType { get; set; }

    public string RgbMap { get; set; } = string.Empty;

    public string RedMap { get; set; } = string.Empty;

    public string GreenMap { get; set; } = string.Empty;

    public string BlueMap { get; set; } = string.Empty;

    public string AlphaMap { get; set; } = string.Empty;
}

public sealed class CustomExportPresetProjectData
{
    public string Name { get; set; } = string.Empty;

    public List<CustomExportTextureProjectData> Textures { get; set; } = [];

    public CustomExportPreset ToPreset() => new(Name, Textures.Select(texture => new CustomExportTexture
    {
        Suffix = texture.Suffix,
        OutputType = texture.OutputType,
        RgbMap = texture.RgbMap,
        RedMap = texture.RedMap,
        GreenMap = texture.GreenMap,
        BlueMap = texture.BlueMap,
        AlphaMap = texture.AlphaMap
    }));

    public static CustomExportPresetProjectData FromPreset(CustomExportPreset preset) => new()
    {
        Name = preset.Name,
        Textures = preset.Textures.Select(texture => new CustomExportTextureProjectData
        {
            Suffix = texture.Suffix,
            OutputType = texture.OutputType,
            RgbMap = texture.RgbMap,
            RedMap = texture.RedMap,
            GreenMap = texture.GreenMap,
            BlueMap = texture.BlueMap,
            AlphaMap = texture.AlphaMap
        }).ToList()
    };
}
