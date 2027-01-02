using System;
using System.Collections.Generic;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Shaders;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Editor.Runtime.Overlays;

public sealed class EditorParticleWireOverlayRenderer : IDisposable
{
    private const int CircleSegments = 48;
    private const int MaxLineVertices = 8192;
    private const float PointGizmoSize = 0.25f;
    private const float ConeLength = 1.5f;

    private static readonly Color ShapeColor = Color.FromNonPremultiplied(91, 211, 255, 230);
    private static readonly Color BoundsColor = Color.FromNonPremultiplied(255, 210, 91, 190);
    internal static readonly Color ForceColor = new(255, 70, 200, 255);

    /// <summary>The part of the distance to the camera the marks of a force take, so that they keep their size on the screen.</summary>
    private const float ForceSizePerDistance = 0.12f;

    private readonly Vector2[] _circlePoints = new Vector2[CircleSegments];
    private readonly VertexPositionColor[] _vertices = new VertexPositionColor[MaxLineVertices];
    private readonly Effect _effect;
    private int _vertexCount;

    public EditorParticleWireOverlayRenderer(ContentManager content)
    {
        ArgumentNullException.ThrowIfNull(content);

        _effect = content.Load<Effect>("Shaders\\DebugPrimitiveColor").Clone();
        for (int index = 0; index < CircleSegments; index++)
        {
            float angle = MathHelper.TwoPi * index / CircleSegments;
            _circlePoints[index] = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
        }
    }

    public int LastDrawnItemCount { get; private set; }

    public int LastDrawnLineCount { get; private set; }

