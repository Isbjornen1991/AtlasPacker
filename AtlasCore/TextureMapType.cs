namespace AtlasCore;

public readonly record struct TextureMapType(string Name)
{
    public static readonly TextureMapType BaseColor = new(nameof(BaseColor));
    public static readonly TextureMapType Normal = new(nameof(Normal));
    public static readonly TextureMapType Roughness = new(nameof(Roughness));
    public static readonly TextureMapType Metallic = new(nameof(Metallic));
    public static readonly TextureMapType AmbientOcclusion = new(nameof(AmbientOcclusion));
    public static readonly TextureMapType Alpha = new(nameof(Alpha));
    public static readonly TextureMapType PaintedMask = new(nameof(PaintedMask));
    public static readonly TextureMapType Emissive = new(nameof(Emissive));
    public static readonly TextureMapType Height = new(nameof(Height));
    public static readonly TextureMapType Opacity = new(nameof(Opacity));

    public static IReadOnlyList<TextureMapType> BuiltInTypes { get; } =
    [
        BaseColor,
        Normal,
        Roughness,
        Metallic,
        AmbientOcclusion,
        Alpha,
        PaintedMask,
        Emissive,
        Height,
        Opacity
    ];

    public bool IsValid => !string.IsNullOrWhiteSpace(Name);

    public bool IsBuiltIn => BuiltInTypes.Contains(this);

    public override string ToString() => Name ?? string.Empty;

    public static bool TryFromLegacyValue(int value, out TextureMapType mapType)
    {
        if (value >= 0 && value < BuiltInTypes.Count)
        {
            mapType = BuiltInTypes[value];
            return true;
        }

        mapType = default;
        return false;
    }

    public static bool TryParse(string? value, out TextureMapType mapType)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            var builtIn = BuiltInTypes.FirstOrDefault(type => string.Equals(type.Name, value, StringComparison.OrdinalIgnoreCase));
            if (builtIn.IsValid)
            {
                mapType = builtIn;
                return true;
            }

            mapType = new TextureMapType(value.Trim());
            return true;
        }

        mapType = default;
        return false;
    }
}
