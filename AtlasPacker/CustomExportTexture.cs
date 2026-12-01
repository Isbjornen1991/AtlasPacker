using AtlasCore;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace AtlasPacker;

public enum CustomExportOutputType
{
    SeparateChannels,
    RgbAndAlpha
}

public sealed class CustomExportTexture : INotifyPropertyChanged
{
    private string suffix = "_Packed";
    private CustomExportOutputType outputType;
    private string rgbMap = string.Empty;
    private string redMap = string.Empty;
    private string greenMap = string.Empty;
    private string blueMap = string.Empty;
    private string alphaMap = string.Empty;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Suffix
    {
        get => suffix;
        set => SetField(ref suffix, value);
    }

    public CustomExportOutputType OutputType
    {
        get => outputType;
        set
        {
            if (outputType == value)
            {
                return;
            }

            outputType = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(OutputType)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsRgbAndAlpha)));
        }
    }

    public bool IsRgbAndAlpha => OutputType == CustomExportOutputType.RgbAndAlpha;

    public string RgbMap
    {
        get => rgbMap;
        set => SetField(ref rgbMap, value);
    }

    public string RedMap
    {
        get => redMap;
        set => SetField(ref redMap, value);
    }

    public string GreenMap
    {
        get => greenMap;
        set => SetField(ref greenMap, value);
    }

    public string BlueMap
    {
        get => blueMap;
        set => SetField(ref blueMap, value);
    }

    public string AlphaMap
    {
        get => alphaMap;
        set => SetField(ref alphaMap, value);
    }

    public CustomExportTexture Clone() => new()
    {
        Suffix = Suffix,
        OutputType = OutputType,
        RgbMap = RgbMap,
        RedMap = RedMap,
        GreenMap = GreenMap,
        BlueMap = BlueMap,
        AlphaMap = AlphaMap
    };

    public ExportTemplate ToTemplate(string presetName)
    {
        return OutputType == CustomExportOutputType.RgbAndAlpha
            ? new ExportTemplate($"{presetName} {Suffix}", Suffix, null, null, null, ParseMap(AlphaMap), ParseMap(RgbMap))
            : new ExportTemplate(
                $"{presetName} {Suffix}",
                Suffix,
                ParseMap(RedMap),
                ParseMap(GreenMap),
                ParseMap(BlueMap),
                ParseMap(AlphaMap));
    }

    private static TextureMapType? ParseMap(string value) =>
        Enum.TryParse<TextureMapType>(value, out var mapType) ? mapType : null;

    private void SetField(ref string field, string? value, [CallerMemberName] string? propertyName = null)
    {
        value ??= string.Empty;
        if (field == value)
        {
            return;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
