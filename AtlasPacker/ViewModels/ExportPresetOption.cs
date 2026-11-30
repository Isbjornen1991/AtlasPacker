using AtlasCore;

namespace AtlasPacker.ViewModels;

public sealed record ExportPresetOption(string Name, ExportTemplate? Template)
{
    public override string ToString() => Name;
}
