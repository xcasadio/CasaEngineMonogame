using CasaEngine.Core.Math.Geometry;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Rendering.Models;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Particles.Rendering;

internal sealed class ParticleMeshResources : IDisposable
{
    private static readonly LitDiffuseMaterial Untextured = new() { DiffuseColor = Color.White };
    private readonly AssetHandle<StaticModel> _model;

    internal readonly record struct Part(StaticModelMesh Mesh, Matrix ModelTransform, MaterialBase Source,
        int BaseVertex, int StartIndex, int PrimitiveCount);

    public Part[] Parts { get; }
    public BoundingBox ModelBounds { get; }

    /// <summary>The distance from the origin of the model to the farthest corner of its bounds.</summary>
    public float ModelRadius { get; }
    public StaticModelEffectDraw EffectDraw { get; }

    public ParticleMeshResources(ParticleEmitterDefinition emitter, AssetContentManager assets)
    {
        Guid id = emitter.Renderer.ModelAssetId;
        if (emitter.GetMeshConfigurationError() is { } configurationError)
        {
            throw new InvalidOperationException($"Emitter '{emitter.Name}': {configurationError}");
        }

        try
        {
            _model = assets.Acquire<StaticModel>(id);
            StaticModel model = _model.Asset;
            model.Initialize(assets);
            var parts = new List<Part>();
            BoundingBox bounds = BoundingBoxHelper.Create();
            EffectDraw = new StaticModelEffectDraw
            {
                BlendMode = emitter.Renderer.BlendMode switch
                {
                    ParticleBlendMode.Additive => RiggedMaterialBlendMode.Additive,
                    ParticleBlendMode.Subtractive => RiggedMaterialBlendMode.Subtractive,
                    _ => RiggedMaterialBlendMode.Alpha,
                },
            };
            if (model.RootNode != null)
            {
                AddParts(model.RootNode, model, Matrix.Identity, parts, ref bounds);
            }
            if (parts.Count == 0 || !bounds.Valid())
            {
                throw new InvalidOperationException("The model has no drawable triangle geometry.");
            }

            Parts = parts.ToArray();
            ModelBounds = bounds;
            ModelRadius = Vector3.Max(new Vector3(MathF.Abs(bounds.Min.X), MathF.Abs(bounds.Min.Y), MathF.Abs(bounds.Min.Z)),
                new Vector3(MathF.Abs(bounds.Max.X), MathF.Abs(bounds.Max.Y), MathF.Abs(bounds.Max.Z))).Length();
        }
        catch (Exception exception)
        {
            _model?.Dispose();
            throw new InvalidOperationException($"Emitter '{emitter.Name}': static model {id} cannot be used: {exception.Message}", exception);
        }
    }

    private void AddParts(StaticModelNode node, StaticModel model, Matrix parent, List<Part> parts, ref BoundingBox bounds)
    {
        Matrix transform = node.LocalTransform * parent;
        if (node.MeshIndex != -1)
        {
            if ((uint)node.MeshIndex >= (uint)model.Meshes.Count)
            {
                throw new InvalidOperationException($"Node '{node.Name}' references invalid mesh index {node.MeshIndex}.");
            }

            StaticModelMesh mesh = model.Meshes[node.MeshIndex];
            if (mesh.PrimitiveType != PrimitiveType.TriangleList || mesh.VertexBuffer is not { IsDisposed: false }
                || mesh.IndexBuffer is not { IsDisposed: false } || mesh.IndexBuffer.IndexCount < 3)
            {
                throw new InvalidOperationException($"Mesh '{mesh.Name}' has no usable triangle-list buffers.");
            }

            if (!mesh.HasValidRanges)
            {
                throw new InvalidOperationException($"Mesh '{mesh.Name}' has an index or a range that leaves its buffers.");
            }

            bounds.ExpandBy(new BoundingBox(mesh.Min, mesh.Max).Transform(transform));
            if (mesh.SubMeshes.Count == 0)
            {
                AddPart(mesh, transform, mesh.Material, mesh.MaterialAssetId,
                    0, 0, mesh.IndexBuffer.IndexCount / 3, parts);
            }
            else
            {
                foreach (var subMesh in mesh.SubMeshes)
                {
                    Guid materialId = subMesh.MaterialAssetId != Guid.Empty ? subMesh.MaterialAssetId : mesh.MaterialAssetId;
                    AddPart(mesh, transform, subMesh.Material ?? mesh.Material, materialId,
                        subMesh.VertexOffset, subMesh.IndexStart, subMesh.PrimitiveCount, parts);
                }
            }
        }

        foreach (var child in node.Children)
        {
            AddParts(child, model, transform, parts, ref bounds);
        }
    }

    private void AddPart(StaticModelMesh mesh, Matrix transform, MaterialBase source, Guid materialId,
        int baseVertex, int startIndex, int primitiveCount, List<Part> parts)
    {
        if (source == null || primitiveCount <= 0 || startIndex < 0
            || startIndex + 3L * primitiveCount > mesh.IndexBuffer.IndexCount)
        {
            throw new InvalidOperationException($"Mesh '{mesh.Name}' has no usable material or has an invalid triangle range.");
        }

        if (source is LitDiffuseMaterial { IsMissingStaticModelMaterial: true })
        {
            if (materialId != Guid.Empty || mesh.TextureAssetId != Guid.Empty)
            {
                throw new InvalidOperationException($"Mesh '{mesh.Name}' has an unresolved material or texture reference.");
            }
            source = Untextured;
        }
        if (source is not (LitDiffuseMaterial or LitPbrMaterial or UnlitTextureMaterial))
        {
            throw new InvalidOperationException($"Mesh '{mesh.Name}' uses an unsupported base color material '{source.Name}'.");
        }

        var material = EffectDraw.Resolve(source);
        Guid baseColorId = source switch
        {
            LitDiffuseMaterial diffuse => diffuse.BasColorAssetId,
            LitPbrMaterial pbr => pbr.BaseColorTextureAssetId,
            UnlitTextureMaterial unlit => unlit.BasColorAssetId,
            _ => Guid.Empty,
        };
        if (baseColorId != Guid.Empty && material.BasColor == null)
        {
            throw new InvalidOperationException($"Mesh '{mesh.Name}' has an unresolved base color texture {baseColorId}.");
        }
        if (material.BasColor is { IsDisposed: true })
        {
            throw new InvalidOperationException($"Mesh '{mesh.Name}' has a disposed base color texture.");
        }
        parts.Add(new Part(mesh, transform, source, baseVertex, startIndex, primitiveCount));
    }

    public void Dispose() => _model.Dispose();

    internal static Quaternion EmitterOrientation(Matrix matrix)
    {
        // Keep the emitter's up axis even if an inherited scale skews the other axes.
        Vector3 up = matrix.Up;
        Vector3 right = Vector3.Cross(up, matrix.Backward);
        if (!(up.LengthSquared() > 0f) || !(right.LengthSquared() > 0f))
        {
            return Quaternion.Identity;
        }

        up.Normalize();
        right.Normalize();
        Matrix basis = Matrix.Identity;
        basis.Right = right;
        basis.Up = up;
        basis.Backward = Vector3.Cross(right, up);
        return Quaternion.CreateFromRotationMatrix(basis);
    }

    internal static Quaternion Yaw(float degrees)
        => Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.ToRadians(degrees % 360f));

    internal static Matrix Transform(Vector3 position, Quaternion orientation, float size)
    {
        Matrix result = Matrix.CreateScale(size) * Matrix.CreateFromQuaternion(orientation);
        result.Translation = position;
        return result;
    }
}
