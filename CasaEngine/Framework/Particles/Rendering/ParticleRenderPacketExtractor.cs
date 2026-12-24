using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Particles.Authoring;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Particles.Rendering;

public static class ParticleRenderPacketExtractor
{
    /// <summary>The packets of an instance for a camera at <paramref name="cameraPosition"/> that is not turned.</summary>
    public static int Extract(ParticleRuntimeInstance runtimeInstance, Vector3 cameraPosition, Color colorTint, List<ParticleRenderPacket> destination)
        => Extract(runtimeInstance, cameraPosition, colorTint, Vector3.One, destination);

    /// <summary>As <see cref="Extract(ParticleRuntimeInstance, Vector3, Color, List{ParticleRenderPacket})"/>, each packet carrying <paramref name="colorScale"/> times the intensity of its particle (ADR-0397).</summary>
    internal static int Extract(ParticleRuntimeInstance runtimeInstance, Vector3 cameraPosition, Color colorTint, Vector3 colorScale, List<ParticleRenderPacket> destination)
        => Extract(runtimeInstance, ParticleView.At(cameraPosition), colorTint, colorScale, destination, null);

    /// <summary>The packets of an instance for a view.</summary>
    /// <param name="quads">Where the corners of the quads that are not plain billboards are written (ADR-0409): those of the renderer the packets go to.</param>
    internal static int Extract(ParticleRuntimeInstance runtimeInstance, in ParticleView view, Color colorTint, Vector3 colorScale, List<ParticleRenderPacket> destination, ParticleExplicitQuadBuffer quads)
    {
        ArgumentNullException.ThrowIfNull(runtimeInstance);
        return Extract(runtimeInstance, runtimeInstance.WorldMatrix, in view, colorTint, colorScale, destination, quads);
    }

    /// <summary>
    /// As the overload above, the living particles being placed by <paramref name="worldMatrix"/> instead of the matrix of the
    /// instance, which is neither read nor written: the matrix of one view for an instance several views draw (ADR-0412).
    /// </summary>
    internal static int Extract(ParticleRuntimeInstance runtimeInstance, Matrix worldMatrix, in ParticleView view, Color colorTint, Vector3 colorScale, List<ParticleRenderPacket> destination, ParticleExplicitQuadBuffer quads)
    {
        ArgumentNullException.ThrowIfNull(runtimeInstance);
        ArgumentNullException.ThrowIfNull(destination);

        destination.Clear();
        for (int emitterIndex = 0; emitterIndex < runtimeInstance.Emitters.Length; emitterIndex++)
        {
            ParticleEmitterRuntime emitter = runtimeInstance.Emitters[emitterIndex];
            if (emitter.Trails is { } trails)
            {
                ParticleRibbonExtractor.Extract(emitter, emitterIndex, trails.GetRibbons(emitter.AliveParticleIndices), worldMatrix, in view, colorTint, colorScale, runtimeInstance.CameraOffsetOverride ?? emitter.Definition.Renderer.CameraOffset, destination, quads);
            }
            ExtractEmitter(emitter, emitterIndex, emitter.AliveParticleIndices, emitter.Particles, emitter.MeshStates, emitter.Headings, worldMatrix, in view, colorTint, colorScale, runtimeInstance.CameraOffsetOverride, destination, quads);
        }

        return destination.Count;
    }

    /// <summary>
    /// Extracts the particles kept in <paramref name="snapshot"/> instead of the living ones of the instance, placed by
    /// <paramref name="worldMatrix"/> instead of the matrix of the instance, which is not written (ADR-0378). The emitters, their
    /// definitions and the camera offset are the instance's; the packets come out in the same order as <see cref="Extract(ParticleRuntimeInstance, Vector3, Color, List{ParticleRenderPacket})"/>.
    /// </summary>
    internal static int Extract(ParticleRuntimeInstance runtimeInstance, ParticleRenderSnapshot snapshot, Matrix worldMatrix, in ParticleView view, Color colorTint, Vector3 colorScale, List<ParticleRenderPacket> destination, ParticleExplicitQuadBuffer quads)
    {
        ArgumentNullException.ThrowIfNull(runtimeInstance);
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(destination);

        destination.Clear();
        for (int emitterIndex = 0; emitterIndex < runtimeInstance.Emitters.Length; emitterIndex++)
        {
            ParticleEmitterRuntime emitter = runtimeInstance.Emitters[emitterIndex];
            if (emitter.Trails != null)
            {
                ParticleRibbonExtractor.Extract(emitter, emitterIndex, snapshot.Ribbons(emitterIndex), worldMatrix, in view, colorTint, colorScale, runtimeInstance.CameraOffsetOverride ?? emitter.Definition.Renderer.CameraOffset, destination, quads);
            }
            ExtractEmitter(emitter, emitterIndex, snapshot.AliveParticleIndices(emitterIndex), snapshot.Particles(emitterIndex), snapshot.MeshStates(emitterIndex), snapshot.Headings(emitterIndex), worldMatrix, in view, colorTint, colorScale, runtimeInstance.CameraOffsetOverride, destination, quads);
        }

        return destination.Count;
    }

