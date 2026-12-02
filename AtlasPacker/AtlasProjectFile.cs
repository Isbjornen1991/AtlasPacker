namespace AtlasPacker;

public sealed class AtlasProjectFile
{
    public int Version { get; set; } = 1;

    public int AtlasWidth { get; set; }

    public int AtlasHeight { get; set; }

    public bool IsResolutionLocked { get; set; } = true;

    public int HorizontalSlots { get; set; }

    public int VerticalSlots { get; set; }

    public double GlobalScalePercent { get; set; } = 100;

    public int GlobalSlotPadding { get; set; } = -1;

    public int GlobalInnerPadding { get; set; }

    public int GlobalOuterPadding { get; set; }

    public int AtlasOuterPadding { get; set; }

    public string EnginePreset { get; set; } = "Custom";

    public string ChannelMode { get; set; } = "Multiple channels";

    public string ExportPresetName { get; set; } = "Separate map atlases";

    public CustomExportPresetProjectData? CustomExportPreset { get; set; }

    public List<AtlasProjectAssetGroup> AssetGroups { get; set; } = [];

    public List<AtlasProjectSlot> Slots { get; set; } = [];
}

public sealed class AtlasProjectAssetGroup
{
    public string Id { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public bool IsAutomaticGroup { get; set; }

    public List<AtlasProjectTexture> Textures { get; set; } = [];
}

public sealed class AtlasProjectTexture
{
    public string SourcePath { get; set; } = string.Empty;

    public int MapType { get; set; }
}

public sealed class AtlasProjectSlot
{
    public int Index { get; set; }

    public string? AssetId { get; set; }

    public bool IsLocked { get; set; }

    public double OffsetX { get; set; }

    public double OffsetY { get; set; }

    public double Scale { get; set; } = 1;

    public int Padding { get; set; } = -1;

    public int InnerPadding { get; set; }

    public int OuterPadding { get; set; }
}
