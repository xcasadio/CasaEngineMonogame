using CasaEngine.EditorServices.Particles;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>The exact text of a particle effect: every key, their order and the keys left out at their default.</summary>
public sealed class ParticleEffectWriterReferenceTests
{
    private static readonly Guid FullEmitterId = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid ChildEmitterId = new("22222222-2222-2222-2222-222222222222");

    [Fact]
    public void AnEffectThatSetsEverything_IsWrittenAsTheReferenceText()
    {
        var asset = new ParticleEffectAsset { Name = "Everything", Seed = 7 };
        asset.Emitters.Add(FullEmitter());
        asset.Emitters.Add(new ParticleEmitterDefinition { Modules = { new RateModule() }, Name = "Child", EmitterId = ChildEmitterId });
        asset.Emitters.Add(new ParticleEmitterDefinition { Modules = { new RateModule() }, Name = "Unlinked" });

        AssertReference("particle-full.json", asset, preserveEditorIds: false);
    }

    [Fact]
    public void AnEffectKeptForTheHistory_IsWrittenAsTheReferenceText()
    {
        var asset = new ParticleEffectAsset { Name = "History" };
        asset.Emitters.Add(new ParticleEmitterDefinition { Modules = { new RateModule() }, EmitterId = ChildEmitterId });

        AssertReference("particle-editor-ids.json", asset, preserveEditorIds: true);
    }

