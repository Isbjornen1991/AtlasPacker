using AtlasCore;

namespace AtlasCore.Tests;

[TestClass]
public sealed class AtlasGridMaskLayerTests
{
    [TestMethod]
    public void TryMove_MovesMaskLayersWithTheirTextureSet()
    {
        var grid = new AtlasGrid(2, 1, 8, 4);
        Assert.IsTrue(grid.TryPlace("asset", 0));
        var layer = new AlphaMaskLayer("Mask", 4, 4);
        grid.Slots[0].MaskLayers.Add(layer);

        Assert.IsTrue(grid.TryMove(0, 1));

        Assert.AreSame(layer, grid.Slots[1].MaskLayers.Single());
        Assert.AreEqual(0, grid.Slots[0].MaskLayers.Count);
    }

    [TestMethod]
    public void TryReplace_ClearsMaskLayersWhenReplacingTextureSet()
    {
        var grid = new AtlasGrid(1, 1, 4, 4);
        Assert.IsTrue(grid.TryPlace("first", 0));
        grid.Slots[0].MaskLayers.Add(new AlphaMaskLayer("Mask", 4, 4));

        Assert.IsTrue(grid.TryReplace("second", 0, out var replaced));

        Assert.AreEqual("first", replaced);
        Assert.AreEqual(0, grid.Slots[0].MaskLayers.Count);
    }
}
