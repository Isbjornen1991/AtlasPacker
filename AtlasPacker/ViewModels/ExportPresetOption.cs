using AtlasCore;

namespace AtlasPacker.ViewModels;

public sealed record ExportPresetOption(string Name, ExportTemplate? Template, CustomExportPreset? CustomDefinition = null)
{
    public IReadOnlyList<ExportTemplate> Templates => CustomDefinition is not null
        ? CustomDefinition.Textures.Select(texture => texture.ToTemplate(Name)).ToArray()
        : Template is null ? [] : [Template];

    public override string ToString() => Name;
}
