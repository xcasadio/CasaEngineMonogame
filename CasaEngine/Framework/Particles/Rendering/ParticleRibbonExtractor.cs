using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Runtime;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Particles.Rendering;

/// <summary>Turns the ribbons of the particles of an emitter into packets (ADR-0409): one for each, that draws all its quads.</summary>
internal static class ParticleRibbonExtractor
{
    public static void Extract(ParticleEmitterRuntime emitter, int emitterIndex, in ParticleRibbons ribbons, Matrix worldMatrix, in ParticleView view,
        Color colorTint, Vector3 colorScale, float cameraOffset, List<ParticleRenderPacket> destination, ParticleExplicitQuadBuffer quads)
    {
        if (ribbons.Items.Length == 0)
        {
            return;
        }
        if (quads == null)
        {
            throw new InvalidOperationException($"Emitter '{emitter.Definition.Name}': its ribbons need the quads of a renderer.");
        }

        RibbonModule trail = emitter.Ribbon;
        DrawModule renderer = emitter.Draw;
        bool localSpace = emitter.Definition.SimulationSpace == ParticleSimulationSpace.Local;
        Vector3? widthAxis = trail.Alignment == RibbonAlignment.Axis
            ? DirectionOrZero(Vector3.Transform(trail.WidthAxis, ParticleMeshResources.EmitterOrientation(worldMatrix)))
            : null;

        // The colours of the corners have 8 bits: the strongest intensity of the gradient goes to the packet, its part to the corners.
        float peak = GetPeakIntensity(trail.ColorOverTrail);
        Span<RibbonPoint> buffer = stackalloc RibbonPoint[emitter.Trails.MaxPoints];
        foreach (ref readonly ParticleRibbon ribbon in ribbons.Items)
        {
            int count = emitter.Trails.Read(in ribbon, ribbons.Time, ribbons.Shift, buffer, out float lastSegmentPart);
            if (count < 2)
            {
                continue;
            }

            Vector4 tint = colorTint.ToVector4();
            float intensity = peak;
            if (trail.InheritParticleColor)
            {
                Vector4 particle = ribbon.Color.ToVector4();
                particle.W = ribbon.Alpha;
                tint *= particle;
                intensity *= ribbon.Intensity;
            }

            Span<RibbonPoint> points = buffer[..count];
            float distanceSquared = 0f;
            for (int index = 0; index < count; index++)
            {
                ref RibbonPoint point = ref points[index];
                Vector3 position = localSpace ? Vector3.Transform(point.Position, worldMatrix) : point.Position;
                Vector3 cameraDelta = position - view.CameraPosition;
                if (index == count / 2)
                {
                    distanceSquared = cameraDelta.LengthSquared();
                }

                point.Position = ParticleRenderPacketExtractor.MoveTowardCamera(position, cameraDelta, cameraOffset);
                point.Width = trail.Width * trail.WidthOverTrail.Evaluate(point.Age);
                Vector4 color = trail.ColorOverTrail.Evaluate(point.Age).ToVector4() * tint;
                float part = peak > 0f ? trail.ColorOverTrail.EvaluateIntensity(point.Age) / peak : 1f;
                point.Color = new Color(new Vector4(color.X * part, color.Y * part, color.Z * part, color.W));
            }

            bool repeat = trail.TextureMode == RibbonTextureMode.RepeatPerSegment;
            int first;
            if (trail.Smoothing is { } smoothing)
            {
                if (trail.Jitter > 0f)
                {
                    RibbonGeometry.OrientJittered(points, in view, widthAxis, trail.Jitter);
                }
                points = emitter.Trails.Curve.AsSpan(0, RibbonGeometry.Smooth(points, smoothing, emitter.Trails.Curve));
                count = points.Length;
                RibbonGeometry.Orient(points, in view, widthAxis);
                RibbonGeometry.WriteCurveQuads(points, repeat, quads.Add(count - 1, out first));
            }
            else
            {
                RibbonGeometry.Orient(points, in view, widthAxis);
                RibbonGeometry.WriteQuads(points, repeat, lastSegmentPart, quads.Add(count - 1, out first));
            }
            var packet = new ParticleRenderPacket
            {
                Position = points[count / 2].Position,
                Color = Color.White,
                Alpha = 1f,
                ColorScale = intensity * colorScale,
                TextureAssetId = trail.TextureAssetId,
                FlipbookColumns = 1,
                FlipbookRows = 1,
                BlendMode = renderer.BlendMode,
                SortMode = renderer.SortMode,
                DepthTest = renderer.DepthTest,
                DepthWrite = renderer.DepthWrite,
                RenderQueue = renderer.RenderQueue,
                Layer = renderer.Layer,
                EmitterIndex = emitterIndex,
                ParticleIndex = -1,
                DistanceToCameraSquared = distanceSquared,
            };
            packet.SetExplicitQuads(first, count - 1);
            destination.Add(packet);
        }
    }

    // A parameter may bring a width axis to zero (ADR-0657): the ribbon then has no width, and stays finite.
    private static Vector3 DirectionOrZero(Vector3 axis)
    {
        float lengthSquared = axis.LengthSquared();
        return lengthSquared > 1e-12f ? axis / MathF.Sqrt(lengthSquared) : Vector3.Zero;
    }

    /// <summary>The strongest intensity of a gradient, 1 without a colour key.</summary>
    internal static float GetPeakIntensity(ColorGradient gradient)
    {
        if (gradient.ColorKeys.Count == 0)
        {
            return 1f;
        }

        float peak = 0f;
        for (int index = 0; index < gradient.ColorKeys.Count; index++)
        {
            peak = MathF.Max(peak, gradient.ColorKeys[index].Intensity);
        }

        return peak;
    }
}