    public void Draw(GraphicsDevice graphicsDevice, in RenderFrame frame, IReadOnlyList<EditorParticleOverlayItem> particles)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);
        ArgumentNullException.ThrowIfNull(particles);

        _vertexCount = 0;
        LastDrawnItemCount = 0;
        LastDrawnLineCount = 0;

        for (int index = 0; index < particles.Count; index++)
        {
            var particle = particles[index];
            if (!particle.IsSelected)
            {
                continue;
            }

            int beforeVertexCount = _vertexCount;
            AddParticleHelper(in particle);
            if (_vertexCount > beforeVertexCount)
            {
                LastDrawnItemCount++;
            }
        }

        Submit(graphicsDevice, in frame);
    }

    /// <summary>
    /// Draws where a force of the emitter placed by <paramref name="worldMatrix"/> acts (ADR-0439): its centre, its axis when it has
    /// one, and the direction it turns in.
    /// </summary>
    public void DrawForce(GraphicsDevice graphicsDevice, in RenderFrame frame, ForceModule force, Matrix worldMatrix)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);
        ArgumentNullException.ThrowIfNull(force);

        Vector3 center = GetCenter(force, worldMatrix);
        float distance = MathF.Abs(Vector3.Transform(center, frame.View).Z);
        _vertexCount = FillForce(force, worldMatrix, distance * ForceSizePerDistance, _vertices);
        Submit(graphicsDevice, in frame);
    }

    /// <summary>
    /// Writes the lines of a force, two vertices each, and returns how many vertices were written: a cross at the centre, then for a
    /// force around or from an axis the axis with an arrow at its tip, then for a vortex or an orbit a circle with four arrows in the
    /// direction of the mean strength. A directional force has only an arrow from the emitter, the way its mean strength pushes.
    /// Nothing for an axis without a direction.
    /// </summary>
    internal static int FillForce(ForceModule force, Matrix worldMatrix, float size, VertexPositionColor[] vertices)
    {
        int count = 0;
        Vector3 center = GetCenter(force, worldMatrix);
        float cross = size * 0.2f;
        float strength = force.Strength.Min + force.Strength.Max;
        if (force.ForceType == ParticleForceType.Directional)
        {
            Vector3 push = force.GetWorldAxis(worldMatrix) * MathF.Sign(strength);
            if (push.LengthSquared() > 0f)
            {
                Line(center, center + push * size);
                Arrow(center + push * size, push, GetSide(push));
            }

            return count;
        }

        Line(center - Vector3.UnitX * cross, center + Vector3.UnitX * cross);
        Line(center - Vector3.UnitY * cross, center + Vector3.UnitY * cross);
        Line(center - Vector3.UnitZ * cross, center + Vector3.UnitZ * cross);

        bool turns = !force.ReadsFrom;
        worldMatrix.Decompose(out _, out Quaternion rotation, out _);
        Vector3 axis = Vector3.Transform(force.Axis, rotation);
        if ((!turns && force.From == ParticleForceOrigin.Point) || !(axis.LengthSquared() > 0f))
        {
            return count;
        }

        axis.Normalize();
        Vector3 side = GetSide(axis);
        Vector3 other = Vector3.Cross(axis, side);
        Line(center - axis * size, center + axis * size);
        Arrow(center + axis * size, axis, side);

        if (!turns || strength == 0f)
        {
            return count;
        }

        float radius = size * 0.6f;
        for (int index = 0; index < CircleSegments; index++)
        {
            Line(OnCircle(index), OnCircle(index + 1));
        }

        for (int index = 0; index < CircleSegments; index += CircleSegments / 4)
        {
            Vector3 outward = (OnCircle(index) - center) / radius;
            Arrow(OnCircle(index), Vector3.Cross(axis, outward) * MathF.Sign(strength), outward);
        }

        return count;

        Vector3 OnCircle(int index)
        {
            (float sin, float cos) = MathF.SinCos(MathHelper.TwoPi * index / CircleSegments);
            return center + (side * cos + other * sin) * radius;
        }

        void Arrow(Vector3 tip, Vector3 direction, Vector3 across)
        {
            Line(tip, tip + (across * 0.5f - direction) * cross);
            Line(tip, tip - (across * 0.5f + direction) * cross);
        }

        void Line(Vector3 start, Vector3 end)
        {
            vertices[count++] = new VertexPositionColor(start, ForceColor);
            vertices[count++] = new VertexPositionColor(end, ForceColor);
        }
    }

    // A directional force acts everywhere: its mark is on the emitter.
    private static Vector3 GetCenter(ForceModule force, Matrix worldMatrix)
        => force.ForceType == ParticleForceType.Directional ? worldMatrix.Translation : Vector3.Transform(force.Center, worldMatrix);

    private static Vector3 GetSide(Vector3 axis)
        => Vector3.Normalize(Vector3.Cross(axis, MathF.Abs(axis.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX));

    private void Submit(GraphicsDevice graphicsDevice, in RenderFrame frame)
    {
        if (_vertexCount == 0)
        {
            return;
        }

        using var guard = new GraphicsStateGuard(graphicsDevice);

        graphicsDevice.DepthStencilState = DepthStencilState.None;
        graphicsDevice.RasterizerState = RasterizerState.CullNone;
        graphicsDevice.BlendState = BlendState.AlphaBlend;
        graphicsDevice.Indices = null;

        _effect.Parameters[ShaderParameterNames.WorldViewProj]?.SetValue(frame.View * frame.Projection);
        _effect.Parameters[ShaderParameterNames.ColorMultiplier]?.SetValue(Vector4.One);

        int primitiveCount = _vertexCount / 2;
        LastDrawnLineCount += primitiveCount;
        for (int index = 0; index < _effect.CurrentTechnique.Passes.Count; index++)
        {
            _effect.CurrentTechnique.Passes[index].Apply();
            graphicsDevice.DrawUserPrimitives(PrimitiveType.LineList, _vertices, 0, primitiveCount);
        }
    }

    public void Dispose()
    {
        _effect.Dispose();
    }

    private void AddParticleHelper(in EditorParticleOverlayItem particle)
    {
        var emitters = particle.Asset.Emitters;
        for (int emitterIndex = 0; emitterIndex < emitters.Count; emitterIndex++)
        {
            ParticleEmitterDefinition emitter = emitters[emitterIndex];
            if (!emitter.Enabled)
            {
                continue;
            }

            AddEmitterShape(emitter.FindModule<ShapeModule>() is { Enabled: true } shape ? shape : PointShape, particle.WorldMatrix, ShapeColor);
        }

        if (particle.HasBounds)
        {
            AddBoundingBox(particle.Bounds, BoundsColor);
        }
    }

    // What an emitter without a shape module is drawn as. Never changed.
    private static readonly ShapeModule PointShape = new();

    private void AddEmitterShape(ShapeModule shape, Matrix worldMatrix, Color color)
    {
        switch (shape.ShapeType)
        {
            case ParticleShapeType.Circle:
                AddCircle(worldMatrix, Vector3.Zero, Vector3.Right, Vector3.Up, MathF.Max(0.0f, shape.Radius), color);
                break;

            case ParticleShapeType.Box:
                AddBox(worldMatrix, shape.Size, color);
                break;

            case ParticleShapeType.Sphere:
                AddSphere(worldMatrix, MathF.Max(0.0f, shape.Radius), color);
                break;

            case ParticleShapeType.Cone:
                AddCone(worldMatrix, shape, color);
                break;

            case ParticleShapeType.Point:
            default:
                AddPoint(worldMatrix, color);
                break;
        }
    }

    private void AddPoint(Matrix worldMatrix, Color color)
    {
        AddLocalLine(worldMatrix, new Vector3(-PointGizmoSize, 0.0f, 0.0f), new Vector3(PointGizmoSize, 0.0f, 0.0f), color);
        AddLocalLine(worldMatrix, new Vector3(0.0f, -PointGizmoSize, 0.0f), new Vector3(0.0f, PointGizmoSize, 0.0f), color);
        AddLocalLine(worldMatrix, new Vector3(0.0f, 0.0f, -PointGizmoSize), new Vector3(0.0f, 0.0f, PointGizmoSize), color);
    }

    private void AddSphere(Matrix worldMatrix, float radius, Color color)
    {
        AddCircle(worldMatrix, Vector3.Zero, Vector3.Right, Vector3.Up, radius, color);
        AddCircle(worldMatrix, Vector3.Zero, Vector3.Right, Vector3.Forward, radius, color);
        AddCircle(worldMatrix, Vector3.Zero, Vector3.Up, Vector3.Forward, radius, color);
    }

    private void AddCone(Matrix worldMatrix, ShapeModule shape, Color color)
    {
        float length = MathF.Max(ConeLength, shape.Radius);
        float angleRadians = MathHelper.ToRadians(MathHelper.Clamp(shape.AngleDegrees, 0.0f, 80.0f));
        float baseRadius = length * MathF.Tan(angleRadians);
        Vector3 baseCenter = Vector3.Up * length;

        AddCircle(worldMatrix, baseCenter, Vector3.Right, Vector3.Forward, baseRadius, color);
        AddLocalLine(worldMatrix, Vector3.Zero, baseCenter, color);

        int sideStep = CircleSegments / 4;
        for (int index = 0; index < CircleSegments; index += sideStep)
        {
            Vector2 point = _circlePoints[index];
            Vector3 edge = baseCenter + new Vector3(point.X * baseRadius, 0.0f, point.Y * baseRadius);
            AddLocalLine(worldMatrix, Vector3.Zero, edge, color);
        }
    }

    private void AddBox(Matrix worldMatrix, Vector3 size, Color color)
    {
        Vector3 halfSize = new(
            MathF.Max(0.0f, size.X) * 0.5f,
            MathF.Max(0.0f, size.Y) * 0.5f,
            MathF.Max(0.0f, size.Z) * 0.5f);

        Vector3 min = -halfSize;
        Vector3 max = halfSize;
        AddLocalBox(worldMatrix, min, max, color);
    }

    private void AddBoundingBox(BoundingBox bounds, Color color)
    {
        Vector3 min = bounds.Min;
        Vector3 max = bounds.Max;
        AddWorldBox(min, max, color);
    }

    private void AddCircle(Matrix worldMatrix, Vector3 center, Vector3 axisA, Vector3 axisB, float radius, Color color)
    {
        if (radius <= 0.0f)
        {
            AddPoint(worldMatrix, color);
            return;
        }

        for (int index = 0; index < CircleSegments; index++)
        {
            int nextIndex = index + 1;
            if (nextIndex == CircleSegments)
            {
                nextIndex = 0;
            }

            Vector2 point = _circlePoints[index];
            Vector2 nextPoint = _circlePoints[nextIndex];
            Vector3 start = center + (axisA * point.X + axisB * point.Y) * radius;
            Vector3 end = center + (axisA * nextPoint.X + axisB * nextPoint.Y) * radius;
            AddLocalLine(worldMatrix, start, end, color);
        }
    }

    private void AddLocalBox(Matrix worldMatrix, Vector3 min, Vector3 max, Color color)
    {
        Vector3 nearLeftBottom = new(min.X, min.Y, min.Z);
        Vector3 nearRightBottom = new(max.X, min.Y, min.Z);
        Vector3 nearRightTop = new(max.X, max.Y, min.Z);
        Vector3 nearLeftTop = new(min.X, max.Y, min.Z);
        Vector3 farLeftBottom = new(min.X, min.Y, max.Z);
        Vector3 farRightBottom = new(max.X, min.Y, max.Z);
        Vector3 farRightTop = new(max.X, max.Y, max.Z);
        Vector3 farLeftTop = new(min.X, max.Y, max.Z);

        AddLocalLine(worldMatrix, nearLeftBottom, nearRightBottom, color);
        AddLocalLine(worldMatrix, nearRightBottom, nearRightTop, color);
        AddLocalLine(worldMatrix, nearRightTop, nearLeftTop, color);
        AddLocalLine(worldMatrix, nearLeftTop, nearLeftBottom, color);
        AddLocalLine(worldMatrix, farLeftBottom, farRightBottom, color);
        AddLocalLine(worldMatrix, farRightBottom, farRightTop, color);
        AddLocalLine(worldMatrix, farRightTop, farLeftTop, color);
        AddLocalLine(worldMatrix, farLeftTop, farLeftBottom, color);
        AddLocalLine(worldMatrix, nearLeftBottom, farLeftBottom, color);
        AddLocalLine(worldMatrix, nearRightBottom, farRightBottom, color);
        AddLocalLine(worldMatrix, nearRightTop, farRightTop, color);
        AddLocalLine(worldMatrix, nearLeftTop, farLeftTop, color);
    }

    private void AddWorldBox(Vector3 min, Vector3 max, Color color)
    {
        Vector3 nearLeftBottom = new(min.X, min.Y, min.Z);
        Vector3 nearRightBottom = new(max.X, min.Y, min.Z);
        Vector3 nearRightTop = new(max.X, max.Y, min.Z);
        Vector3 nearLeftTop = new(min.X, max.Y, min.Z);
        Vector3 farLeftBottom = new(min.X, min.Y, max.Z);
        Vector3 farRightBottom = new(max.X, min.Y, max.Z);
        Vector3 farRightTop = new(max.X, max.Y, max.Z);
        Vector3 farLeftTop = new(min.X, max.Y, max.Z);

        AddLine(nearLeftBottom, nearRightBottom, color);
        AddLine(nearRightBottom, nearRightTop, color);
        AddLine(nearRightTop, nearLeftTop, color);
        AddLine(nearLeftTop, nearLeftBottom, color);
        AddLine(farLeftBottom, farRightBottom, color);
        AddLine(farRightBottom, farRightTop, color);
        AddLine(farRightTop, farLeftTop, color);
        AddLine(farLeftTop, farLeftBottom, color);
        AddLine(nearLeftBottom, farLeftBottom, color);
        AddLine(nearRightBottom, farRightBottom, color);
        AddLine(nearRightTop, farRightTop, color);
        AddLine(nearLeftTop, farLeftTop, color);
    }

    private void AddLocalLine(Matrix worldMatrix, Vector3 start, Vector3 end, Color color)
        => AddLine(Vector3.Transform(start, worldMatrix), Vector3.Transform(end, worldMatrix), color);

    private void AddLine(Vector3 start, Vector3 end, Color color)
    {
        if (_vertexCount + 2 > _vertices.Length)
        {
            return;
        }

        _vertices[_vertexCount++] = new VertexPositionColor(start, color);
        _vertices[_vertexCount++] = new VertexPositionColor(end, color);
    }
}