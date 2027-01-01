using CasaEngine.EditorServices;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// ADR-0450, ADR-0451 and ADR-0425: the texture flipbooks of a skinned mesh component, their data, their advance in seconds, their end
/// in Loop and Once, the random hold of each component, the control API and the editor round trip. CPU only: the region the
/// renderer reads is checked through <see cref="SkinnedMeshComponent.TryGetTextureFlipbookRegion"/>.
/// </summary>
public class SkinnedMeshTextureFlipbookTests
{
    private static readonly Rectangle Source = new(64, 32, 16, 8);

    [Fact]
    public void AComponentWithoutTheKeys_HasNoFlipbook_AndSavesNoKey()
    {
        var component = new SkinnedMeshComponent();
        component.Load(SaveComponentNode(new SkinnedMeshComponent()));

        Assert.Empty(component.TextureFlipbooks);
        Assert.Null(component.TextureFlipbookSeed);
        var node = SaveComponentNode(component);
        Assert.False(node.ContainsKey(SkinnedMeshTextureFlipbookJsonSerializer.FlipbooksKey));
        Assert.False(node.ContainsKey(SkinnedMeshTextureFlipbookJsonSerializer.SeedKey));
    }

    [Fact]
    public void Load_ReadsEveryKey_AndTheEditorWritesThemBack()
    {
        var component = new SkinnedMeshComponent();
        component.Load(Node("""
            {
              "texture_flipbook_seed": 42,
              "texture_flipbooks": [{
                "texture": "Face", "source": [64, 32, 16, 8],
                "frames": [ { "rect": [64, 32], "seconds": 2 }, { "rect": [80, 32, 16, 8], "seconds": 0.08 } ],
                "mode": "once", "hold_min_seconds": 1, "hold_max_seconds": 3, "auto_start": false
              }]
            }
            """));

        var flipbook = Assert.Single(component.TextureFlipbooks);
        Assert.Equal(42, component.TextureFlipbookSeed);
        Assert.Equal("Face", flipbook.TextureName);
        Assert.Equal(Source, flipbook.Source);
        Assert.Equal(new Point(80, 32), flipbook.Frames[1].Origin);
        Assert.Equal(0.08f, flipbook.Frames[1].Seconds);
        Assert.Equal(TextureFlipbookMode.Once, flipbook.Mode);
        Assert.Equal(1f, flipbook.HoldMinSeconds);
        Assert.Equal(3f, flipbook.HoldMaxSeconds);
        Assert.False(flipbook.AutoStart);
        Assert.False(component.IsTextureFlipbookPlaying(0));

        var reloaded = new SkinnedMeshComponent();
        reloaded.Load(SaveComponentNode(component));
        var copy = Assert.Single(reloaded.TextureFlipbooks);
        Assert.Equal(42, reloaded.TextureFlipbookSeed);
        Assert.Equal(flipbook.TextureName, copy.TextureName);
        Assert.Equal(flipbook.Source, copy.Source);
        Assert.Equal(flipbook.Frames, copy.Frames);
        Assert.Equal(flipbook.Mode, copy.Mode);
        Assert.Equal(flipbook.HoldMinSeconds, copy.HoldMinSeconds);
        Assert.Equal(flipbook.HoldMaxSeconds, copy.HoldMaxSeconds);
        Assert.Equal(flipbook.AutoStart, copy.AutoStart);
    }

