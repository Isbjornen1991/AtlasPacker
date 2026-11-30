namespace AtlasCore.Tests;

[TestClass]
public sealed class AtlasGridTests
{
    [TestMethod]
    public void Constructor_CalculatesFourPixelSlotsForFourByFourGrid()
    {
        var grid = new AtlasGrid(4, 4, 256, 256);

        Assert.AreEqual(16, grid.SlotCount);
        Assert.AreEqual(64, grid.SlotWidth);
        Assert.AreEqual(64, grid.SlotHeight);
    }

    [TestMethod]
    public void TryPlace_AssignsAssetsToFirstAvailableUnlockedSlot()
    {
        var grid = new AtlasGrid(2, 2, 256, 256);
        grid.SetSlotLocked(0, true);

        Assert.IsTrue(grid.TryPlace("base", out var slotIndex));
        Assert.AreEqual(1, slotIndex);
        Assert.AreEqual("base", grid.Slots[1].AssetId);
    }

    [TestMethod]
    public void TryPlace_ReturnsFalseWhenGridIsFull()
    {
        var grid = new AtlasGrid(1, 2, 256, 256);

        Assert.IsTrue(grid.TryPlace("first", out _));
        Assert.IsTrue(grid.TryPlace("second", out _));

        Assert.IsFalse(grid.TryPlace("overflow", out var slotIndex));
        Assert.AreEqual(-1, slotIndex);
    }

    [TestMethod]
    public void SlotTransform_RejectsOutOfRangeValues()
    {
        var slot = new AtlasSlot(0);

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => slot.OffsetX = 1.1);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => slot.OffsetY = double.NaN);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => slot.Scale = 0);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => slot.Scale = 4.1);
    }

    [TestMethod]
    public void TryPlaceMany_FillsAvailableSlotsAndReportsExistingOrOverflowAssets()
    {
        var grid = new AtlasGrid(2, 1, 256, 256);
        grid.SetSlotLocked(1, true);

        var placedSlots = grid.TryPlaceMany(["first", "second", "third"], out var unplaced);

        CollectionAssert.AreEqual(new[] { 0 }, placedSlots.ToArray());
        CollectionAssert.AreEqual(new[] { "second", "third" }, unplaced.ToArray());
        Assert.AreEqual("first", grid.Slots[0].AssetId);
        Assert.IsNull(grid.Slots[1].AssetId);
    }

    [TestMethod]
    public void TryPlaceMany_DoesNotDuplicateAlreadyPlacedAssets()
    {
        var grid = new AtlasGrid(2, 1, 256, 256);
        Assert.IsTrue(grid.TryPlace("already", 0));

        var placedSlots = grid.TryPlaceMany(["already", "new"], out var unplaced);

        CollectionAssert.AreEqual(new[] { 1 }, placedSlots.ToArray());
        CollectionAssert.AreEqual(new[] { "already" }, unplaced.ToArray());
    }

    [TestMethod]
    public void TryReplace_ReplacesUnlockedSlotAndReturnsPreviousAsset()
    {
        var grid = new AtlasGrid(1, 1, 256, 256);
        Assert.IsTrue(grid.TryPlace("old", 0));

        Assert.IsTrue(grid.TryReplace("new", 0, out var replacedAssetId));

        Assert.AreEqual("old", replacedAssetId);
        Assert.AreEqual("new", grid.Slots[0].AssetId);
    }

    [TestMethod]
    public void TryReplace_RejectsLockedOrInvalidSlot()
    {
        var grid = new AtlasGrid(1, 1, 256, 256);
        Assert.IsTrue(grid.TryPlace("protected", 0));
        grid.SetSlotLocked(0, true);

        Assert.IsFalse(grid.TryReplace("replacement", 0, out var replacedAssetId));
        Assert.AreEqual("protected", grid.Slots[0].AssetId);
        Assert.IsNull(replacedAssetId);
        Assert.IsFalse(grid.TryReplace("replacement", 1, out _));
    }

    [TestMethod]
    public void TryMove_SwapsOccupiedSlotsWhenNeitherIsLocked()
    {
        var grid = new AtlasGrid(2, 1, 256, 256);
        grid.TryPlace("left", 0);
        grid.TryPlace("right", 1);

        Assert.IsTrue(grid.TryMove(0, 1));
        Assert.AreEqual("right", grid.Slots[0].AssetId);
        Assert.AreEqual("left", grid.Slots[1].AssetId);
    }

    [TestMethod]
    public void TryMove_CannotMoveFromLockedSlot()
    {
        var grid = new AtlasGrid(2, 1, 256, 256);
        grid.TryPlace("locked", 0);
        grid.SetSlotLocked(0, true);

        Assert.IsFalse(grid.TryMove(0, 1));
        Assert.AreEqual("locked", grid.Slots[0].AssetId);
        Assert.IsNull(grid.Slots[1].AssetId);
    }

    [TestMethod]
    public void TryMove_CannotMoveIntoLockedSlot()
    {
        var grid = new AtlasGrid(2, 1, 256, 256);
        grid.TryPlace("moving", 0);
        grid.SetSlotLocked(1, true);

        Assert.IsFalse(grid.TryMove(0, 1));
        Assert.AreEqual("moving", grid.Slots[0].AssetId);
    }

    [TestMethod]
    public void TryMove_MoveToEmptySlotLeavesSourceEmpty()
    {
        var grid = new AtlasGrid(2, 1, 256, 256);
        grid.TryPlace("moving", 0);

        Assert.IsTrue(grid.TryMove(0, 1));
        Assert.IsNull(grid.Slots[0].AssetId);
        Assert.AreEqual("moving", grid.Slots[1].AssetId);
    }

    [TestMethod]
    public void TryPlace_RejectsLockedAndOccupiedSlots()
    {
        var grid = new AtlasGrid(2, 1, 256, 256);
        Assert.IsTrue(grid.TryPlace("first", 0));
        grid.SetSlotLocked(1, true);

        Assert.IsFalse(grid.TryPlace("second", 0));
        Assert.IsFalse(grid.TryPlace("third", 1));
    }

    [TestMethod]
    public void Remove_CannotRemoveAssetFromLockedSlot()
    {
        var grid = new AtlasGrid(1, 1, 256, 256);
        grid.TryPlace("protected", 0);
        grid.SetSlotLocked(0, true);

        Assert.IsFalse(grid.Remove("protected"));
        Assert.AreEqual("protected", grid.Slots[0].AssetId);
    }
}
