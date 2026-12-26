using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Runtime;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Particles.Rendering;

/// <summary>The quad of a <see cref="ParticleRenderMode.StretchedBillboard"/> particle (ADR-0409).</summary>
internal static class ParticleStretchedQuad
{
    /// <summary>Below this sine of the angle between the motion and the sight, the particle is seen end on.</summary>
    private const float MinimumSine = 1e-4f;

    /// <summary>The length of the quad: the size Y of the particle in <c>length_scale</c>, plus <c>speed_scale</c> seconds of its motion.</summary>
    public static float GetLength(ParticleRendererModule renderer, float sizeY, float speed)
        => sizeY * renderer.LengthScale + speed * renderer.SpeedScale;

    /// <summary>
    /// Writes the four corners of the quad of a packet: its top edge is the front, along <paramref name="direction"/> (of length 1),
    /// and it turns around that axis to face the eye. A particle seen end on is drawn as a plain billboard. The flipbook, the
    /// mirroring and the pivot of the packet are those of a billboard; its rotation is not read.
    /// </summary>
    public static void Write(in ParticleRenderPacket packet, ParticleRendererModule renderer, Vector3 direction, float speed,
        in ParticleView view, Span<VertexPositionColorTexture> vertices)
    {
        float length = GetLength(renderer, packet.Size.Y, speed);
        Vector3 up = direction;
        Vector3 right = Vector3.Cross(direction, view.GetSight(packet.Position));
        float sine = right.Length();
        if (sine > MinimumSine)
        {
            right /= sine;
        }
        else
        {
            right = Vector3.Transform(Vector3.UnitX, view.CameraRotation);
            up = Vector3.Transform(Vector3.UnitY, view.CameraRotation);
            length = packet.Size.Y;
        }

        ParticleRenderPacket quad = packet;
        quad.Size.Y = length;
        quad.Rotation = 0f;
        ParticleRendererComponent.WriteBillboardVertices(in quad, right, up, vertices);
        Color front = Multiply(packet.Color, renderer.StretchFrontColor);
        Color back = Multiply(packet.Color, renderer.StretchBackColor);
        vertices[0].Color = front;
        vertices[1].Color = front;
        vertices[2].Color = back;
        vertices[3].Color = back;
    }

    private static Color Multiply(Color first, Color second)
        => new((byte)(first.R * second.R / 255), (byte)(first.G * second.G / 255), (byte)(first.B * second.B / 255), (byte)(first.A * second.A / 255));
}
