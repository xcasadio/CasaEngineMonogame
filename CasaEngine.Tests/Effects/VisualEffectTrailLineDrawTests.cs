using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>The subtractive blend and the HDR colour of a trail element (ADR-0409), on both colour pipelines of a real device.</summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class VisualEffectTrailLineDrawTests
{
    private const int Size = 32;
    private const float Tolerance = 0.02f;

    // A line along +X on the ground plane, 0.8 m wide, over the pixel (8, 16) of a 2 m wide top view.
    private static EffectTrailComponent Line(RiggedMaterialBlendMode blend, float color)
    {
        var trail = new VisualEffectTrailElement { Mode = VisualEffectTrailMode.Line, Width = 0.8f, SegmentLifetimeSeconds = 100.0, Blend = blend };
        var component = new EffectTrailComponent(trail, new EffectTrailSamples(trail.MaxSamples, trail.SegmentLifetimeSeconds))
        {
            ColorMultiplier = new Vector3(color),
        };
        component.Follow(new Vector3(-0.9f, 0f, 0f), Vector3.Zero, 0.0);
        component.Follow(new Vector3(-0.1f, 0f, 0f), Vector3.Zero, 0.5);
        component.LogicTime = 0.5;
        return component;
    }

    private static Vector3 Draw(EffectTrailComponent component, bool linear, float background)
    {
        Vector3 result = default;
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            var previousTargets = device.GetRenderTargets();
            using var target = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.HalfVector4, DepthFormat.Depth24);
            var renderer = new ParticleRendererComponent(GpuDeviceHost.Instance.Game);
            try
            {
                renderer.Initialize();
                renderer.ReserveExplicitQuads(16);
                var eye = new Vector3(0f, 3f, 0f);
                var frame = new RenderFrame(Matrix.CreateLookAt(eye, Vector3.Zero, Vector3.Forward),
                    Matrix.CreateOrthographic(2f, 2f, 0.1f, 10f), eye, new Rectangle(0, 0, Size, Size));
                frame = frame with { Environment = frame.Environment with { LinearColorActive = linear } };
                device.SetRenderTarget(target);
                device.Clear(new Color(background, background, background, 1f));
                EffectTrailDrawnState drawn = component.ReadLogic();
                Assert.True(component.SubmitLine(renderer, in drawn, new ParticleView(in frame)) > 0);
                renderer.Flush(in frame);
                device.SetRenderTargets(previousTargets);
                var pixels = new Microsoft.Xna.Framework.Graphics.PackedVector.HalfVector4[Size * Size];
                target.GetData(pixels);
                Vector4 value = pixels[16 * Size + 8].ToVector4();
                result = new Vector3(value.X, value.Y, value.Z);
            }
            finally
            {
                device.SetRenderTargets(previousTargets);
                GpuDeviceHost.Instance.Game.Components.Remove(renderer);
                renderer.Dispose();
            }
        });
        return result;
    }

    [GpuTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AColourOfTwo_AddsTwiceTheLightOfAColourOfOne(bool linear)
    {
        float background = Draw(Line(RiggedMaterialBlendMode.Additive, 0f), linear, 0.2f).X;

        float once = Draw(Line(RiggedMaterialBlendMode.Additive, 1f), linear, 0.2f).X - background;
        float twice = Draw(Line(RiggedMaterialBlendMode.Additive, 2f), linear, 0.2f).X - background;

        Assert.InRange(once, 1f - Tolerance, 1f + Tolerance);
        Assert.InRange(twice, 2f - Tolerance, 2f + Tolerance);
    }

    [GpuTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ASubtractiveLine_TakesItsColourAwayFromTheBackground(bool linear)
    {
        float background = Draw(Line(RiggedMaterialBlendMode.Subtractive, 0f), linear, 0.8f).X;

        float after = Draw(Line(RiggedMaterialBlendMode.Subtractive, 0.5f), linear, 0.8f).X;

        float color = linear ? MathF.Pow(0.5f, 2.2f) : 0.5f;
        Assert.InRange(after, background - color - Tolerance, background - color + Tolerance);
    }
}
