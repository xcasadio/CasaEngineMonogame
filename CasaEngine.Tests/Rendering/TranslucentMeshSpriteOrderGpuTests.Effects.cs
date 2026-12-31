using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Captures;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Rendering;

// The particle effects of a view, each sorted as one object (ADR-0590).
public sealed partial class TranslucentMeshSpriteOrderGpuTests
{
    // Without green: a packet without a texture is drawn with a white and magenta placeholder.
    private static readonly Color SmokeColor = new(250, 0, 120);
    private static readonly Color SparkColor = new(30, 0, 250);

    // ---- Effects among themselves ----

    [GpuFact]
    public void TheNearerSystem_IsDrawnOverTheOther_WhateverTheQueuesAndLayersOfTheirEmitters()
    {
        Run(rig =>
        {
            foreach ((int queue, int layer) in new[] { (3000, 0), (3100, 0), (3000, 5) })
            {
                Submit(rig, 0, Quad(SparkColor, 1f));
                Submit(rig, 0, Quad(SmokeColor, -1f, queue, layer));
                AssertNear(SparkColor, rig.Center(rig.Render()), $"far system of queue {queue}, layer {layer}");
            }
        });
    }

    [GpuFact]
    public void InsideASystem_TheQueueAndTheLayerStillComeBeforeTheDistance()
    {
        Run(rig =>
        {
            Submit(rig, 0, Quad(SparkColor, -1f, queue: 3100), Quad(SmokeColor, 1f));
            AssertNear(SparkColor, rig.Center(rig.Render()), "queue");

            Submit(rig, 0, Quad(SparkColor, -1f, layer: 1), Quad(SmokeColor, 1f));
            AssertNear(SparkColor, rig.Center(rig.Render()), "layer");

            Submit(rig, 0, Quad(SparkColor, 1f), Quad(SmokeColor, -1f));
            AssertNear(SparkColor, rig.Center(rig.Render()), "distance");
        });
    }

    // The centres are at z = -1 and z = 1, and the nearest quad of all belongs to the farther system.
    [GpuFact]
    public void TwoSystemsThatCross_AreNotInterleaved()
    {
        Run(rig =>
        {
            Submit(rig, 0, Quad(SmokeColor, 4f), Quad(SmokeColor, -6f));
            Submit(rig, 0, Quad(SparkColor, 0f), Quad(SparkColor, 2f));
            AssertNear(SparkColor, rig.Center(rig.Render()), "the nearer system is drawn whole after the other");
        });
    }

    [GpuFact]
    public void TheDrawOrder_ComesBeforeTheDistance()
    {
        Run(rig =>
        {
            Submit(rig, 1, Quad(SmokeColor, -1f));
            Submit(rig, 0, Quad(SparkColor, 1f));
            AssertNear(SmokeColor, rig.Center(rig.Render()), "draw order 1 behind");

            Submit(rig, 0, Quad(SmokeColor, -1f));
            Submit(rig, -1, Quad(SparkColor, 1f));
            AssertNear(SmokeColor, rig.Center(rig.Render()), "draw order -1 in front");
        });
    }

    [GpuFact]
    public void APublicCall_IsOneObject()
    {
        Run(rig =>
        {
            // One call: the queue orders its packets. One call each: the nearer is over the other.
            rig.Scene.Particles.Submit([Quad(SmokeColor, -1f, queue: 3100), Quad(SparkColor, 1f)]);
            AssertNear(SmokeColor, rig.Center(rig.Render()), "one call");

            rig.Scene.Particles.Submit(Quad(SmokeColor, -1f, queue: 3100));
            rig.Scene.Particles.Submit(Quad(SparkColor, 1f));
            AssertNear(SparkColor, rig.Center(rig.Render()), "two calls");
        });
    }

    [GpuFact]
    public void AnEffectWithACentreThatIsNotFinite_IsDrawnFirst_AndTheOthersKeepTheirOrder()
    {
        Run(rig =>
        {
            ParticleRenderPacket lost = Quad(SmokeColor, 3f);
            lost.Position.X = float.NaN;
            Submit(rig, 0, Quad(SmokeColor, 3f), lost);
            Submit(rig, 0, Quad(SparkColor, -1f));
            AssertNear(SparkColor, rig.Center(rig.Render()), "the quads that have a place are under the others");
        });
    }

    [GpuFact]
    public void AGroupOpenedTwice_IsRefused_AndAnEmptyOneDrawsNothing()
    {
        Run(rig =>
        {
            ParticleRendererComponent particles = rig.Scene.Particles;
            Submit(rig, 0);
            using (particles.OpenGroup(0))
            {
                Assert.Throws<InvalidOperationException>(() =>
                {
                    using var second = particles.OpenGroup(0);
                });
            }

            AssertNear(Background, rig.Center(rig.Render()), "nothing");
        });
    }

    // The effects waiting to be drawn are set aside while an off-screen image is taken (ADR-0568), with the objects they make.
    [GpuFact]
    public void TheEffectsSetAside_KeepTheirOrder()
    {
        Run(rig =>
        {
            Submit(rig, 0, Quad(SparkColor, 1f));
            Submit(rig, 0, Quad(SmokeColor, -1f, queue: 3100));
            IIsolatedSubmissions isolated = rig.Scene.Particles;
            isolated.BeginIsolatedSubmissions();
            Submit(rig, 5, Quad(FilmColor, 0f));
            AssertNear(FilmColor, rig.Center(rig.Render()), "the image");
            isolated.EndIsolatedSubmissions();
            AssertNear(SparkColor, rig.Center(rig.Render()), "the view");
        });
    }

    private static void Submit(Rig rig, int drawOrder, params ParticleRenderPacket[] packets)
    {
        using (rig.Scene.Particles.OpenGroup(drawOrder))
        {
            foreach (ParticleRenderPacket packet in packets)
            {
                rig.Scene.Particles.Submit(in packet);
            }
        }
    }

    /// <summary>An opaque-looking particle of 6 units centred on the view, that tests depth and writes none.</summary>
    private static ParticleRenderPacket Quad(Color color, float z, int queue = 3000, int layer = 0)
    {
        var position = new Vector3(0f, 0f, z);
        return new ParticleRenderPacket
        {
            Position = position,
            Size = new Vector2(6f),
            Color = color,
            Alpha = 1f,
            BlendMode = ParticleBlendMode.Alpha,
            SortMode = ParticleSortMode.Distance,
            FlipbookColumns = 1,
            FlipbookRows = 1,
            DepthTest = true,
            RenderQueue = queue,
            Layer = layer,
            DistanceToCameraSquared = Vector3.DistanceSquared(position, new Vector3(0f, 0f, 10f)),
        };
    }
}
