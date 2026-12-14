using System.Buffers.Binary;
using System.IO;
using System.Text.Json;
using AtlasCore;
using AtlasPacker.ViewModels;

namespace AtlasPacker.Tests;

[TestClass]
public sealed class ApplicationWorkflowTests
{
    [TestMethod]
    public void SaveAndLoadProject_RestoresTextureSlotMaskAndCustomPreset()
    {
        using var directory = new TemporaryDirectory();
        var imagePath = directory.FilePath("allianceflag_basecolor.bmp");
        var presetPath = directory.FilePath("presets.json");
        var projectPath = directory.FilePath("project.atlaspacker");
        WriteBmp(imagePath, 10, 20, 30);

        var viewModel = new MainWindowViewModel(presetPath);
        viewModel.StartNewProject(256, 256, 1, 1, "Custom", "Multiple channels");
        viewModel.ImportImages([imagePath]);
        var group = viewModel.ImportedAssets.Single();
        Assert.IsTrue(viewModel.PlaceAssetInSlot(group.Id, 0));
        viewModel.Slots[0].Scale = 1.25;
        viewModel.Slots[0].OffsetX = 0.1;

        var layer = CreateMaskLayer(1, 1);
        viewModel.SetSlotMaskLayers(0, [layer]);
        var preset = CreatePackedPreset();
        viewModel.SaveCustomExportPresets([preset]);
        viewModel.SelectedExportPreset = viewModel.ExportPresets.Single(option => option.Name == preset.Name);
        viewModel.SaveProject(projectPath);

        var loadedViewModel = new MainWindowViewModel(presetPath);
        loadedViewModel.LoadProject(projectPath);

        Assert.AreEqual(256, loadedViewModel.AtlasWidth);
        Assert.AreEqual(256, loadedViewModel.AtlasHeight);
        Assert.AreEqual(1, loadedViewModel.ImportedAssets.Count);
        Assert.AreEqual(TextureMapType.BaseColor, loadedViewModel.ImportedAssets[0].Maps.Keys.Single());
        Assert.AreEqual(imagePath, loadedViewModel.ImportedAssets[0].Maps[TextureMapType.BaseColor].SourcePath);
        Assert.IsTrue(loadedViewModel.Slots[0].IsOccupied);
        Assert.AreEqual(1.25, loadedViewModel.Slots[0].Scale, 0.0001);
        Assert.AreEqual(0.1, loadedViewModel.Slots[0].OffsetX, 0.0001);
        Assert.AreEqual("Painted decals", loadedViewModel.SelectedExportPreset.Name);
        Assert.AreEqual("PaintedMask", loadedViewModel.SelectedExportPreset.CustomDefinition!.Textures.Single().AlphaMap);
        Assert.IsTrue(loadedViewModel.TryGetMaskingData(0, out _, out var restoredLayers));
        Assert.AreEqual(MaskBrushShape.Square, restoredLayers.Single().Strokes.Single().BrushShape);
    }

    [TestMethod]
    public void SaveAndLoadProject_RestoresGlobalAndPerSlotBackgroundSettings()
    {
        using var directory = new TemporaryDirectory();
        var backgroundPath = directory.FilePath("ui-background.bmp");
        var projectPath = directory.FilePath("backgrounds.atlaspack");
        WriteBmp(backgroundPath, 20, 40, 60);

        var viewModel = new MainWindowViewModel(directory.FilePath("presets.json"));
        viewModel.StartNewProject(256, 256, 3, 1, "Custom", "Single channel");
        viewModel.SetGlobalBackground(backgroundPath);
        viewModel.SetSlotBackgroundMode(1, SlotBackgroundMode.None);
        viewModel.SetSlotCustomBackground(2, backgroundPath);
        viewModel.SaveProject(projectPath);

        var loadedViewModel = new MainWindowViewModel(directory.FilePath("presets.json"));
        loadedViewModel.LoadProject(projectPath);

        Assert.AreEqual(Path.GetFullPath(backgroundPath), loadedViewModel.GlobalBackgroundPath);
        Assert.AreEqual(SlotBackgroundMode.Global, loadedViewModel.Slots[0].BackgroundMode);
        Assert.AreEqual(SlotBackgroundMode.None, loadedViewModel.Slots[1].BackgroundMode);
        Assert.AreEqual(SlotBackgroundMode.Custom, loadedViewModel.Slots[2].BackgroundMode);
        Assert.AreEqual(Path.GetFullPath(backgroundPath), loadedViewModel.Slots[2].CustomBackgroundPath);
        Assert.IsNotNull(loadedViewModel.Slots[0].BackgroundPreview);
        Assert.IsNotNull(loadedViewModel.Slots[2].BackgroundPreview);
        Assert.IsNull(loadedViewModel.Slots[1].BackgroundPreview);
    }