    [Theory]
    [InlineData("""{ "source": [0, 0, 4, 4], "frames": [ { "rect": [0, 0], "seconds": 1 } ] }""", "'texture'")]
    [InlineData("""{ "texture": "Face", "source": [0, 0, 4, 4], "frames": [] }""", "'frames'")]
    [InlineData("""{ "texture": "Face", "source": [0, 0, 4, 4], "frames": [ { "rect": [0, 0], "seconds": 0 } ] }""", "'frames[0].seconds'")]
    [InlineData("""{ "texture": "Face", "source": [0, 0, 4, 4], "frames": [ { "rect": [0, 0], "seconds": -1 } ] }""", "'frames[0].seconds'")]
    [InlineData("""{ "texture": "Face", "source": [0, 0, 4, 4], "frames": [ { "rect": [8, 0, 4, 2], "seconds": 1 } ] }""", "'frames[0].rect'")]
    [InlineData("""{ "texture": "Face", "source": [0, 0, 0, 4], "frames": [ { "rect": [0, 0], "seconds": 1 } ] }""", "'source'")]
    [InlineData("""{ "texture": "Face", "source": [0, 0, 4, 4], "frames": [ { "rect": [0, 0], "seconds": 1 } ], "mode": "Bounce" }""", "'mode'")]
    [InlineData("""{ "texture": "Face", "source": [0, 0, 4, 4], "frames": [ { "rect": [0, 0], "seconds": 1 } ], "hold_min_seconds": 2, "hold_max_seconds": 1 }""", "'hold_max_seconds'")]
    public void InvalidData_FailsTheLoad_NamingTheComponentTheTextureAndTheKey(string flipbookJson, string key)
    {
        var component = new SkinnedMeshComponent { Name = "Hero mesh" };
        var node = Node("""{ "name": "Hero mesh" }""");
        node["texture_flipbooks"] = new JArray(JObject.Parse(flipbookJson));

        var exception = Assert.Throws<InvalidDataException>(() => component.Load(node));

        Assert.Contains("'Hero mesh'", exception.Message);
        Assert.Contains(key, exception.Message);
        if (key != "'texture'")
        {
            Assert.Contains("'Face'", exception.Message);
        }
    }

    [Fact]
    public void ATextureThatNamesNoMesh_FailsWhenTheModelIsBound_NamingTheComponentAndTheTexture_Once()
    {
        var component = new SkinnedMeshComponent { Name = "Hero mesh", SkinnedMesh = Model("Body") };
        component.AddTextureFlipbook(Flipbook("Face", 0.1f));

        var exception = Assert.Throws<InvalidDataException>(() => component.Update(0.016f));

        Assert.Contains("'Hero mesh'", exception.Message);
        Assert.Contains("'Face'", exception.Message);
        component.Update(0.016f);
    }

    [Fact]
    public void TheFramesLastTheirOwnDurations()
    {
        var component = Component(Flipbook("Face", 0.1f, 0.2f, 0.1f));

        component.Update(0.25f);

        Assert.Equal(1, component.GetTextureFlipbookFrame(0));
        Assert.True(component.TryGetTextureFlipbookRegion(component.SkinnedMesh.RiggedModel.Meshes[0], out var source, out var origin));
        Assert.Equal(Source, source);
        Assert.Equal(new Point(16, 0), origin);
    }

    [Fact]
    public void TheFrameAtAGivenTime_DoesNotDependOnTheUpdateRate()
    {
        var flipbook = Flipbook("Face", 0.07f, 0.13f, 0.05f, holdMin: 0.3f, holdMax: 0.9f);
        var slow = Component(flipbook, seed: 7);
        var fast = Component(flipbook, seed: 7);

        // Instants k / 6 s: 5 updates of 1/30 s, 24 updates of 1/144 s.
        for (int instant = 1; instant <= 30; instant++)
        {
            for (int step = 0; step < 5; step++)
            {
                slow.Update(1f / 30f);
            }

            for (int step = 0; step < 24; step++)
            {
                fast.Update(1f / 144f);
            }

            Assert.Equal(slow.GetTextureFlipbookFrame(0), fast.GetTextureFlipbookFrame(0));
            Assert.Equal(slow.GetTextureFlipbookHoldSeconds(0), fast.GetTextureFlipbookHoldSeconds(0));
        }
    }

    [Fact]
    public void Once_KeepsTheLastFrame_AndStopsPlaying()
    {
        var component = Component(Flipbook("Face", 0.1f, 0.1f, mode: TextureFlipbookMode.Once, holdMin: 5f, holdMax: 5f));

        component.Update(0.15f);
        Assert.Equal(1, component.GetTextureFlipbookFrame(0));
        Assert.True(component.IsTextureFlipbookPlaying(0));

        component.Update(10f);
        Assert.Equal(1, component.GetTextureFlipbookFrame(0));
        Assert.False(component.IsTextureFlipbookPlaying(0));
    }

