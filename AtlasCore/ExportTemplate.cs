namespace AtlasCore;

public enum TextureMapType
{
    BaseColor,
    Normal,
    Roughness,
    Metallic,
    AmbientOcclusion,
    Alpha,
    PaintedMask
}

public enum PackedChannel
{
    Red,
    Green,
    Blue,
    Alpha
}

public sealed class ExportTemplate
{
    private readonly IReadOnlyDictionary<PackedChannel, TextureMapType> channelMap;

    public ExportTemplate(
        string name,
        string fileSuffix,
        TextureMapType? red,
        TextureMapType? green,
        TextureMapType? blue,
        TextureMapType? alpha = null,
        TextureMapType? rgbMap = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Template name cannot be empty.", nameof(name));
        }

        if (string.IsNullOrWhiteSpace(fileSuffix))
        {
            throw new ArgumentException("File suffix cannot be empty.", nameof(fileSuffix));
        }

        Name = name;
        FileSuffix = fileSuffix;
        RgbMap = rgbMap;

        var map = new Dictionary<PackedChannel, TextureMapType>();
        AddChannel(map, PackedChannel.Red, red);
        AddChannel(map, PackedChannel.Green, green);
        AddChannel(map, PackedChannel.Blue, blue);
        AddChannel(map, PackedChannel.Alpha, alpha);
        channelMap = map;
    }

    public string Name { get; }

    public string FileSuffix { get; }

    public TextureMapType? RgbMap { get; }

    public IReadOnlyDictionary<PackedChannel, TextureMapType> ChannelMap => channelMap;

    public IEnumerable<TextureMapType> SourceMapTypes => RgbMap is TextureMapType rgbMap
        ? channelMap.Values.Append(rgbMap)
        : channelMap.Values;

    public string CreateFileName(string assetName)
    {
        if (string.IsNullOrWhiteSpace(assetName))
        {
            throw new ArgumentException("Asset name cannot be empty.", nameof(assetName));
        }

        return $"{assetName}{FileSuffix}.png";
    }

    public static ExportTemplate UnityOrm => new(
        "Unity ORM",
        "_ORM",
        TextureMapType.AmbientOcclusion,
        TextureMapType.Roughness,
        TextureMapType.Metallic);

    public static ExportTemplate UnrealOrm => new(
        "Unreal ORM",
        "_ORM",
        TextureMapType.AmbientOcclusion,
        TextureMapType.Roughness,
        TextureMapType.Metallic);

    public static ExportTemplate UnityBaseColor => new(
        "Unity Base Color",
        "_BaseColor",
        TextureMapType.BaseColor,
        TextureMapType.BaseColor,
        TextureMapType.BaseColor,
        TextureMapType.Alpha);

    private static void AddChannel(
        IDictionary<PackedChannel, TextureMapType> map,
        PackedChannel target,
        TextureMapType? source)
    {
        if (source.HasValue)
        {
            map[target] = source.Value;
        }
    }
}
