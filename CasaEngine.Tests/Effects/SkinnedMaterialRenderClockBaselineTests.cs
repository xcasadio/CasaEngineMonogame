using System.Globalization;
using System.Reflection;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Cutscenes;
using Microsoft.Xna.Framework;
using Xunit;
using Xunit.Abstractions;
using static CasaEngine.Tests.Effects.VisualEffectRenderClockBaselineTests;

namespace CasaEngine.Tests.Effects;

/// <summary>
/// ADR-0378: a skinned body and its entity without a render clock draw the material values and the visibility its writers
/// posed, as before, bit for bit: a <c>bound_meshes</c> effect and a cutscene that fades, hides and shows. The references
/// were taken by running these scenarios on the engine before the change, then frozen.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class SkinnedMaterialRenderClockBaselineTests(ITestOutputHelper output)
{
    [Fact]
    public void WithoutAClock_ABoundMeshesEffect_DrawsTheSameValues()
    {
        var scene = new MaterialScene();
        CutsceneDirector director = scene.Fixture.World.RuntimeSystems.CreateCutsceneDirector(Rate);
        Assert.True(director.PlayEffect(scene.BoundEffect()) > 0, director.LastEffectFailure);
        var lines = new List<string>();
        for (int step = 0; step <= 9; step++)
        {
            if (step > 0)
            {
                MoveBody(scene.Body, step);
                director.Step();
            }

            scene.Record(lines, step);
        }

        Emit(lines);
        Assert.Equal(BoundMeshesReference, lines);
    }

    [Fact]
    public void WithoutAClock_ACutsceneThatFadesHidesAndShows_DrawsTheSameValues()
    {
        var scene = new MaterialScene();
        CutsceneDirector director = scene.Fixture.World.RuntimeSystems.CreateCutsceneDirector(Rate);
        director.Play(MaterialScene.FadeCutscene());
        var lines = new List<string>();
        for (int step = 0; step <= 12; step++)
        {
            if (step > 0)
            {
                MoveBody(scene.Body, step);
                director.Step();
            }

            scene.Record(lines, step);
        }

        Emit(lines);
        Assert.Equal(CutsceneReference, lines);
    }

    private void Emit(List<string> lines)
    {
        for (int index = 0; index < lines.Count; index++)
        {
            output.WriteLine(lines[index]);
        }
    }

    internal static string Describe(SkinnedMeshRendererComponent.SkinnedMeshInfo info)
        => string.Create(CultureInfo.InvariantCulture,
            $"tc={Bits(info.TintColor)} ta={Bits(info.TintAmount)} b={info.BlendModeOverride?.ToString() ?? "-"} nf={info.UseNearestFadedSurface} o={Bits(info.Opacity)} btc={Bits(info.BaseTintColor)} bta={Bits(info.BaseTintAmount)} l={info.BlendLayering}");

    // Taken on the engine before ADR-0378 (commit d5288dd3c).
    internal static readonly string[] BoundMeshesReference =
    [
        "s0 n=2 visible=True,True",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=Alpha nf=False o=3F666666 btc=3F800000,3F000000,3E800000 bta=00000000 l=AllLayers",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=- nf=False o=3F800000 btc=3F800000,3F800000,3F800000 bta=00000000 l=AllLayers",
        "s1 n=2 visible=True,True",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=Alpha nf=False o=3F4CCCCC btc=3F5DDDDE,3EF77778,3EAEEEEF bta=3E03A83B l=AllLayers",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=- nf=False o=3F800000 btc=3F800000,3F800000,3F800000 bta=00000000 l=AllLayers",
        "s2 n=0 visible=False,False",
        "s3 n=0 visible=False,False",
        "s4 n=2 visible=True,True",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=Additive nf=False o=3EFFFFFF btc=3EEEEEEE,3EDDDDDE,3F1DDDDE bta=3F03A83B l=AllLayers",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=- nf=False o=3F800000 btc=3F800000,3F800000,3F800000 bta=00000000 l=AllLayers",
        "s5 n=2 visible=True,True",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=Additive nf=False o=3ECCCCCC btc=3EAAAAAA,3ED55556,3F355556 bta=3F249249 l=NearestLayer",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=- nf=False o=3F800000 btc=3F800000,3F800000,3F800000 bta=00000000 l=AllLayers",
        "s6 n=2 visible=True,True",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=Additive nf=False o=3E999998 btc=3E4CCCCD,3ECCCCCD,3F4CCCCD bta=3F457C58 l=NearestLayer",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=- nf=False o=3F800000 btc=3F800000,3F800000,3F800000 bta=00000000 l=AllLayers",
        "s7 n=2 visible=True,True",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=Additive nf=False o=3E4CCCCD btc=3E4CCCCD,3ECCCCCD,3F4CCCCD bta=3F666666 l=NearestLayer",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=- nf=False o=3F800000 btc=3F800000,3F800000,3F800000 bta=00000000 l=AllLayers",
        "s8 n=2 visible=True,True",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=- nf=False o=3F800000 btc=3F800000,3F800000,3F800000 bta=00000000 l=AllLayers",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=- nf=False o=3F800000 btc=3F800000,3F800000,3F800000 bta=00000000 l=AllLayers",
        "s9 n=2 visible=True,True",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=- nf=False o=3F800000 btc=3F800000,3F800000,3F800000 bta=00000000 l=AllLayers",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=- nf=False o=3F800000 btc=3F800000,3F800000,3F800000 bta=00000000 l=AllLayers",
    ];

    internal static readonly string[] CutsceneReference =
    [
        "s0 n=2 visible=True,True",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=- nf=False o=3F800000 btc=3F800000,3F800000,3F800000 bta=00000000 l=AllLayers",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=- nf=False o=3F800000 btc=3F800000,3F800000,3F800000 bta=00000000 l=AllLayers",
        "s1 n=2 visible=True,True",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=Additive nf=False o=3F800000 btc=3F800000,3F800000,3F800000 bta=00000000 l=NearestLayer",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=- nf=False o=3F800000 btc=3F800000,3F800000,3F800000 bta=00000000 l=AllLayers",
        "s2 n=2 visible=True,True",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=Additive nf=False o=3F400000 btc=3F800000,3F800000,3F800000 bta=00000000 l=NearestLayer",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=- nf=False o=3F800000 btc=3F800000,3F800000,3F800000 bta=00000000 l=AllLayers",
        "s3 n=2 visible=True,True",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=Additive nf=False o=3F000000 btc=3F800000,3F800000,3F800000 bta=00000000 l=NearestLayer",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=- nf=False o=3F800000 btc=3F800000,3F800000,3F800000 bta=00000000 l=AllLayers",
        "s4 n=0 visible=False,False",
        "s5 n=0 visible=False,False",
        "s6 n=2 visible=True,True",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=Alpha nf=False o=3E800000 btc=3F800000,3F800000,3F800000 bta=00000000 l=NearestLayer",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=- nf=False o=3F800000 btc=3F800000,3F800000,3F800000 bta=00000000 l=AllLayers",
        "s7 n=2 visible=True,True",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=Alpha nf=False o=3F000000 btc=3F800000,3F800000,3F800000 bta=00000000 l=NearestLayer",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=- nf=False o=3F800000 btc=3F800000,3F800000,3F800000 bta=00000000 l=AllLayers",
        "s8 n=2 visible=True,True",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=Alpha nf=False o=3F400000 btc=3F800000,3F800000,3F800000 bta=00000000 l=NearestLayer",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=- nf=False o=3F800000 btc=3F800000,3F800000,3F800000 bta=00000000 l=AllLayers",
        "s9 n=2 visible=True,True",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=- nf=False o=3F800000 btc=3F800000,3F800000,3F800000 bta=00000000 l=AllLayers",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=- nf=False o=3F800000 btc=3F800000,3F800000,3F800000 bta=00000000 l=AllLayers",
        "s10 n=2 visible=True,True",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=- nf=False o=3F800000 btc=3F800000,3F800000,3F800000 bta=00000000 l=AllLayers",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=- nf=False o=3F800000 btc=3F800000,3F800000,3F800000 bta=00000000 l=AllLayers",
        "s11 n=2 visible=True,True",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=- nf=False o=3F800000 btc=3F800000,3F800000,3F800000 bta=00000000 l=AllLayers",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=- nf=False o=3F800000 btc=3F800000,3F800000,3F800000 bta=00000000 l=AllLayers",
        "s12 n=2 visible=True,True",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=- nf=False o=3F800000 btc=3F800000,3F800000,3F800000 bta=00000000 l=AllLayers",
        "tc=3F800000,3F800000,3F800000 ta=00000000 b=- nf=False o=3F800000 btc=3F800000,3F800000,3F800000 bta=00000000 l=AllLayers",
    ];

    /// <summary>
    /// The body of the baseline with a child entity that has its own skinned mesh, both drawn into a renderer whose submissions
    /// are read back in their order.
    /// </summary>
    internal sealed class MaterialScene
    {
        private static readonly FieldInfo MeshInfos = typeof(SkinnedMeshRendererComponent).GetField("_meshInfos", BindingFlags.Instance | BindingFlags.NonPublic)!;
        private static readonly FieldInfo SubmissionRenderer = typeof(SkinnedMeshComponent).GetField("_skinnedMeshRendererComponent", BindingFlags.Instance | BindingFlags.NonPublic)!;

        public MaterialScene()
        {
            Fixture = new BaselineFixture();
            Body = new SkinnedMeshComponent { SkinnedMesh = PlaySoundAtEntityCutsceneActionTests.CreateSkinnedMesh(), LocalPosition = new Vector3(1f, 2f, 3f) };
            var body = new Entity { Name = "Body", RootComponent = Body };
            Child = new SkinnedMeshComponent { SkinnedMesh = PlaySoundAtEntityCutsceneActionTests.CreateSkinnedMesh() };
            body.AddChild(new Entity { Name = "Child", RootComponent = Child });
            Fixture.World.AddRuntimeEntityImmediate(body);
            Assert.True(Body.PlayAnimation("Reach", false));
            if (typeof(Game).GetField("_services", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(Fixture.Game) == null)
            {
                typeof(Game).GetField("_services", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(Fixture.Game, new GameServiceContainer());
            }

            Renderer = new SkinnedMeshRendererComponent(Fixture.Game);
            SubmissionRenderer.SetValue(Body, Renderer);
            SubmissionRenderer.SetValue(Child, Renderer);
            Assert.True(Body.Owner.IsActiveInWorld);
            Assert.True(Child.Owner!.IsActiveInWorld);
        }

        public BaselineFixture Fixture { get; }

        public SkinnedMeshComponent Body { get; }

        public SkinnedMeshComponent Child { get; }

        public SkinnedMeshRendererComponent Renderer { get; }

        /// <summary>A bound_meshes effect on the body: every material track and the visible track, restored at its end.</summary>
        public VisualEffectAsset BoundEffect()
        {
            var bound = new VisualEffectBoundMeshesElement { Target = "Body" };
            bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Opacity, BaselineFixture.Number(EffectTrackInterpolation.Linear, (0.0, 0.9f), (7.0 / Rate, 0.2f))));
            bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.TintColor, BaselineFixture.Vector(EffectTrackKind.Color, (0.0, new Vector4(1f, 0.5f, 0.25f, 1f)), (6.0 / Rate, new Vector4(0.2f, 0.4f, 0.8f, 1f)))));
            bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.TintAmount, BaselineFixture.Number(EffectTrackInterpolation.Linear, (0.0, 0f), (7.0 / Rate, 0.9f))));
            var blend = new EffectTrack(EffectTrackKind.Enum, EffectTrackInterpolation.Step);
            blend.AddEnumKey(0.0, (int)RiggedMaterialBlendMode.Alpha);
            blend.AddEnumKey(3.0 / Rate, (int)RiggedMaterialBlendMode.Additive);
            bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Blend, blend));
            var layering = new EffectTrack(EffectTrackKind.Enum, EffectTrackInterpolation.Step);
            layering.AddEnumKey(0.0, (int)SkinnedBlendLayering.AllLayers);
            layering.AddEnumKey(5.0 / Rate, (int)SkinnedBlendLayering.NearestLayer);
            bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Layering, layering));
            bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Visible, BaselineFixture.Boolean((0.0, true), (2.0 / Rate, false), (4.0 / Rate, true))));
            var effect = new VisualEffectAsset { Name = "bound-baseline", DurationSeconds = 8.0 / Rate };
            effect.Elements.Add(bound);
            return effect;
        }

        /// <summary>Fades the body to 0.25 over three steps, hides it, waits two steps, shows it and fades it back to 1.</summary>
        public static CutsceneAsset FadeCutscene()
        {
            var sequence = new SequenceCutsceneActionData();
            sequence.Actions.Add(new FadeEntityCutsceneActionData { EntityName = "Body", Opacity = 0.25f, Seconds = 3f / Rate, Blend = RiggedMaterialBlendMode.Additive });
            sequence.Actions.Add(new SetVisibleCutsceneActionData { EntityName = "Body", Visible = false });
            sequence.Actions.Add(new WaitCutsceneActionData { Seconds = 2f / Rate });
            sequence.Actions.Add(new SetVisibleCutsceneActionData { EntityName = "Body", Visible = true });
            sequence.Actions.Add(new FadeEntityCutsceneActionData { EntityName = "Body", Opacity = 1f, Seconds = 3f / Rate });
            return new CutsceneAsset { Name = "fade-baseline", RootAction = sequence };
        }

        /// <summary>Draws the entity of the body (its child follows) and records what the renderer received, in its order.</summary>
        public void Record(List<string> lines, int step, Action draw = null)
        {
            var queue = (List<SkinnedMeshRendererComponent.SkinnedMeshInfo>)MeshInfos.GetValue(Renderer)!;
            queue.Clear();
            (draw ?? (() => Body.Owner!.Draw(0f)))();
            lines.Add(string.Create(CultureInfo.InvariantCulture, $"s{step} n={queue.Count} visible={Body.Owner!.IsVisibleInHierarchy},{Child.Owner!.IsVisibleInHierarchy}"));
            for (int index = 0; index < queue.Count; index++)
            {
                lines.Add(Describe(queue[index]));
            }

            queue.Clear();
        }
    }
}
