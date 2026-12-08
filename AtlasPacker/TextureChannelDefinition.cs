using System.ComponentModel;
using System.Runtime.CompilerServices;
using AtlasCore;

namespace AtlasPacker;

public enum TextureChannelFormat
{
    Srgb8,
    L8,
    Rgb8,
    L16,
    Rgb16,
    L16F,
    Rgb16F,
    L32F,
    Rgb32F
}

public enum TextureChannelFallback
{
    Black,
    MidGray,
    White,
    NeutralNormal
}

public sealed class TextureChannelDefinition : INotifyPropertyChanged
{
    private string name;
    private TextureChannelFormat format;
    private TextureChannelFallback fallback;

    public TextureChannelDefinition(string id, string name, TextureChannelFormat format, TextureChannelFallback fallback = TextureChannelFallback.MidGray)
    {
        Id = id;
        this.name = name;
        this.format = format;
        this.fallback = fallback;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Id { get; }

    public TextureMapType MapType => new(Id);

    public string Name
    {
        get => name;
        set => SetField(ref name, value);
    }

    public TextureChannelFormat Format
    {
        get => format;
        set => SetField(ref format, value);
    }

    public TextureChannelFallback Fallback
    {
        get => fallback;
        set => SetField(ref fallback, value);
    }

    public string FallbackLabel => Fallback switch
    {
        TextureChannelFallback.Black => "Black (0)",
        TextureChannelFallback.MidGray => "Mid gray (0.5)",
        TextureChannelFallback.White => "White (1)",
        TextureChannelFallback.NeutralNormal => "Neutral normal (0.5, 0.5, 1)",
        _ => throw new ArgumentOutOfRangeException()
    };

    public string FormatLabel => Format switch
    {
        TextureChannelFormat.Srgb8 => "sRGB8",
        TextureChannelFormat.L8 => "L8",
        TextureChannelFormat.Rgb8 => "RGB8",
        TextureChannelFormat.L16 => "L16",
        TextureChannelFormat.Rgb16 => "RGB16",
        TextureChannelFormat.L16F => "L16F",
        TextureChannelFormat.Rgb16F => "RGB16F",
        TextureChannelFormat.L32F => "L32F",
        TextureChannelFormat.Rgb32F => "RGB32F",
        _ => throw new ArgumentOutOfRangeException()
    };

    public TextureChannelDefinition Clone() => new(Id, Name, Format, Fallback);

    public static bool IsRgbFormat(TextureChannelFormat format) => format is
        TextureChannelFormat.Srgb8 or TextureChannelFormat.Rgb8 or TextureChannelFormat.Rgb16
        or TextureChannelFormat.Rgb16F or TextureChannelFormat.Rgb32F;

    public static bool IsScalarFormat(TextureChannelFormat format) => format is
        TextureChannelFormat.L8 or TextureChannelFormat.L16 or TextureChannelFormat.L16F or TextureChannelFormat.L32F;

    public static IReadOnlyList<TextureChannelDefinition> CreateDefaults() =>
    [
        new(nameof(TextureMapType.BaseColor), "Base Color", TextureChannelFormat.Srgb8, TextureChannelFallback.MidGray),
        new(nameof(TextureMapType.Normal), "Normal", TextureChannelFormat.Rgb8, TextureChannelFallback.NeutralNormal),
        new(nameof(TextureMapType.Roughness), "Roughness", TextureChannelFormat.L8, TextureChannelFallback.White),
        new(nameof(TextureMapType.Metallic), "Metallic", TextureChannelFormat.L8, TextureChannelFallback.Black),
        new(nameof(TextureMapType.AmbientOcclusion), "Ambient Occlusion", TextureChannelFormat.L8, TextureChannelFallback.White),
        new(nameof(TextureMapType.Alpha), "Alpha", TextureChannelFormat.L8, TextureChannelFallback.Black),
        new(nameof(TextureMapType.Emissive), "Emissive", TextureChannelFormat.Srgb8, TextureChannelFallback.Black),
        new(nameof(TextureMapType.Height), "Height", TextureChannelFormat.L16, TextureChannelFallback.MidGray),
        new(nameof(TextureMapType.Opacity), "Opacity", TextureChannelFormat.L8, TextureChannelFallback.White)
    ];

    public static IReadOnlyList<TextureChannelFormat> AvailableFormats => Enum.GetValues<TextureChannelFormat>();

    public static IReadOnlyList<TextureChannelFallback> AvailableFallbacks => Enum.GetValues<TextureChannelFallback>();

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        if (propertyName == nameof(Format))
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(FormatLabel)));
        }
        else if (propertyName == nameof(Fallback))
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(FallbackLabel)));
        }
    }
}
