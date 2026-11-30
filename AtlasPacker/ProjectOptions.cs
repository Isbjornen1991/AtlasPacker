namespace AtlasPacker;

public static class EngineOptions
{
    public static IReadOnlyList<string> Values { get; } = ["Unity", "Unreal", "Custom"];
}

public static class ChannelModeOptions
{
    public static IReadOnlyList<string> Values { get; } = ["Multiple channels", "Single channel"];
}