    [TestMethod]
    public void LoadProject_WhenMalformed_DoesNotReplaceCurrentProject()
    {
        using var directory = new TemporaryDirectory();
        var imagePath = directory.FilePath("existing.bmp");
        var malformedPath = directory.FilePath("malformed.atlaspacker");
        WriteBmp(imagePath, 10, 20, 30);

        var viewModel = new MainWindowViewModel(directory.FilePath("presets.json"));
        viewModel.StartNewProject(256, 256, 1, 1, "Custom", "Multiple channels");
        viewModel.ImportImages([imagePath]);
        var groupId = viewModel.ImportedAssets.Single().Id;
        Assert.IsTrue(viewModel.PlaceAssetInSlot(groupId, 0));

        var malformedProject = new AtlasProjectFile
        {
            AtlasWidth = 128,
            AtlasHeight = 128,
            HorizontalSlots = 1,
            VerticalSlots = 1,
            Slots = [new AtlasProjectSlot { Index = 0 }]
        };
        File.WriteAllText(malformedPath, JsonSerializer.Serialize(malformedProject));

        Assert.ThrowsExactly<InvalidDataException>(() => viewModel.LoadProject(malformedPath));

        Assert.AreEqual(256, viewModel.AtlasWidth);
        Assert.AreEqual(1, viewModel.ImportedAssets.Count);
        Assert.IsTrue(viewModel.Slots[0].IsOccupied);
        Assert.AreEqual(groupId, viewModel.ImportedAssets.Single().Id);
    }

    [TestMethod]
    public void LoadProject_VersionOneRestoresLegacyMapIndexAndDefaultChannels()
    {
        using var directory = new TemporaryDirectory();
        var imagePath = directory.FilePath("legacy.bmp");
        var projectPath = directory.FilePath("legacy.atlaspack");
        WriteBmp(imagePath, 10, 20, 30);
        var legacyProject = new AtlasProjectFile
        {
            Version = 1,
            AtlasWidth = 256,
            AtlasHeight = 256,
            HorizontalSlots = 1,
            VerticalSlots = 1,
            AssetGroups =
            [
                new AtlasProjectAssetGroup
                {
                    Id = "legacy-group",
                    DisplayName = "Legacy",
                    Textures = [new AtlasProjectTexture { SourcePath = Path.GetFileName(imagePath), MapType = 0 }]
                }
            ],
            Slots = [new AtlasProjectSlot { Index = 0, AssetId = "legacy-group" }]
        };
        File.WriteAllText(projectPath, JsonSerializer.Serialize(legacyProject));

        var viewModel = new MainWindowViewModel(directory.FilePath("presets.json"));
        viewModel.LoadProject(projectPath);

        Assert.IsTrue(viewModel.ImportedAssets.Single().Maps.ContainsKey(TextureMapType.BaseColor));
        Assert.IsTrue(viewModel.TextureChannels.Any(channel => channel.MapType == TextureMapType.BaseColor));
        Assert.AreEqual("Legacy", viewModel.ImportedAssets.Single().DisplayName);
    }

    [TestMethod]
    public void SaveCustomExportPresets_RejectsColorChannelInGrayscaleOutput()
    {
        using var directory = new TemporaryDirectory();
        var presetPath = directory.FilePath("presets.json");
        var viewModel = new MainWindowViewModel(presetPath);
        var preset = new CustomExportPreset("Invalid grayscale output",
        [
            new CustomExportTexture
            {
                Suffix = "_Invalid",
                OutputType = CustomExportOutputType.SeparateChannels,
                RedMap = nameof(TextureMapType.BaseColor)
            }
        ]);

        var exception = Assert.ThrowsExactly<InvalidDataException>(() => viewModel.SaveCustomExportPresets([preset]));

        StringAssert.Contains(exception.Message, "grayscale");
        Assert.IsFalse(File.Exists(presetPath));
    }

