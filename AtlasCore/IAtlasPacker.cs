namespace AtlasCore;

public interface IAtlasPacker
{
    bool TryPlace(string assetId, out int slotIndex);

    bool TryPlace(string assetId, int slotIndex);

    bool TryMove(int sourceIndex, int targetIndex);

    void SetSlotLocked(int slotIndex, bool isLocked);

    int SlotCount { get; }
}
