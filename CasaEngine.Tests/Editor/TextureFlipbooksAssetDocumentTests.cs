#nullable enable
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices.Animations;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.ContentBrowser;
using Microsoft.Xna.Framework;
using Xunit;
using Editing = CasaEngine.EditorServices.Animations.TextureFlipbooksAssetEditing;

namespace CasaEngine.Tests.Editor;

/// <summary>The changes of the document of a <c>.textureFlipbooks</c> asset (ADR-0649), its history and its file.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class TextureFlipbooksAssetDocumentTests : IDisposable
{
    private readonly string? _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "CasaEngineMonogame", Guid.NewGuid().ToString("N"));

    public TextureFlipbooksAssetDocumentTests()
    {
        Directory.CreateDirectory(_directory);
        EngineEnvironment.ProjectPath = _directory;
    }

    public void Dispose()
    {
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public void ANewFlipbook_IsValidAtOnce_AndTakesAFreeNameOnly()
    {
        var asset = new TextureFlipbooksAsset();

        Assert.Null(Editing.AddFlipbook(asset, "Eyes"));
        Assert.Null(Editing.AddFlipbook(asset, "Mouth", new Point(64, 32)));
        Assert.NotNull(Editing.AddFlipbook(asset, "Eyes"));
        Assert.NotNull(Editing.AddFlipbook(asset, " "));

        Assert.Equal(new Rectangle(0, 0, 16, 16), asset.Flipbooks[0].Source);
        Assert.Equal(new Rectangle(0, 0, 64, 32), asset.Flipbooks[1].Source);
        Assert.Equal(new TextureFlipbookFrame(Point.Zero, 1f), Assert.Single(asset.Flipbooks[0].Frames));
        Assert.Equal("Nose", Editing.FindFreeTextureName(asset, ["Eyes", "Mouth", "Nose"]));
        Assert.Null(Editing.FindFreeTextureName(asset, ["Eyes", "Mouth"]));
    }

    [Fact]
    public void ARefusedValue_ChangesNothing_AndGivesItsCause()
    {
        var asset = Filled();
        var before = asset.Flipbooks.ToArray();

        string?[] refusals =
        [
            Editing.SetTexture(asset, 0, ""),
            Editing.SetTexture(asset, 0, "Mouth"),
            Editing.SetSource(asset, 0, new Rectangle(0, 0, 0, 4)),
            Editing.SetHoldMin(asset, 0, -1f),
            Editing.SetHoldMax(asset, 0, float.NaN),
            Editing.SetFrame(asset, 0, 0, Point.Zero, 0f),
            Editing.SetFrame(asset, 0, 0, new Point(-1, 0), 1f),
            Editing.SetImage(asset, 0, 1, "image", Point.Zero),
            Editing.SetImage(asset, 0, 0, "", Point.Zero),
            Editing.MoveFrame(asset, 0, 0, -1),
            Editing.RemoveImage(asset, 1, 5),
        ];

        Assert.All(refusals, refusal => Assert.False(string.IsNullOrWhiteSpace(refusal)));
        Assert.Equal(before, asset.Flipbooks);
    }

    [Fact]
    public void TheLastFrameOrImageOfAFlipbook_CannotBeRemoved()
    {
        var asset = new TextureFlipbooksAsset();
        Editing.AddFlipbook(asset, "Eyes");

        Assert.NotNull(Editing.RemoveFrame(asset, 0, 0));
        Assert.Null(Editing.AddImage(asset, 0));
        Assert.Null(Editing.RemoveFrame(asset, 0, 0));
        Assert.NotNull(Editing.RemoveImage(asset, 0, 0));

        Assert.Empty(asset.Flipbooks[0].Frames);
        Assert.Single(asset.Flipbooks[0].Images);
    }

    [Fact]
    public void AHoldTypedInEitherOrder_PushesTheOtherBound()
    {
        var asset = Filled();

        Editing.SetHoldMin(asset, 0, 2f);
        Assert.Equal((2f, 2f), (asset.Flipbooks[0].HoldMinSeconds, asset.Flipbooks[0].HoldMaxSeconds));

        Editing.SetHoldMax(asset, 0, 1f);
        Assert.Equal((1f, 1f), (asset.Flipbooks[0].HoldMinSeconds, asset.Flipbooks[0].HoldMaxSeconds));
    }

    [Fact]
    public void EveryFieldChanged_IsSaved_AndReadBack()
    {
        var panel = Open(out string path);
        Assert.True(panel.Apply("new", asset => Editing.AddFlipbook(asset, "Eyes")));
        Assert.True(panel.Apply("edit", asset => Editing.SetTexture(asset, 0, "Face")
            ?? Editing.SetSource(asset, 0, new Rectangle(1, 2, 3, 4))
            ?? Editing.SetMode(asset, 0, TextureFlipbookMode.Once)
            ?? Editing.SetHoldMax(asset, 0, 3f)
            ?? Editing.SetHoldMin(asset, 0, 0.5f)
            ?? Editing.SetAutoStart(asset, 0, false)
            ?? Editing.AddFrame(asset, 0)
            ?? Editing.SetFrame(asset, 0, 1, new Point(5, 6), 0.25f)
            ?? Editing.MoveFrame(asset, 0, 1, -1)
            ?? Editing.AddImage(asset, 0)
            ?? Editing.AddImage(asset, 0)
            ?? Editing.SetImage(asset, 0, 1, "sleepy", new Point(7, 8))
            ?? Editing.MoveImage(asset, 0, 1, -1)));

        Assert.True(panel.TrySaveLoadedAsset(out string error), error);
        Assert.True(TextureFlipbooksAssetInspectorPanel.TryLoadAsset(path, out var loaded));

        var flipbook = Assert.Single(loaded.Flipbooks);
        Assert.Equal("Face", flipbook.TextureName);
        Assert.Equal(new Rectangle(1, 2, 3, 4), flipbook.Source);
        Assert.Equal(TextureFlipbookMode.Once, flipbook.Mode);
        Assert.Equal((0.5f, 3f, false), (flipbook.HoldMinSeconds, flipbook.HoldMaxSeconds, flipbook.AutoStart));
        Assert.Equal([new TextureFlipbookFrame(new Point(5, 6), 0.25f), new TextureFlipbookFrame(Point.Zero, 1f)], flipbook.Frames);
        Assert.Equal(["sleepy", "image"], flipbook.Images.Select(image => image.Name).ToArray());
        Assert.Equal(new Point(7, 8), flipbook.Images[0].Origin);

        string saved = File.ReadAllText(path);
        panel.LoadAsset(loaded, path);
        Assert.True(panel.TrySaveLoadedAsset(out _));
        Assert.Equal(saved, File.ReadAllText(path));
    }

    [Fact]
    public void EachChange_IsOneHistoryEntry_AndARefusedOneIsNone()
    {
        var panel = Open(out _);
        var context = new EditorHistoryContext(EditorHistoryContextKind.TextureFlipbooks, "flipbooks-test-" + Guid.NewGuid());
        panel.SetHistoryContextId(context.Id);
        try
        {
            Assert.True(panel.AddFlipbook("Eyes"));
            Assert.True(panel.Apply("source", asset => Editing.SetSource(asset, 0, new Rectangle(0, 0, 8, 8))));
            Assert.False(panel.AddFlipbook("Eyes"));
            Assert.Contains("'Eyes'", panel.Status);

            Assert.True(EditorHistoryService.Current.TryGet(context, out var stack));
            stack.Undo();
            Assert.Equal(new Rectangle(0, 0, 16, 16), panel.LoadedAsset.Flipbooks[0].Source);
            stack.Undo();
            Assert.Empty(panel.LoadedAsset.Flipbooks);
            Assert.False(stack.CanUndo);
            stack.Redo();
            stack.Redo();
            Assert.Equal(new Rectangle(0, 0, 8, 8), panel.LoadedAsset.Flipbooks[0].Source);
        }
        finally
        {
            EditorHistoryService.Current.Clear(context);
        }
    }

    [Fact]
    public void TheInspectorRows_AreBuiltForEveryFlipbook()
    {
        var harness = ContentBrowserViewTestHarness.Create(900, 900);
        var panel = new TextureFlipbooksAssetInspectorPanel(harness.Window);
        panel.LoadAsset(Filled(), Path.Combine(_directory, "face.textureFlipbooks"));

        harness.Window.SetContent(panel.CreateInspectorContent());
        var exception = Record.Exception(() => harness.AdvanceFrame(0));

        Assert.Null(exception);
        Assert.NotNull(panel.Inspector);
    }

    [Fact]
    public void WithAPreviewModel_ANewFlipbookTakesAFreeTexture_AndItsSize_UntilAllAreTaken()
    {
        var panel = Open(out _);
        panel.SetPreviewTextures([(new PreviewTextureSize("Eyes", 32, 16), null!), (new PreviewTextureSize("Mouth", 8, 8), null!)]);

        Assert.True(panel.AddFlipbook(""));
        Assert.True(panel.AddFlipbook(""));
        Assert.False(panel.AddFlipbook(""));

        Assert.Contains("already", panel.Status);
        Assert.Equal(new Rectangle(0, 0, 32, 16), panel.LoadedAsset.Flipbooks[0].Source);
        Assert.Equal("Mouth", panel.LoadedAsset.Flipbooks[1].TextureName);
    }

    [Fact]
    public void AMissingTexture_IsKeptAndMarked_AndNotWithoutAPreviewModel()
    {
        var panel = Open(out _);
        panel.AddFlipbook("Nose");
        Assert.Equal("Flipbook 1: Nose", panel.DescribeFlipbook(0));

        panel.SetPreviewTextures([(new PreviewTextureSize("Eyes", 32, 16), null!)]);

        Assert.Equal("Flipbook 1: Nose (missing)", panel.DescribeFlipbook(0));
        Assert.True(panel.Apply("source", asset => Editing.SetSource(asset, 0, new Rectangle(0, 0, 4, 4))));
    }

    [Fact]
    public void ARectangleOutsideTheTexture_IsNamed()
    {
        var asset = Filled();
        Editing.SetImage(asset, 0, 1, "far", new Point(30, 0));
        Editing.SetFrame(asset, 0, 0, new Point(0, 12), 1f);

        var outside = TextureFlipbooksPreview.FindOutside(asset, 0, new PreviewTextureSize("Eyes", 32, 16));

        Assert.Equal(["frame 1", "image 'far'"], outside);
    }

    [Fact]
    public void TheTab_IsBuiltWithAndWithoutAPreviewModel()
    {
        var harness = ContentBrowserViewTestHarness.Create(900, 900);
        var panel = new TextureFlipbooksAssetInspectorPanel(harness.Window);
        panel.LoadAsset(Filled(), Path.Combine(_directory, "face.textureFlipbooks"));
        harness.Window.SetContent(panel.CreateContent());

        var exception = Record.Exception(() =>
        {
            harness.AdvanceFrame(0);
            panel.SetPreviewTextures([(new PreviewTextureSize("Eyes", 8, 8), null!)]);
            harness.AdvanceFrame(16);
            panel.Dispose();
        });

        Assert.Null(exception);
    }

    private static TextureFlipbooksAsset Filled()
    {
        var asset = new TextureFlipbooksAsset();
        Editing.AddFlipbook(asset, "Eyes");
        Editing.AddImage(asset, 0);
        Editing.AddImage(asset, 0);
        Editing.AddFlipbook(asset, "Mouth");
        return asset;
    }

    private TextureFlipbooksAssetInspectorPanel Open(out string path)
    {
        path = Path.Combine(_directory, "face.textureFlipbooks");
        var asset = new TextureFlipbooksAsset { Name = "face" };
        var node = new Newtonsoft.Json.Linq.JObject();
        SkinnedMeshTextureFlipbookJsonWriter.Save(asset, node);
        File.WriteAllText(path, node.ToString());
        var panel = new TextureFlipbooksAssetInspectorPanel(null!);
        panel.LoadAsset(asset, path);
        return panel;
    }
}