    [TestMethod]
    public void SaveCustomExportPresets_AllowsScalarMapInSeparateChannelOutput()
    {
        using var directory = new TemporaryDirectory();
        var presetPath = directory.FilePath("presets.json");
        var viewModel = new MainWindowViewModel(presetPath);
        var preset = new CustomExportPreset("Valid scalar output",
        [
            new CustomExportTexture
            {
                Suffix = "_Scalar",
                OutputType = CustomExportOutputType.SeparateChannels,
                RedMap = nameof(TextureMapType.Roughness),
                AlphaMap = nameof(TextureMapType.PaintedMask)
            }
        ]);

        viewModel.SaveCustomExportPresets([preset]);

        var savedPreset = CustomExportPresetStore.Load(presetPath).Single();
        Assert.AreEqual(nameof(TextureMapType.Roughness), savedPreset.Textures.Single().RedMap);
        Assert.AreEqual(nameof(TextureMapType.PaintedMask), savedPreset.Textures.Single().AlphaMap);
    }

    [TestMethod]
    public void SaveCustomExportPresets_RejectsScalarChannelInRgbOutput()
    {
        using var directory = new TemporaryDirectory();
        var presetPath = directory.FilePath("presets.json");
        var viewModel = new MainWindowViewModel(presetPath);
        var preset = new CustomExportPreset("Invalid RGB output",
        [
            new CustomExportTexture
            {
                Suffix = "_Invalid",
                OutputType = CustomExportOutputType.RgbAndAlpha,
                RgbMap = nameof(TextureMapType.Roughness)
            }
        ]);

        var exception = Assert.ThrowsExactly<InvalidDataException>(() => viewModel.SaveCustomExportPresets([preset]));

        StringAssert.Contains(exception.Message, "RGB-capable");
        Assert.IsFalse(File.Exists(presetPath));
    }

    [TestMethod]
    public void CustomPreset_IsPersistedAndRoutesPackedExportToExpectedPath()
    {
        using var directory = new TemporaryDirectory();
        var imagePath = directory.FilePath("decal_basecolor.bmp");
        var presetPath = directory.FilePath("presets.json");
        var exportBasePath = directory.FilePath("atlas.png");
        WriteBmp(imagePath, 10, 20, 30);

        var initialViewModel = new MainWindowViewModel(presetPath);
        var preset = CreatePackedPreset();
        initialViewModel.SaveCustomExportPresets([preset]);

        var viewModel = new MainWindowViewModel(presetPath);
        viewModel.StartNewProject(256, 256, 1, 1, "Custom", "Multiple channels");
        viewModel.ImportImages([imagePath]);
        var group = viewModel.ImportedAssets.Single();
        Assert.IsTrue(viewModel.PlaceAssetInSlot(group.Id, 0));
        viewModel.SetSlotMaskLayers(0, [CreateMaskLayer(1, 1)]);
        viewModel.SelectedExportPreset = viewModel.ExportPresets.Single(option => option.Name == preset.Name);

        var expectedOutputPath = directory.FilePath("atlas_Packed.png");
        CollectionAssert.AreEqual(new[] { expectedOutputPath }, viewModel.GetExportFilePaths(exportBasePath).ToArray());
        var writtenPaths = viewModel.ExportAtlases(exportBasePath);

        CollectionAssert.AreEqual(new[] { expectedOutputPath }, writtenPaths.ToArray());
        Assert.IsTrue(File.Exists(expectedOutputPath));
        Assert.IsTrue(viewModel.ExportPresets.Any(option => option.Name == preset.Name));
    }

    [TestMethod]
    public void CustomChannel_IsDetectedImportedAvailableForExportAndPersistedWithFormat()
    {
        using var directory = new TemporaryDirectory();
        var imagePath = directory.FilePath("decal_transmission.bmp");
        var projectPath = directory.FilePath("custom-channel.atlaspack");
        var presetPath = directory.FilePath("presets.json");
        WriteBmp(imagePath, 200, 150, 100);

        var viewModel = new MainWindowViewModel(presetPath);
        viewModel.StartNewProject(256, 256, 1, 1, "Custom", "Multiple channels");
        var transmission = new TextureChannelDefinition("custom:transmission", "Transmission", TextureChannelFormat.Rgb16F);
        viewModel.ApplyTextureChannels(viewModel.TextureChannels.Append(transmission));
        viewModel.ImportImages([imagePath]);

        var importedGroup = viewModel.ImportedAssets.Single();
        Assert.IsTrue(importedGroup.Maps.ContainsKey(transmission.MapType));
        Assert.AreEqual("Transmission", importedGroup.MapItems.Single().ChannelName);
        Assert.IsTrue(viewModel.DisplayChannels.Contains("Transmission"));

        var preset = new CustomExportPreset("Emissive output",
        [
            new CustomExportTexture
            {
                Suffix = "_Emissive",
                OutputType = CustomExportOutputType.RgbAndAlpha,
                RgbMap = transmission.Id,
                AlphaMap = string.Empty
            }
        ]);
        viewModel.SaveCustomExportPresets([preset]);
        viewModel.SelectedExportPreset = viewModel.ExportPresets.Single(option => option.Name == preset.Name);
        viewModel.SaveProject(projectPath);

        var loadedViewModel = new MainWindowViewModel(presetPath);
        loadedViewModel.LoadProject(projectPath);

        var loadedChannel = loadedViewModel.TextureChannels.Single(channel => channel.Id == transmission.Id);
        Assert.AreEqual("Transmission", loadedChannel.Name);
        Assert.AreEqual(TextureChannelFormat.Rgb16F, loadedChannel.Format);
        Assert.IsTrue(loadedViewModel.ImportedAssets.Single().Maps.ContainsKey(loadedChannel.MapType));
        Assert.AreEqual(transmission.Id, loadedViewModel.SelectedExportPreset.CustomDefinition!.Textures.Single().RgbMap);
    }

