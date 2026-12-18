using System.Reflection;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Effects.Serialization;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.Cutscenes;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace CasaEngine.Tests.Effects;

public sealed class VisualEffectLegacyBaselineTests(ITestOutputHelper output)
{
    private static readonly Guid ModelId = Guid.Parse("9362ae40-4662-4088-b112-b986ad9fa1c9");
    private const float GeometryTolerance = 1e-5f;

    [Fact]
    public void VersionOneKeepsWorldOffsetsAndReadsEachFollowModeAtItsOwnTime()
    {
        var source = JObject.Parse($$"""
            {
              "id": "9362ae40-4662-4088-b112-b986ad9fa1ca", "name": "Legacy anchors",
              "version": 1, "schema_version": 1, "duration_seconds": 2, "seed": 12345,
              "elements": [
                { "type": "mesh", "name": "Followed", "model": "{{ModelId}}",
                  "anchor": { "target": "Actor", "bone": "Hand", "offset": { "x": 0.25, "y": 0.5, "z": -0.75 } } },
                { "type": "mesh", "name": "Fixed", "model": "{{ModelId}}", "start_seconds": 0.25,
                  "anchor": { "target": "Actor", "bone": "Hand", "offset": { "x": 0.25, "y": 0.5, "z": -0.75 }, "follow": false } }
              ]
            }
            """);
        var asset = new VisualEffectAsset();
        asset.Load(source);
        Assert.True(asset.Validate().IsValid);
        Assert.Equal(12345u, asset.Seed);

        var saved = new JObject();
        VisualEffectAssetJsonSerializer.Save(asset, saved);
        Assert.Equal(1, (int)saved["version"]!);
        Assert.Equal(1, (int)saved["schema_version"]!);
        Assert.True(JToken.DeepEquals(source["elements"], saved["elements"]));

        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var info = new AssetInfo(ModelId) { Name = "Marker", FileName = "marker.staticModel" };
        var manager = new AssetContentManager
        {
            RuntimeContext = new EngineRuntimeContext(null, Path.GetTempPath(), id => id == ModelId ? info : null),
        };
        manager.RegisterAssetLoader(typeof(StaticModel), new MarkerLoader());
        typeof(CasaEngineGame).GetField($"<{nameof(CasaEngineGame.AssetContentManager)}>k__BackingField",
            BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(world.Game, manager);
        var actor = PlaySoundAtEntityCutsceneActionTests.AddSkinnedActor(world, "Actor", new Vector3(2, 3, -4));
        actor.LocalScale = new Vector3(2, 3, 4);
        Assert.True(actor.PlayAnimation("Reach", false));
        actor.Update(0.25f);

        var director = world.RuntimeSystems.CreateCutsceneDirector(4);
        int play = director.PlayEffect(asset);
        Assert.True(play > 0, director.LastEffectFailure);
        try
        {
            Entity[] elements = world.Entities.Where(entity => entity.Name.StartsWith("Effect '", StringComparison.Ordinal)).ToArray();
            Assert.Equal(2, elements.Length);
            AssertPosition(0, new Vector3(4.25f, 3.5f, -4.75f), elements[0]);
            Assert.False(elements[1].IsEnabled);

            actor.Update(0.25f);
            director.Step();
            AssertPosition(1, new Vector3(6.25f, 3.5f, -4.75f), elements[0]);
            Assert.True(elements[1].IsEnabled);
            AssertPosition(1, new Vector3(6.25f, 3.5f, -4.75f), elements[1]);

            actor.Update(0.25f);
            director.Step();
            AssertPosition(2, new Vector3(8.25f, 3.5f, -4.75f), elements[0]);
            AssertPosition(2, new Vector3(6.25f, 3.5f, -4.75f), elements[1]);
        }
        finally
        {
            director.StopEffect(play);
        }
    }

    private void AssertPosition(int step, Vector3 expected, Entity element)
    {
        Vector3 actual = element.RootComponent!.LocalPosition;
        Assert.InRange(Vector3.Distance(expected, actual), 0, GeometryTolerance);
        output.WriteLine(FormattableString.Invariant(
            $"Anchor step={step} name={element.Name} pos=({actual.X:R},{actual.Y:R},{actual.Z:R})"));
    }

    private sealed class MarkerLoader : IAssetLoader
    {
        public bool IsFileSupported(string fileName) => true;
        public object LoadAsset(string fileName, AssetContentManager assetContentManager) => new StaticModel();
    }
}
