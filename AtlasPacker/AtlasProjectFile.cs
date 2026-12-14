using AtlasCore;

namespace AtlasPacker;

public sealed class AtlasProjectFile
{
    public int Version { get; set; } = 2;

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

    public string? GlobalBackgroundPath { get; set; }

    public CustomExportPresetProjectData? CustomExportPreset { get; set; }

    public List<AtlasProjectChannel> TextureChannels { get; set; } = [];

    public List<AtlasProjectAssetGroup> AssetGroups { get; set; } = [];

    public List<AtlasProjectSlot> Slots { get; set; } = [];
}

public sealed class AtlasProjectChannel
{
    public string Id { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public TextureChannelFormat Format { get; set; }

    public TextureChannelFallback Fallback { get; set; }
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

    public int MapType { get; set; } = -1;

    public string MapName { get; set; } = string.Empty;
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

    public SlotBackgroundMode BackgroundMode { get; set; } = SlotBackgroundMode.Global;

    public string? CustomBackgroundPath { get; set; }

    public List<AtlasProjectMaskLayer> MaskLayers { get; set; } = [];
}

public sealed class AtlasProjectMaskLayer
{
    public string Name { get; set; } = string.Empty;

    public bool IsEnabled { get; set; } = true;

    public List<AtlasProjectMaskStroke> Strokes { get; set; } = [];
}

public sealed class AtlasProjectMaskStroke
{
    public int Mode { get; set; }

    public int BrushSize { get; set; }

    public int BrushShape { get; set; }

    public byte Opacity { get; set; }

    public List<AtlasProjectMaskPoint> Points { get; set; } = [];
}

public sealed class AtlasProjectMaskPoint
{
    public int X { get; set; }

    public int Y { get; set; }
}
