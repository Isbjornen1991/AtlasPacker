namespace AtlasCore;

public sealed class AtlasGrid : IAtlasPacker
{
    private readonly AtlasSlot[] slots;

    public AtlasGrid(int horizontalSlots, int verticalSlots, int atlasWidth, int atlasHeight)
    {
        if (horizontalSlots <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(horizontalSlots));
        }

        if (verticalSlots <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(verticalSlots));
        }

        if (atlasWidth <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(atlasWidth));
        }

        if (atlasHeight <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(atlasHeight));
        }

        HorizontalSlots = horizontalSlots;
        VerticalSlots = verticalSlots;
        AtlasWidth = atlasWidth;
        AtlasHeight = atlasHeight;

        slots = Enumerable.Range(0, horizontalSlots * verticalSlots)
            .Select(index => new AtlasSlot(index))
            .ToArray();
    }

    public int HorizontalSlots { get; }

    public int VerticalSlots { get; }

    public int AtlasWidth { get; }

    public int AtlasHeight { get; }

    public int SlotCount => slots.Length;

    public int SlotWidth => AtlasWidth / HorizontalSlots;

    public int SlotHeight => AtlasHeight / VerticalSlots;

    public IReadOnlyList<AtlasSlot> Slots => slots;

    public bool TryPlace(string assetId, out int slotIndex)
    {
        if (string.IsNullOrWhiteSpace(assetId))
        {
            throw new ArgumentException("Asset ID cannot be empty.", nameof(assetId));
        }

        for (var index = 0; index < slots.Length; index++)
        {
            if (!slots[index].IsOccupied && !slots[index].IsLocked)
            {
                slots[index].AssetId = assetId;
                slotIndex = index;
                return true;
            }
        }

        slotIndex = -1;
        return false;
    }

    public IReadOnlyList<int> TryPlaceMany(IEnumerable<string> assetIds, out IReadOnlyList<string> unplacedAssetIds)
    {
        ArgumentNullException.ThrowIfNull(assetIds);

        var placedSlots = new List<int>();
        var unplaced = new List<string>();
        foreach (var assetId in assetIds)
        {
            if (string.IsNullOrWhiteSpace(assetId))
            {
                throw new ArgumentException("Asset IDs cannot be empty.", nameof(assetIds));
            }

            var existingSlot = slots.FirstOrDefault(slot => string.Equals(slot.AssetId, assetId, StringComparison.Ordinal));
            if (existingSlot is not null)
            {
                unplaced.Add(assetId);
                continue;
            }

            if (TryPlace(assetId, out var slotIndex))
            {
                placedSlots.Add(slotIndex);
            }
            else
            {
                unplaced.Add(assetId);
            }
        }

        unplacedAssetIds = unplaced;
        return placedSlots;
    }

    public bool TryPlace(string assetId, int slotIndex)
    {
        if (string.IsNullOrWhiteSpace(assetId))
        {
            throw new ArgumentException("Asset ID cannot be empty.", nameof(assetId));
        }

        if (!IsValidSlotIndex(slotIndex))
        {
            return false;
        }

        var slot = slots[slotIndex];
        if (slot.IsLocked || slot.IsOccupied)
        {
            return false;
        }

        slot.AssetId = assetId;
        return true;
    }

    public bool TryReplace(string assetId, int slotIndex, out string? replacedAssetId)
    {
        if (string.IsNullOrWhiteSpace(assetId))
        {
            throw new ArgumentException("Asset ID cannot be empty.", nameof(assetId));
        }

        replacedAssetId = null;
        if (!IsValidSlotIndex(slotIndex) || slots[slotIndex].IsLocked)
        {
            return false;
        }

        var slot = slots[slotIndex];
        replacedAssetId = slot.AssetId;
        if (!string.Equals(replacedAssetId, assetId, StringComparison.Ordinal))
        {
            slot.MaskLayers.Clear();
        }

        slot.AssetId = assetId;
        return true;
    }

    public bool TryMove(int sourceIndex, int targetIndex)
    {
        if (!IsValidSlotIndex(sourceIndex) || !IsValidSlotIndex(targetIndex))
        {
            return false;
        }

        if (sourceIndex == targetIndex)
        {
            return true;
        }

        var source = slots[sourceIndex];
        var target = slots[targetIndex];

        if (!source.IsOccupied || source.IsLocked || target.IsLocked)
        {
            return false;
        }

        (source.AssetId, target.AssetId) = (target.AssetId, source.AssetId);
        source.SwapMaskLayers(target);
        return true;
    }

    public void SetSlotLocked(int slotIndex, bool isLocked)
    {
        if (!IsValidSlotIndex(slotIndex))
        {
            throw new ArgumentOutOfRangeException(nameof(slotIndex));
        }

        slots[slotIndex].IsLocked = isLocked;
    }

    public bool Remove(string assetId)
    {
        if (string.IsNullOrWhiteSpace(assetId))
        {
            return false;
        }

        for (var index = 0; index < slots.Length; index++)
        {
            var slot = slots[index];
            if (!slot.IsLocked && string.Equals(slot.AssetId, assetId, StringComparison.Ordinal))
            {
                slot.AssetId = null;
                slot.MaskLayers.Clear();
                return true;
            }
        }

        return false;
    }

    private bool IsValidSlotIndex(int slotIndex)
    {
        return slotIndex >= 0 && slotIndex < slots.Length;
    }
}