    private static void ExtractEmitter(ParticleEmitterRuntime emitter, int emitterIndex, ReadOnlySpan<int> aliveParticleIndices, Particle[] particles, ParticleMeshState[] meshStates, ParticleHeading[] headings, Matrix worldMatrix, in ParticleView view, Color colorTint, Vector3 colorScale, float? cameraOffsetOverride, List<ParticleRenderPacket> destination, ParticleExplicitQuadBuffer quads)
    {
        if (emitter.Definition.Trail is { DrawParticle: false })
        {
            return;
        }

        bool localSpace = emitter.Definition.Simulation.SimulationSpace == ParticleSimulationSpace.Local;
        ParticleRendererModule renderer = emitter.Definition.Renderer;
        bool mesh = renderer.RenderMode == ParticleRenderMode.Mesh;
        if (mesh && aliveParticleIndices.Length != 0 && emitter.MeshResources == null)
        {
            throw new InvalidOperationException($"Emitter '{emitter.Definition.Name}': static model {renderer.ModelAssetId} was not prepared for rendering.");
        }
        bool stretched = renderer.RenderMode == ParticleRenderMode.StretchedBillboard;
        if (stretched && aliveParticleIndices.Length != 0 && quads == null)
        {
            throw new InvalidOperationException($"Emitter '{emitter.Definition.Name}': its stretched billboards need the quads of a renderer.");
        }
        Quaternion emitterRotation = mesh && localSpace ? ParticleMeshResources.EmitterOrientation(worldMatrix) : Quaternion.Identity;
        for (int aliveIndex = 0; aliveIndex < aliveParticleIndices.Length; aliveIndex++)
        {
            int particleIndex = aliveParticleIndices[aliveIndex];
            Particle particle = particles[particleIndex];
            if (!particle.IsAlive)
            {
                continue;
            }

            // Local-space particles are stored relative to the instance: the drawn position, the distance to the eye and the
            // camera offset all use the world position (the renderer draws with an identity world).
            Vector3 position = localSpace ? Vector3.Transform(particle.Position, worldMatrix) : particle.Position;
            Vector3 cameraDelta = position - view.CameraPosition;
            float cameraOffset = cameraOffsetOverride ?? renderer.CameraOffset;
            var flipbook = renderer.Flipbook;
            var packet = new ParticleRenderPacket
            {
                MeshResources = emitter.MeshResources,
                MeshOrientation = mesh
                    ? meshStates != null ? ParticleMeshMotion.GetOrientation(in meshStates[particleIndex], in particle, renderer.MeshAlignment, localSpace, emitterRotation,
                        headings?[particleIndex].GetWorldDirection(localSpace, worldMatrix) ?? default, view.CameraRotation)
                    : (localSpace ? Quaternion.Concatenate(ParticleMeshResources.Yaw(particle.MeshYawDegrees), emitterRotation) : particle.WorldMeshOrientation)
                    : default,
                Position = MoveTowardCamera(position, cameraDelta, cameraOffset),
                Size = particle.Size,
                BillboardPivot = renderer.BillboardPivot,
                Rotation = particle.Rotation,
                Color = ApplyTint(particle.Color, particle.Alpha, colorTint),
                Alpha = particle.Alpha * (colorTint.A / 255.0f),
                ColorScale = particle.ColorIntensity * colorScale,
                TextureAssetId = emitter.Definition.Renderer.TextureAssetId,
                FlipbookColumns = flipbook?.Columns ?? 1,
                FlipbookRows = flipbook?.Rows ?? 1,
                FlipbookFrameIndex = particle.FlipbookFrame,
                FlipX = particle.FlipX,
                FlipY = particle.FlipY,
                TextureFilter = renderer.TextureFilter,
                BlendMode = emitter.Definition.Renderer.BlendMode,
                SortMode = emitter.Definition.Renderer.SortMode,
                RenderMode = emitter.Definition.Renderer.RenderMode,
                DepthTest = emitter.Definition.Renderer.DepthTest,
                DepthWrite = emitter.Definition.Renderer.DepthWrite,
                RenderQueue = emitter.Definition.Renderer.RenderQueue,
                Layer = emitter.Definition.Renderer.Layer,
                EmitterIndex = emitterIndex,
                ParticleIndex = particleIndex,
                DistanceToCameraSquared = cameraDelta.LengthSquared(),
            };
            if (stretched)
            {
                ref readonly ParticleHeading heading = ref headings[particleIndex];
                ParticleStretchedQuad.Write(in packet, renderer, heading.GetWorldDirection(localSpace, worldMatrix), heading.GetWorldSpeed(localSpace, worldMatrix),
                    in view, quads.Add(1, out int quad));
                packet.SetExplicitQuads(quad, 1);
                packet.KeepsFallbackTexture = true;
            }

            destination.Add(packet);
        }
    }

    /// <summary>The position moved by <paramref name="offset"/> along the line to the eye (a negative offset moves it away). A particle at the eye does not move.</summary>
    internal static Vector3 MoveTowardCamera(Vector3 position, Vector3 cameraDelta, float offset)
    {
        if (offset == 0.0f)
        {
            return position;
        }

        float distanceSquared = cameraDelta.LengthSquared();
        if (distanceSquared <= 0.000001f)
        {
            return position;
        }

        return position - cameraDelta * (offset / MathF.Sqrt(distanceSquared));
    }

    private static Color ApplyTint(Color particleColor, float particleAlpha, Color colorTint)
    {
        float alpha = MathHelper.Clamp(particleAlpha * (colorTint.A / 255.0f), 0.0f, 1.0f);
        return new Color(
            (byte)(particleColor.R * colorTint.R / 255),
            (byte)(particleColor.G * colorTint.G / 255),
            (byte)(particleColor.B * colorTint.B / 255),
            (byte)(alpha * 255.0f));
    }
}