    private static ParticleEmitterDefinition FullEmitter()
    {
        var emitter = new ParticleEmitterDefinition
        {
            Modules = { new RateModule() },
            Name = "Full",
            EmitterId = FullEmitterId,
            Enabled = false,
            Duration = 2.5f,
            Looping = false,
            StartDelay = 0.5f,
            MaxParticles = 64,
        };
        emitter.SubEmitters.Add(new ParticleSubEmitterRule(ParticleEventKind.Death, ChildEmitterId, 3));

        emitter.GetOrAddModule<RateModule>().Rate = 4.5f;
        emitter.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = 0.25f, CountMin = 2, CountMax = 5 });

        emitter.GetOrAddModule<ShapeModule>().ShapeType = (ParticleShapeType)1;
        emitter.GetOrAddModule<ShapeModule>().Size = new Vector3(1.5f, 2f, 2.5f);
        emitter.GetOrAddModule<ShapeModule>().Radius = 3f;
        emitter.GetOrAddModule<ShapeModule>().AngleDegrees = 45f;
        emitter.GetOrAddModule<ShapeModule>().EmitFromShell = true;
        emitter.GetOrAddModule<ShapeModule>().ArcDegrees = 90f;
        emitter.GetOrAddModule<ShapeModule>().RotationDegrees = new Vector3(10f, 20f, 30f);
        emitter.GetOrAddModule<ShapeModule>().DirectionFromAngle = true;

        emitter.FindModule<ParticleModule>().Lifetime = new FloatRange(0.5f, 1.5f);
        emitter.FindModule<ParticleModule>().Speed = new FloatRange(2f, 4f);
        emitter.FindModule<ParticleModule>().Rotation = new FloatRange(5f, 10f);
        emitter.FindModule<ParticleModule>().AngularVelocity = new FloatRange(-5f, 5f);
        emitter.FindModule<ParticleModule>().Size = new Vector2Range(new Vector2(0.5f, 0.25f), new Vector2(1.5f, 2f));
        emitter.GetOrAddModule<AddVelocityModule>().Velocity = new Vector3Range(new Vector3(1f, 2f, 3f), new Vector3(4f, 5f, 6f));
        emitter.FindModule<ParticleModule>().UniformSize = true;
        emitter.GetOrAddModule<MeshRotationModule>().YawDegrees = new DiscreteFloatRange(0f, 90f, 4);
        emitter.GetOrAddModule<MeshRotationModule>().RotationDegrees = new Vector3Range(new Vector3(1f, 1f, 1f), new Vector3(2f, 2f, 2f));
        emitter.GetOrAddModule<MeshRotationModule>().AngularVelocity = new Vector3Range(new Vector3(3f, 3f, 3f), new Vector3(4f, 4f, 4f));
        emitter.GetOrAddModule<AddVelocityModule>().XGrid = new DiscreteFloatRange(1f, 0.5f, 2);
        emitter.GetOrAddModule<AddVelocityModule>().YGrid = new DiscreteFloatRange(2f, 0.5f, 3);
        emitter.GetOrAddModule<AddVelocityModule>().ZGrid = new DiscreteFloatRange(3f, 0.5f, 4);
        var startColor = new ColorGradient();
        startColor.AddColorKey(0f, new Color(1, 2, 3, 4), 2f);
        startColor.AddColorKey(1f, new Color(5, 6, 7, 8));
        startColor.AddAlphaKey(0.5f, 0.25f);
        emitter.FindModule<ParticleModule>().StartColor = startColor;

        emitter.GetOrAddModule<FlipModule>().XProbability = 0.25f;
        emitter.GetOrAddModule<FlipModule>().YProbability = 0.75f;

        emitter.SimulationSpace = (ParticleSimulationSpace)1;
        new ParticleEmitterSettings(emitter).Gravity = new Vector3(1f, -2f, 3f);
        new ParticleEmitterSettings(emitter).GravityScale = 0.5f;
        emitter.GetOrAddModule<DragModule>().Drag = 0.125f;
        emitter.GetOrAddModule<DampingModule>().Damping = new Vector3(0.25f, 0.5f, 0.75f);
        emitter.GetOrAddModule<SizeOverLifeModule>().Curve = FloatCurve.FadeIn();
        emitter.GetOrAddModule<AlphaOverLifeModule>().Curve = FloatCurve.FadeOut();
        emitter.GetOrAddModule<SpeedOverLifeModule>().Curve = FloatCurve.Constant(2f);
        emitter.GetOrAddModule<ColorOverLifeModule>().Gradient = ColorGradient.Constant(new Color(9, 10, 11, 12));
        emitter.GetOrAddModule<MeshRotationModule>().AngularDamping = 0.5f;
        emitter.GetOrAddModule<MeshRotationModule>().AngularVelocityOverLife = FloatCurve.Constant(0.5f);
        emitter.Modules.Add(new AttractionModule
        {
            Center = new Vector3(1f, 2f, 3f),
            Axis = new Vector3(1f, 0f, 0f),
            From = ParticleForceOrigin.Axis,
            Strength = new FloatRange(1f, 2f),
            OverLifetime = FloatCurve.Constant(0.5f),
        });
        emitter.Modules.Add(new VortexModule { From = ParticleForceOrigin.Axis });

        emitter.Modules.Add(new GroundModule
        {
            GroundHeight = 1.5f,
            Restitution = 0.5f,
            TangentialRetention = 0.25f,
            AngularRetention = 0.75f,
            ContactLimit = 3,
            RestSpeed = 0.125f,
            JitterX = new DiscreteFloatRange(1f, 1f, 2),
            JitterY = new DiscreteFloatRange(2f, 1f, 2),
            JitterZ = new DiscreteFloatRange(3f, 1f, 2),
        });

        var renderer = emitter.FindModule<DrawModule>();
        renderer.RenderMode = ParticleRenderMode.Mesh;
        renderer.ModelAssetId = new Guid("33333333-3333-3333-3333-333333333333");
        renderer.MeshAlignment = ParticleMeshAlignment.CameraPlane;
        renderer.TextureAssetId = new Guid("44444444-4444-4444-4444-444444444444");
        emitter.GetOrAddModule<FlipbookModule>().Columns = 4;
        emitter.GetOrAddModule<FlipbookModule>().Rows = 2;
        emitter.GetOrAddModule<FlipbookModule>().FrameCount = 8;
        emitter.GetOrAddModule<FlipbookModule>().RandomStartFrame = true;
        emitter.GetOrAddModule<FlipbookModule>().FramesPerSecond = 12f;
        emitter.GetOrAddModule<FlipbookModule>().FrameOverLifetime = FloatCurve.FadeIn();
        emitter.GetOrAddModule<FlipbookModule>().Animation = ParticleFlipbookAnimation.SingleRow;
        emitter.GetOrAddModule<FlipbookModule>().RowMode = ParticleFlipbookRowMode.Random;
        emitter.GetOrAddModule<FlipbookModule>().Row = 1;
        renderer.BlendMode = ParticleBlendMode.Subtractive;
        renderer.SortMode = (ParticleSortMode)1;
        renderer.DepthTest = false;
        renderer.DepthWrite = true;
        renderer.RenderQueue = 2500;
        renderer.Layer = 2;
        renderer.AlwaysVisible = true;
        renderer.CameraOffset = 0.5f;
        renderer.BillboardPivot = new Vector2(0.25f, -0.5f);
        renderer.LengthScale = 2f;
        renderer.SpeedScale = 0.5f;
        renderer.StretchFrontColor = new Color(13, 14, 15, 16);
        renderer.StretchBackColor = new Color(17, 18, 19, 20);

        emitter.Modules.Add(new RibbonModule
        {
            LifetimeSeconds = 1.5f,
            MinVertexDistance = 0.25f,
            MaxPoints = 32,
            Width = 0.5f,
            WidthOverTrail = FloatCurve.FadeOut(),
            ColorOverTrail = ColorGradient.Constant(new Color(21, 22, 23, 24)),
            TextureAssetId = new Guid("55555555-5555-5555-5555-555555555555"),
            TextureMode = RibbonTextureMode.RepeatPerSegment,
            Alignment = RibbonAlignment.Axis,
            WidthAxis = new Vector3(0f, 0f, 1f),
            Jitter = 0.125f,
            JitterIntervalSeconds = 0.25f,
            InheritParticleColor = false,
            DieWithParticle = false,
            DrawParticle = false,
        });
        return emitter;
    }

    private static void AssertReference(string fixture, ParticleEffectAsset asset, bool preserveEditorIds)
    {
        var node = new JObject();
        ParticleEffectAssetJsonWriter.Save(asset, node, preserveEditorIds);
        string actual = node.ToString().Replace(asset.Id.ToString(), "<id>");

        string expected = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "EditorServices", "Fixtures", fixture));
        Assert.Equal(expected.ReplaceLineEndings("\n"), actual.ReplaceLineEndings("\n"));
    }
}