    [Fact]
    public void Loop_HoldsTheLastFrameForTheDrawnHold_BetweenTheBounds_ThenStartsAgain()
    {
        var component = Component(Flipbook("Face", 0.1f, 0.1f, holdMin: 1f, holdMax: 3f), seed: 3);
        const float step = 0.01f;

        for (int cycle = 0; cycle < 20; cycle++)
        {
            double hold = component.GetTextureFlipbookHoldSeconds(0);
            Assert.InRange(hold, 1d, 3d);

            // On the last frame from 0.1 s to 0.2 s + hold, then the first frame comes back.
            double time = 0d;
            int last = 0;
            while (last == 0 || component.GetTextureFlipbookFrame(0) != 0)
            {
                component.Update(step);
                time += step;
                if (component.GetTextureFlipbookFrame(0) == 1)
                {
                    last++;
                }

                Assert.True(time < 4d, "the first frame never came back");
            }

            Assert.InRange(last * step, 0.1d + hold - 2 * step, 0.1d + hold + 2 * step);
        }
    }

    [Fact]
    public void TheSameSeed_DrawsTheSameHolds_AndAnotherSeedOthers()
    {
        var flipbook = Flipbook("Face", 0.1f, holdMin: 1f, holdMax: 3f);
        var first = Component(flipbook, seed: 11);
        var second = Component(flipbook, seed: 11);
        var other = Component(flipbook, seed: 12);
        var firstHolds = new List<double>();
        var otherHolds = new List<double>();

        for (int step = 0; step < 2000; step++)
        {
            first.Update(0.01f);
            second.Update(0.01f);
            other.Update(0.01f);
            Assert.Equal(first.GetTextureFlipbookHoldSeconds(0), second.GetTextureFlipbookHoldSeconds(0));
            Assert.Equal(first.GetTextureFlipbookFrame(0), second.GetTextureFlipbookFrame(0));
            firstHolds.Add(first.GetTextureFlipbookHoldSeconds(0));
            otherHolds.Add(other.GetTextureFlipbookHoldSeconds(0));
        }

        Assert.NotEqual(firstHolds, otherHolds);
    }

    [Fact]
    public void TwoInstancesOfOneModel_ShowTheirOwnFrames()
    {
        var model = Model("Face");
        var flipbook = Flipbook("Face", 0.1f, 0.1f);
        var first = new SkinnedMeshComponent { SkinnedMesh = model };
        var second = new SkinnedMeshComponent { SkinnedMesh = model };
        first.AddTextureFlipbook(flipbook);
        second.AddTextureFlipbook(flipbook);

        first.Update(0.15f);
        second.Update(0.05f);

        Assert.Equal(1, first.GetTextureFlipbookFrame(0));
        Assert.Equal(0, second.GetTextureFlipbookFrame(0));
        first.TryGetTextureFlipbookRegion(model.RiggedModel.Meshes[0], out _, out var firstOrigin);
        second.TryGetTextureFlipbookRegion(model.RiggedModel.Meshes[0], out _, out var secondOrigin);
        Assert.NotEqual(firstOrigin, secondOrigin);
    }

    [Fact]
    public void StopKeepsTheFrame_PlayResumes_RestartBringsTheFirstFrameBack()
    {
        var component = Component(Flipbook("Face", 0.1f, 0.1f, 0.1f));
        component.Update(0.15f);

        component.StopTextureFlipbook(0);
        component.Update(1f);
        Assert.Equal(1, component.GetTextureFlipbookFrame(0));
        Assert.False(component.IsTextureFlipbookPlaying(0));

        component.PlayTextureFlipbook(0);
        component.Update(0.1f);
        Assert.Equal(2, component.GetTextureFlipbookFrame(0));

        component.RestartTextureFlipbook(0);
        Assert.Equal(0, component.GetTextureFlipbookFrame(0));
        component.Update(0.09f);
        Assert.Equal(0, component.GetTextureFlipbookFrame(0));
        component.Update(0.02f);
        Assert.Equal(1, component.GetTextureFlipbookFrame(0));
        Assert.Equal(0, component.FindTextureFlipbook("Face"));
        Assert.Equal(-1, component.FindTextureFlipbook("face"));
    }

    [Fact]
    public void AnotherMeshOfTheModel_HasNoRegion()
    {
        var model = Model("Face", "Body");
        var component = new SkinnedMeshComponent { SkinnedMesh = model };
        component.AddTextureFlipbook(Flipbook("Face", 0.1f));
        component.Update(0.01f);

        Assert.True(component.TryGetTextureFlipbookRegion(model.RiggedModel.Meshes[0], out _, out _));
        Assert.False(component.TryGetTextureFlipbookRegion(model.RiggedModel.Meshes[1], out _, out _));
    }