    [TestMethod]
    public void ImportImages_GroupsStandardAndTgaMapsAndReportsMalformedFiles()
    {
        using var directory = new TemporaryDirectory();
        var baseColorPath = directory.FilePath("allianceflag_basecolor.bmp");
        var roughnessPath = directory.FilePath("allianceflag_roughness.tga");
        var malformedPath = directory.FilePath("broken.bmp");
        WriteBmp(baseColorPath, 10, 20, 30);
        WriteTga(roughnessPath, 40, 50, 60);
        File.WriteAllText(malformedPath, "not an image");

        var viewModel = new MainWindowViewModel(directory.FilePath("presets.json"));
        viewModel.ImportImages([baseColorPath, roughnessPath, malformedPath]);

        var importedGroup = viewModel.ImportedAssets.Single();
        Assert.AreEqual("allianceflag", importedGroup.DisplayName);
        Assert.AreEqual(2, importedGroup.Maps.Count);
        Assert.AreEqual(1, importedGroup.Maps[TextureMapType.BaseColor].Width);
        Assert.AreEqual(1, importedGroup.Maps[TextureMapType.Roughness].Height);
        Assert.AreEqual((byte)10, importedGroup.Maps[TextureMapType.BaseColor].Pixels.Pixels[0]);
        Assert.AreEqual((byte)40, importedGroup.Maps[TextureMapType.Roughness].Pixels.Pixels[0]);
        StringAssert.Contains(viewModel.StatusMessage, "broken.bmp");
    }

    private static AlphaMaskLayer CreateMaskLayer(int width, int height)
    {
        var layer = new AlphaMaskLayer("Paint", width, height);
        var stroke = layer.BeginStroke(MaskPaintMode.Add, 1, byte.MaxValue, MaskBrushShape.Square);
        layer.AddPoint(stroke, new MaskPoint(0, 0));
        return layer;
    }

    private static CustomExportPreset CreatePackedPreset() => new("Painted decals",
    [
        new CustomExportTexture
        {
            Suffix = "_Packed",
            OutputType = CustomExportOutputType.RgbAndAlpha,
            RgbMap = nameof(TextureMapType.BaseColor),
            AlphaMap = nameof(TextureMapType.PaintedMask)
        }
    ]);

    private static void WriteBmp(string path, byte red, byte green, byte blue)
    {
        using var stream = File.Create(path);
        using var writer = new BinaryWriter(stream);
        writer.Write((byte)'B');
        writer.Write((byte)'M');
        writer.Write(58);
        writer.Write(0);
        writer.Write(54);
        writer.Write(40);
        writer.Write(1);
        writer.Write(1);
        writer.Write((short)1);
        writer.Write((short)24);
        writer.Write(0);
        writer.Write(4);
        writer.Write(0);
        writer.Write(0);
        writer.Write(0);
        writer.Write(0);
        writer.Write(blue);
        writer.Write(green);
        writer.Write(red);
        writer.Write((byte)0);
    }

    private static void WriteTga(string path, byte red, byte green, byte blue)
    {
        var header = new byte[18];
        header[2] = 2;
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(12, 2), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(14, 2), 1);
        header[16] = 24;
        using var stream = File.Create(path);
        stream.Write(header);
        stream.Write([blue, green, red]);
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        private readonly string path = Directory.CreateTempSubdirectory("AtlasPacker.Tests.").FullName;

        public string FilePath(string name) => Path.Combine(path, name);

        public void Dispose() => Directory.Delete(path, recursive: true);
    }
}
