namespace AtlasCore;

public enum SlotBackgroundMode
{
    Global,
    None,
    Custom
}

public sealed class AtlasSlot
{
    public AtlasSlot(int index)
    {
        if (index < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        Index = index;
    }

    public int Index { get; }

    private double offsetX;
    private double offsetY;
    private double scale = 1.0;
    private int padding;
    private List<AlphaMaskLayer> maskLayers = [];
    private SlotBackgroundMode backgroundMode = SlotBackgroundMode.Global;
    private string? customBackgroundPath;

    public string? AssetId { get; internal set; }

    public bool IsLocked { get; internal set; }

    public double OffsetX
    {
        get => offsetX;
        set => offsetX = ValidateOffset(value, nameof(value));
    }

    public double OffsetY
    {
        get => offsetY;
        set => offsetY = ValidateOffset(value, nameof(value));
    }

    public double Scale
    {
        get => scale;
        set
        {
            if (!double.IsFinite(value) || value is < 0.1 or > 4.0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Slot image scale must be between 0.1 and 4.0.");
            }

            scale = value;
        }
    }

    public int Padding
    {
        get => padding;
        set => padding = ValidatePadding(value, nameof(value));
    }

    public List<AlphaMaskLayer> MaskLayers => maskLayers;

    public SlotBackgroundMode BackgroundMode
    {
        get => backgroundMode;
        set
        {
            if (!Enum.IsDefined(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            backgroundMode = value;
        }
    }

    public string? CustomBackgroundPath
    {
        get => customBackgroundPath;
        set => customBackgroundPath = string.IsNullOrWhiteSpace(value) ? null : value;
    }

    public bool IsOccupied => AssetId is not null;

    internal void SwapMaskLayers(AtlasSlot other)
    {
        (maskLayers, other.maskLayers) = (other.maskLayers, maskLayers);
    }

    private static int ValidatePadding(int value, string parameterName)
    {
        if (value is < 0 or > 256)
        {
            throw new ArgumentOutOfRangeException(parameterName, "Slot padding must be between 0 and 256 pixels.");
        }

        return value;
    }

    private static double ValidateOffset(double value, string parameterName)
    {
        if (!double.IsFinite(value) || value is < -0.25 or > 0.25)
        {
            throw new ArgumentOutOfRangeException(parameterName, "Slot image offset must be between -25% and 25% of the slot size.");
        }

        return value;
    }
}