    [Fact]
    public void TheCopyConstructor_CopiesTheFlipbooksAndTheSeed()
    {
        var source = Component(Flipbook("Face", 0.1f, holdMin: 1f, holdMax: 2f), seed: 5);

        var copy = source.Clone();

        Assert.Equal(source.TextureFlipbooks, copy.TextureFlipbooks);
        Assert.Equal(5, copy.TextureFlipbookSeed);
        Assert.Equal(source.GetTextureFlipbookHoldSeconds(0), copy.GetTextureFlipbookHoldSeconds(0));
    }

    [Fact]
    public void Update_AllocatesNothing()
    {
        var component = Component(Flipbook("Face", 0.01f, 0.02f, holdMin: 0.01f, holdMax: 0.05f), seed: 1);
        var held = Component(WithImages("Face", TextureFlipbookMode.Loop), seed: 1);
        held.ShowTextureFlipbookImage(0, "closed");
        for (int step = 0; step < 100; step++)
        {
            component.Update(0.007f);
            held.Update(0.007f);
        }

        long before = AllocationWindow.Start();
        for (int step = 0; step < 1000; step++)
        {
            component.Update(0.007f);
            component.TryGetTextureFlipbookRegion(component.SkinnedMesh.RiggedModel.Meshes[0], out _, out _);
            held.Update(0.007f);
            held.TryGetTextureFlipbookRegion(held.SkinnedMesh.RiggedModel.Meshes[0], out _, out _);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void Load_ReadsNamedImages_AndTheEditorWritesThemBack_WithOrWithoutFrames()
    {
        var component = new SkinnedMeshComponent();
        component.Load(Node("""
            {
              "texture_flipbooks": [
                { "texture": "Eyes", "source": [64, 32, 16, 8], "frames": [ { "rect": [64, 32], "seconds": 1 } ],
                  "images": [ { "name": "closed", "rect": [80, 32] }, { "name": "Closed", "rect": [96, 32, 16, 8] } ] },
                { "texture": "Mouth", "source": [0, 0, 4, 4], "frames": [], "images": [ { "name": "closed", "rect": [4, 0] } ] }
              ]
            }
            """));

        var reloaded = new SkinnedMeshComponent();
        var node = SaveComponentNode(component);
        reloaded.Load(node);
        var copy = reloaded.Clone();

        foreach (var flipbooks in new[] { component.TextureFlipbooks, reloaded.TextureFlipbooks, copy.TextureFlipbooks })
        {
            Assert.Equal(new[] { "closed", "Closed" }, flipbooks[0].Images.Select(image => image.Name));
            Assert.Equal(new[] { new Point(80, 32), new Point(96, 32) }, flipbooks[0].Images.Select(image => image.Origin));
            Assert.Equal(1, flipbooks[0].FindImage("Closed"));
            Assert.Equal(-1, flipbooks[0].FindImage("CLOSED"));
            Assert.Empty(flipbooks[1].Frames);
            Assert.Equal(0d, flipbooks[1].FramesSeconds);
            Assert.Equal(new Point(4, 0), Assert.Single(flipbooks[1].Images).Origin);
        }

        var saved = (JArray)node["texture_flipbooks"];
        Assert.False(((JObject)saved[1]).ContainsKey("frames"));
    }

    [Fact]
    public void AFlipbookWithoutImages_IsWrittenWithoutTheImagesKey()
    {
        var component = new SkinnedMeshComponent();
        component.AddTextureFlipbook(Flipbook("Face", 0.1f));

        var saved = (JObject)((JArray)SaveComponentNode(component)["texture_flipbooks"])[0];

        Assert.Equal(
            new[] { "texture", "source", "frames", "mode", "hold_min_seconds", "hold_max_seconds", "auto_start" },
            saved.Properties().Select(property => property.Name));
    }

    [Theory]
    [InlineData("""{ "texture": "Face", "source": [0, 0, 4, 4] }""", "'frames'")]
    [InlineData("""{ "texture": "Face", "source": [0, 0, 4, 4], "images": [] }""", "'frames'")]
    [InlineData("""{ "texture": "Face", "source": [0, 0, 4, 4], "frames": 3, "images": [ { "name": "a", "rect": [0, 0] } ] }""", "'frames'")]
    [InlineData("""{ "texture": "Face", "source": [0, 0, 4, 4], "images": {} }""", "'images'")]
    [InlineData("""{ "texture": "Face", "source": [0, 0, 4, 4], "images": [ { "rect": [0, 0] } ] }""", "'images[0].name'")]
    [InlineData("""{ "texture": "Face", "source": [0, 0, 4, 4], "images": [ { "name": "", "rect": [0, 0] } ] }""", "'images[0].name'")]
    [InlineData("""{ "texture": "Face", "source": [0, 0, 4, 4], "images": [ { "name": "a", "rect": [0, 0] }, { "name": "a", "rect": [4, 0] } ] }""", "'images[1].name'")]
    [InlineData("""{ "texture": "Face", "source": [0, 0, 4, 4], "images": [ { "name": "a", "rect": [0, 0, 4, 2] } ] }""", "'images[0].rect'")]
    [InlineData("""{ "texture": "Face", "source": [0, 0, 4, 4], "images": [ { "name": "a", "rect": [-1, 0] } ] }""", "'images[0].rect'")]
    public void InvalidImages_FailTheLoad_NamingTheComponentTheTextureAndTheKey(string flipbookJson, string key)
    {
        var component = new SkinnedMeshComponent { Name = "Hero mesh" };
        var node = Node("""{ "name": "Hero mesh" }""");
        node["texture_flipbooks"] = new JArray(JObject.Parse(flipbookJson));

        var exception = Assert.Throws<InvalidDataException>(() => component.Load(node));

        Assert.Contains("'Hero mesh'", exception.Message);
        Assert.Contains("'Face'", exception.Message);
        Assert.Contains(key, exception.Message);
    }

    [Theory]
    [InlineData(TextureFlipbookMode.Loop)]
    [InlineData(TextureFlipbookMode.Once)]
    public void AFlipbookWithoutFrames_NeverPlays_AndShowsTheTextureOfTheModel(TextureFlipbookMode mode)
    {
        var component = Component(ImagesOnly("Face", mode));
        var mesh = component.SkinnedMesh.RiggedModel.Meshes[0];

        void AssertIdle()
        {
            Assert.Equal(-1, component.GetTextureFlipbookFrame(0));
            Assert.False(component.IsTextureFlipbookPlaying(0));
            Assert.Equal(0d, component.GetTextureFlipbookHoldSeconds(0));
            Assert.False(component.TryGetTextureFlipbookRegion(mesh, out _, out _));
        }

        AssertIdle();
        component.Update(1f);
        AssertIdle();
        component.PlayTextureFlipbook(0);
        component.Update(1f);
        AssertIdle();
        component.RestartTextureFlipbook(0);
        AssertIdle();
        component.StopTextureFlipbook(0);
        AssertIdle();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void AFlipbookWithoutFrames_DrawsNoRandomNumber(int position)
    {
        var eyes = Flipbook("Face", 0.1f, holdMin: 1f, holdMax: 3f);
        var mouth = ImagesOnly("Mouth", TextureFlipbookMode.Loop);
        var alone = Component(eyes, seed: 5);
        var both = new SkinnedMeshComponent { SkinnedMesh = Model("Face", "Mouth"), TextureFlipbookSeed = 5 };
        both.AddTextureFlipbook(position == 0 ? mouth : eyes);
        both.AddTextureFlipbook(position == 0 ? eyes : mouth);
        int eyesIndex = both.FindTextureFlipbook("Face");
        int mouthIndex = both.FindTextureFlipbook("Mouth");
        Assert.Equal(alone.GetTextureFlipbookHoldSeconds(0), both.GetTextureFlipbookHoldSeconds(eyesIndex));

        both.RestartTextureFlipbook(mouthIndex);
        both.PlayTextureFlipbook(mouthIndex);
        alone.RestartTextureFlipbook(0);
        both.RestartTextureFlipbook(eyesIndex);
        Assert.Equal(alone.GetTextureFlipbookHoldSeconds(0), both.GetTextureFlipbookHoldSeconds(eyesIndex));

        alone.TextureFlipbookSeed = 9;
        both.TextureFlipbookSeed = 9;
        Assert.Equal(alone.GetTextureFlipbookHoldSeconds(0), both.GetTextureFlipbookHoldSeconds(eyesIndex));
    }

    [Theory]
    [InlineData(TextureFlipbookMode.Loop)]
    [InlineData(TextureFlipbookMode.Once)]
    public void AShownImage_IsHeld_UntilPlay_WhichResumesTheSequenceWhereItWas(TextureFlipbookMode mode)
    {
        var component = Component(WithImages("Face", mode), seed: 3);
        var mesh = component.SkinnedMesh.RiggedModel.Meshes[0];
        component.Update(0.15f);
        double hold = component.GetTextureFlipbookHoldSeconds(0);

        component.ShowTextureFlipbookImage(0, "closed");
        Assert.Equal("closed", component.GetTextureFlipbookImage(0));
        Assert.False(component.IsTextureFlipbookPlaying(0));
        AssertRegion(component, mesh, new Point(48, 0));

        component.Update(10f);
        Assert.Equal(1, component.GetTextureFlipbookFrame(0));
        Assert.Equal(hold, component.GetTextureFlipbookHoldSeconds(0));

        component.ShowTextureFlipbookImage(0, "wide");
        component.ShowTextureFlipbookImage(0, "wide");
        AssertRegion(component, mesh, new Point(64, 0));

        component.PlayTextureFlipbook(0);
        Assert.Null(component.GetTextureFlipbookImage(0));
        Assert.True(component.IsTextureFlipbookPlaying(0));
        Assert.Equal(1, component.GetTextureFlipbookFrame(0));
        AssertRegion(component, mesh, new Point(16, 0));

        // 0.15 s + 0.06 s: the third frame, as if the image had never covered the sequence.
        component.Update(0.06f);
        Assert.Equal(2, component.GetTextureFlipbookFrame(0));
    }

    [Theory]
    [InlineData(TextureFlipbookMode.Loop)]
    [InlineData(TextureFlipbookMode.Once)]
    public void Restart_RemovesTheImage_AndKeepsWhetherTheSequencePlays(TextureFlipbookMode mode)
    {
        var component = Component(WithImages("Face", mode), seed: 3);
        component.Update(0.15f);

        component.ShowTextureFlipbookImage(0, "closed");
        component.RestartTextureFlipbook(0);
        Assert.Null(component.GetTextureFlipbookImage(0));
        Assert.Equal(0, component.GetTextureFlipbookFrame(0));
        Assert.True(component.IsTextureFlipbookPlaying(0));

        component.ShowTextureFlipbookImage(0, "closed");
        component.StopTextureFlipbook(0);
        Assert.Equal("closed", component.GetTextureFlipbookImage(0));
        component.RestartTextureFlipbook(0);
        Assert.False(component.IsTextureFlipbookPlaying(0));
    }

    [Fact]
    public void Play_AlsoStartsASequenceThatWasStoppedBeforeAnImageCoveredIt()
    {
        var component = Component(WithImages("Face", TextureFlipbookMode.Loop), seed: 3);
        component.Update(0.15f);
        component.StopTextureFlipbook(0);
        component.ShowTextureFlipbookImage(0, "closed");

        component.PlayTextureFlipbook(0);

        Assert.True(component.IsTextureFlipbookPlaying(0));
        Assert.Equal(1, component.GetTextureFlipbookFrame(0));
    }

    [Theory]
    [InlineData(TextureFlipbookMode.Loop)]
    [InlineData(TextureFlipbookMode.Once)]
    public void AShownImage_OfAFlipbookWithoutFrames_GivesBackTheTextureOfTheModel_OnPlayOrRestart(TextureFlipbookMode mode)
    {
        var component = Component(ImagesOnly("Face", mode));
        var mesh = component.SkinnedMesh.RiggedModel.Meshes[0];

        foreach (bool restart in new[] { false, true })
        {
            component.ShowTextureFlipbookImage(0, "open");
            component.StopTextureFlipbook(0);
            component.Update(1f);
            AssertRegion(component, mesh, new Point(16, 0));

            if (restart)
            {
                component.RestartTextureFlipbook(0);
            }
            else
            {
                component.PlayTextureFlipbook(0);
            }

            Assert.False(component.IsTextureFlipbookPlaying(0));
            Assert.False(component.TryGetTextureFlipbookRegion(mesh, out _, out _));
        }
    }

    [Fact]
    public void AnUnknownImageName_IsRefused_NamingTheKnownOnes_AndChangesNothing()
    {
        var entity = new Entity { Name = "Hero" };
        var component = Component(WithImages("Face", TextureFlipbookMode.Loop));
        component.Name = "Hero mesh";
        entity.RootComponent = component;
        component.ShowTextureFlipbookImage(0, "wide");

        var exception = Assert.Throws<ArgumentException>(() => component.ShowTextureFlipbookImage(0, "angry"));

        foreach (string expected in new[] { "'Hero mesh'", "'Hero'", "'Face'", "'angry'", "closed", "wide" })
        {
            Assert.Contains(expected, exception.Message);
        }

        Assert.Equal("wide", component.GetTextureFlipbookImage(0));
    }

    [Fact]
    public void EyesAndMouth_AndTwoComponents_HoldTheirOwnImages_AndNoHoldIsDrawnWhileHeld()
    {
        var model = Model("Face", "Mouth");
        var eyes = Flipbook("Face", 0.1f, 0.1f, holdMin: 0.1f, holdMax: 0.4f);
        var mouth = ImagesOnly("Mouth", TextureFlipbookMode.Loop);
        var held = new SkinnedMeshComponent { SkinnedMesh = model, TextureFlipbookSeed = 4 };
        var free = new SkinnedMeshComponent { SkinnedMesh = model, TextureFlipbookSeed = 4 };
        foreach (var component in new[] { held, free })
        {
            component.AddTextureFlipbook(eyes);
            component.AddTextureFlipbook(mouth);
        }

        held.ShowTextureFlipbookImage(1, "open");
        held.Update(0.15f);
        free.Update(0.15f);
        Assert.Equal(1, held.GetTextureFlipbookFrame(0));
        Assert.Null(free.GetTextureFlipbookImage(1));

        var still = new SkinnedMeshComponent { SkinnedMesh = model, TextureFlipbookSeed = 4 };
        still.AddTextureFlipbook(WithImages("Face", TextureFlipbookMode.Loop));
        still.ShowTextureFlipbookImage(0, "closed");
        double hold = still.GetTextureFlipbookHoldSeconds(0);
        still.Update(100f);
        Assert.Equal(hold, still.GetTextureFlipbookHoldSeconds(0));
    }

    [Fact]
    public void AReloadedModel_KeepsTheShownImage_AndAModelWithoutTheTextureShowsNothing()
    {
        var component = Component(WithImages("Face", TextureFlipbookMode.Loop));
        component.ShowTextureFlipbookImage(0, "closed");

        component.SkinnedMesh = Model("Face");
        component.Update(0f);
        AssertRegion(component, component.SkinnedMesh.RiggedModel.Meshes[0], new Point(48, 0));

        component.SkinnedMesh = Model("Body");
        Assert.Throws<InvalidDataException>(() => component.Update(0f));
        Assert.Equal("closed", component.GetTextureFlipbookImage(0));
        Assert.False(component.TryGetTextureFlipbookRegion(component.SkinnedMesh.RiggedModel.Meshes[0], out _, out _));
    }

    [Fact]
    public void SetTextureFlipbooks_ShowsTheNewListAtOnce_WithoutAnImageHeld()
    {
        var component = Component(WithImages("Face", TextureFlipbookMode.Loop));
        component.Update(0f);
        component.ShowTextureFlipbookImage(0, "closed");
        var mesh = component.SkinnedMesh.RiggedModel.Meshes[0];

        component.SetTextureFlipbooks(new[] { Flipbook("Face", 1f) });

        Assert.Null(component.GetTextureFlipbookImage(0));
        AssertRegion(component, mesh, new Point(0, 0));
        component.SetTextureFlipbooks(component.TextureFlipbooks);
        Assert.Single(component.TextureFlipbooks);
        component.SetTextureFlipbooks(Array.Empty<SkinnedMeshTextureFlipbook>());
        Assert.False(component.TryGetTextureFlipbookRegion(mesh, out _, out _));
    }

    [Fact]
    public void SetTextureFlipbooks_RefusesATextureTheModelLacks_BeforeItChangesAnything()
    {
        var component = Component(WithImages("Face", TextureFlipbookMode.Loop));
        component.Name = "Hero mesh";
        component.ShowTextureFlipbookImage(0, "closed");

        var exception = Assert.Throws<ArgumentException>(
            () => component.SetTextureFlipbooks(new[] { Flipbook("Face", 1f), Flipbook("Nose", 1f) }));

        Assert.Contains("'Hero mesh'", exception.Message);
        Assert.Contains("'Nose'", exception.Message);
        Assert.Equal("closed", component.GetTextureFlipbookImage(0));
        Assert.Equal(3, component.TextureFlipbooks[0].Frames.Count);
    }

    /// <summary>Frames of 0.1 s at x 0, 16 and 32, and the images "closed" at x 48 and "wide" at x 64.</summary>
    private static SkinnedMeshTextureFlipbook WithImages(string texture, TextureFlipbookMode mode)
        => new(
            texture,
            Source,
            new TextureFlipbookFrame[] { new(new Point(0, 0), 0.1f), new(new Point(16, 0), 0.1f), new(new Point(32, 0), 0.1f) },
            mode,
            holdMinSeconds: 1f,
            holdMaxSeconds: 3f,
            images: new TextureFlipbookImage[] { new("closed", new Point(48, 0)), new("wide", new Point(64, 0)) });

    private static void AssertRegion(SkinnedMeshComponent component, RiggedModel.RiggedModelMesh mesh, Point origin)
    {
        Assert.True(component.TryGetTextureFlipbookRegion(mesh, out var source, out var shown));
        Assert.Equal(Source, source);
        Assert.Equal(origin, shown);
    }

    private static SkinnedMeshTextureFlipbook ImagesOnly(string texture, TextureFlipbookMode mode)
        => new(texture, Source, Array.Empty<TextureFlipbookFrame>(), mode, 1f, 3f,
            images: new[] { new TextureFlipbookImage("open", new Point(16, 0)) });

    private static SkinnedMeshComponent Component(SkinnedMeshTextureFlipbook flipbook, int? seed = null)
    {
        var component = new SkinnedMeshComponent { SkinnedMesh = Model(flipbook.TextureName) };
        if (seed.HasValue)
        {
            component.TextureFlipbookSeed = seed;
        }

        component.AddTextureFlipbook(flipbook);
        return component;
    }

    /// <summary>A flipbook on <see cref="Source"/> whose frame i starts i * 16 texels to the right of the texture origin.</summary>
    private static SkinnedMeshTextureFlipbook Flipbook(
        string texture,
        float firstSeconds,
        float secondSeconds = 0f,
        float thirdSeconds = 0f,
        TextureFlipbookMode mode = TextureFlipbookMode.Loop,
        float holdMin = 0f,
        float holdMax = 0f)
    {
        var frames = new List<TextureFlipbookFrame> { new(new Point(0, 0), firstSeconds) };
        if (secondSeconds > 0f)
        {
            frames.Add(new TextureFlipbookFrame(new Point(16, 0), secondSeconds));
        }

        if (thirdSeconds > 0f)
        {
            frames.Add(new TextureFlipbookFrame(new Point(32, 0), thirdSeconds));
        }

        return new SkinnedMeshTextureFlipbook(texture, Source, frames, mode, holdMin, holdMax);
    }

    /// <summary>A model without skeleton whose meshes have the given texture names.</summary>
    private static SkinnedMesh Model(params string[] textureNames)
    {
        var meshes = new RiggedModel.RiggedModelMesh[textureNames.Length];
        for (int index = 0; index < meshes.Length; index++)
        {
            meshes[index] = new RiggedModel.RiggedModelMesh { TextureName = textureNames[index] };
        }

        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(new RiggedModel { Meshes = meshes });
        return skinnedMesh;
    }

    /// <summary>The node the editor writes for a plain component, with the keys of <paramref name="json"/> added.</summary>
    private static JObject Node(string json)
    {
        var node = SaveComponentNode(new SkinnedMeshComponent());
        foreach (var property in JObject.Parse(json).Properties())
        {
            node[property.Name] = property.Value;
        }

        return node;
    }

    private static JObject SaveComponentNode(SkinnedMeshComponent component)
    {
        var entity = new Entity { Name = "Flipbook", RootComponent = component };
        var entityNode = new JObject();
        EditorEntityJsonSerializer.SaveEntity(entity, entityNode);
        return (JObject)entityNode["root_component"];
    }
}
