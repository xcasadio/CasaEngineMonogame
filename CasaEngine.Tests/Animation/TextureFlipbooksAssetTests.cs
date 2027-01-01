using CasaEngine.Core.Logging;
using CasaEngine.EditorServices.Animations;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.Cutscenes;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using static CasaEngine.Tests.Effects.VisualEffectRenderClockBaselineTests;

#nullable enable

namespace CasaEngine.Tests.Animation;

/// <summary>The shared <c>.textureFlipbooks</c> asset and the reference a skinned mesh component keeps to it (ADR-0611).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class TextureFlipbooksAssetTests
{
    private const string Key = SkinnedMeshTextureFlipbookJsonSerializer.AssetIdKey;

    [Fact]
    public void TheReference_IsRead_Copied_AndWrittenAlone()
    {
        Guid id = Guid.NewGuid();
        var component = new SkinnedMeshComponent();
        SkinnedMeshTextureFlipbookJsonSerializer.Load(component, new JObject { [Key] = id.ToString(), ["texture_flipbook_seed"] = 7 });

        var copy = new SkinnedMeshComponent(component);
        // A list set by code lasts for the session: only the reference is saved.
        copy.AddTextureFlipbook(Flipbook("Eyes"));
        var node = Save(copy);

        Assert.Equal(id, copy.TextureFlipbooksAssetId);
        Assert.Equal(id.ToString(), (string)node[Key]);
        Assert.Equal(7, (int)node["texture_flipbook_seed"]);
        Assert.Null(node[SkinnedMeshTextureFlipbookJsonSerializer.FlipbooksKey]);
    }

    [Fact]
    public void AListOfTheComponent_IsWrittenAsBefore_WithoutAReference()
    {
        var component = new SkinnedMeshComponent();
        component.AddTextureFlipbook(Flipbook("Eyes"));

        Assert.Equal(["texture_flipbooks"], Save(component).Properties().Select(property => property.Name).ToArray());
    }

    [Fact]
    public void AReferenceWithAList_IsRefused()
    {
        var component = new SkinnedMeshComponent { Name = "face" };
        var node = new JObject { [Key] = Guid.NewGuid().ToString(), ["texture_flipbooks"] = new JArray() };

        var error = Assert.Throws<InvalidDataException>(() => SkinnedMeshTextureFlipbookJsonSerializer.Load(component, node));

        Assert.Contains("'face'", error.Message);
        Assert.Contains("not both", error.Message);
    }

    [Fact]
    public void TheAssetFile_IsReadBack()
    {
        var asset = new TextureFlipbooksAsset { Name = "Faces" };
        asset.SetFlipbooks(new[] { Flipbook("Eyes"), Flipbook("Mouth") });
        var node = new JObject();
        SkinnedMeshTextureFlipbookJsonWriter.Save(asset, node);

        var loaded = new TextureFlipbooksAsset();
        loaded.Load(node);

        Assert.Equal(asset.Id, loaded.Id);
        Assert.Equal("Faces", loaded.Name);
        Assert.Equal(["Eyes", "Mouth"], loaded.Flipbooks.Select(flipbook => flipbook.TextureName).ToArray());
        Assert.Equal(new Point(4, 0), loaded.Flipbooks[0].Images[0].Origin);
    }

    [Fact]
    public void EnteringAWorld_TakesTheListOfTheAsset_ForEveryComponentThatCitesIt()
    {
        var fixture = new BaselineFixture();
        var asset = new TextureFlipbooksAsset();
        asset.SetFlipbooks(new[] { Flipbook("Eyes") });
        Guid id = fixture.Add(asset, "faces");
        var first = Component(id, "Eyes");
        var second = Component(id, "Eyes");
        Assert.Empty(first.TextureFlipbooks);

        Enter(fixture, first, "first");
        Enter(fixture, second, "second");

        Assert.Same(asset.Flipbooks[0], Assert.Single(first.TextureFlipbooks));
        Assert.Same(asset.Flipbooks[0], Assert.Single(second.TextureFlipbooks));
        first.ShowTextureFlipbookImage(0, "closed");
        Assert.Null(second.GetTextureFlipbookImage(0));
    }

    [Fact]
    public void AMissingAsset_IsAnErrorNamingTheEntityAndTheId()
    {
        var fixture = new BaselineFixture();
        fixture.Add(new TextureFlipbooksAsset(), "faces");
        Guid missing = Guid.NewGuid();

        var error = Assert.Throws<InvalidOperationException>(() => Enter(fixture, Component(missing, "Eyes"), "Hero"));

        Assert.Contains("'Hero'", error.Message);
        Assert.Contains(missing.ToString(), error.Message);
    }

    [Fact]
    public void ATextureOfTheAssetThatTheModelLacks_ShowsNothing_WithoutAnyWarning()
    {
        var fixture = new BaselineFixture();
        var asset = new TextureFlipbooksAsset();
        asset.SetFlipbooks(new[] { Flipbook("Eyes"), Flipbook("Mouth") });
        var component = Component(fixture.Add(asset, "faces"), "Eyes");

        var warnings = Warnings(() => Enter(fixture, component, "Hero"));

        Assert.Empty(warnings);
        component.ShowTextureFlipbookImage(1, "closed");
        Assert.Equal("closed", component.GetTextureFlipbookImage(1));
        Assert.False(component.TryGetTextureFlipbookRegion(component.SkinnedMesh!.RiggedModel!.Meshes[0], out _, out _));
        Assert.Throws<ArgumentException>(() => component.ShowTextureFlipbookImage(0, "angry"));
        Assert.Equal(-1, component.FindTextureFlipbook("Nose"));
    }

    [Fact]
    public void AModelWithNoneOfTheTextures_OpensWithOneWarningNamingTheAssetAndTheEntity()
    {
        var fixture = new BaselineFixture();
        var asset = new TextureFlipbooksAsset { Name = "Faces" };
        asset.SetFlipbooks(new[] { Flipbook("Eyes"), Flipbook("Mouth") });
        var component = Component(fixture.Add(asset, "faces"), "Body");

        string warning = Assert.Single(Warnings(() => Enter(fixture, component, "Hero")));

        Assert.Contains("'faces'", warning);
        Assert.Contains("'Hero'", warning);
    }

    [Fact]
    public void ChoosingAnAssetInAWorld_ReplacesTheList_AndEmptyingItRemovesIt()
    {
        var fixture = new BaselineFixture();
        var asset = new TextureFlipbooksAsset();
        asset.SetFlipbooks(new[] { Flipbook("Eyes") });
        Guid id = fixture.Add(asset, "faces");
        var component = Component(Guid.Empty, "Eyes");
        component.AddTextureFlipbook(Flipbook("Eyes"));
        component.AddTextureFlipbook(Flipbook("Eyes"));
        Enter(fixture, component, "Hero");

        component.TextureFlipbooksAssetId = id;
        Assert.Same(asset.Flipbooks[0], Assert.Single(component.TextureFlipbooks));

        component.TextureFlipbooksAssetId = Guid.Empty;
        Assert.Empty(component.TextureFlipbooks);
    }

    [Fact]
    public void EnteringAgain_AsAModelReloadDoes_KeepsTheHeldImageAndTheHold()
    {
        var fixture = new BaselineFixture();
        var asset = new TextureFlipbooksAsset();
        asset.SetFlipbooks(new[] { Flipbook("Eyes") });
        var component = Component(fixture.Add(asset, "faces"), "Eyes");
        Enter(fixture, component, "Hero");
        component.ShowTextureFlipbookImage(0, "closed");
        double hold = component.GetTextureFlipbookHoldSeconds(0);

        component.InitializeWithWorld(fixture.World);

        Assert.Equal("closed", component.GetTextureFlipbookImage(0));
        Assert.Equal(hold, component.GetTextureFlipbookHoldSeconds(0));
    }

    [Fact]
    public void AListSetByCodeBeforeEnteringAWorld_IsKept()
    {
        var fixture = new BaselineFixture();
        var asset = new TextureFlipbooksAsset();
        asset.SetFlipbooks(new[] { Flipbook("Eyes") });
        var component = Component(fixture.Add(asset, "faces"), "Eyes");
        var own = Flipbook("Eyes");
        component.SetTextureFlipbooks(new[] { own });

        Enter(fixture, component, "Hero");

        Assert.Same(own, Assert.Single(component.TextureFlipbooks));
    }

    private static SkinnedMeshTextureFlipbook Flipbook(string texture)
        => new(texture, new Rectangle(0, 0, 4, 4), Array.Empty<TextureFlipbookFrame>(),
            images: new TextureFlipbookImage[] { new("closed", new Point(4, 0)) });

    private static SkinnedMeshComponent Component(Guid assetId, string meshTexture)
    {
        SkinnedMesh mesh = PlaySoundAtEntityCutsceneActionTests.CreateSkinnedMesh();
        mesh.RiggedModel!.Meshes = new[] { new RiggedModel.RiggedModelMesh { TextureName = meshTexture } };
        return new SkinnedMeshComponent { SkinnedMesh = mesh, TextureFlipbooksAssetId = assetId };
    }

    private static void Enter(BaselineFixture fixture, SkinnedMeshComponent component, string name)
        => fixture.World.AddRuntimeEntityImmediate(new Entity { Name = name, RootComponent = component });

    private static JObject Save(SkinnedMeshComponent component)
    {
        var node = new JObject();
        SkinnedMeshTextureFlipbookJsonWriter.Save(component, node);
        return node;
    }

    private static List<string> Warnings(Action action)
    {
        var logger = new WarningLogger();
        Logs.AddLogger(logger);
        try
        {
            action();
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        return logger.Messages.Where(message => message.Contains("texture flipbooks asset", StringComparison.Ordinal)).ToList();
    }

    private sealed class WarningLogger : ILogger
    {
        public List<string> Messages { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Messages.Add(msg);
        public void WriteError(string msg) { }
    }
}
