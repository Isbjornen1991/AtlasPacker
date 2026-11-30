namespace AtlasCore;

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

    public bool IsOccupied => AssetId is not null;

    private static double ValidateOffset(double value, string parameterName)
    {
        if (!double.IsFinite(value) || value is < -1.0 or > 1.0)
        {
            throw new ArgumentOutOfRangeException(parameterName, "Slot image offset must be between -1.0 and 1.0 slot widths/heights.");
        }

        return value;
    }
}
