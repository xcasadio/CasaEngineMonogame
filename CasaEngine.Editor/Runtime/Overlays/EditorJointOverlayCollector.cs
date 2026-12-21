using System.Collections.Generic;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Runtime.Overlays;

/// <summary>What a line of the joint overlay shows, which gives its color (ADR-0354).</summary>
public enum EditorJointLineKind
{
    /// <summary>A bone of the skin, from its parent joint to it.</summary>
    Bone,

    /// <summary>An axis of a point, a joint without skin such as an empty attach node of the glTF.</summary>
    Point,
}

/// <summary>One line of the joint overlay, in world space.</summary>
public readonly record struct EditorJointLine(Vector3 Start, Vector3 End, EditorJointLineKind Kind);

/// <summary>
/// Collects the joints of the skinned models of a world as lines (ADR-0354 D2, D8): for each <see cref="SkinnedMeshComponent"/>
/// of a drawn entity, its logical pose (<see cref="SkinnedMeshComponent.CurrentModelPose"/>, the one the actions read) placed by
/// <see cref="SceneComponent.WorldMatrixWithScale"/>. A bone of the skin is a segment from its parent joint; a point is three
/// short axes along its own axes. Reuses its list: nothing is allocated once the list has grown to the size of the world.
/// </summary>
public sealed class EditorJointOverlayCollector
{
    /// <summary>The length, in world units, of each axis of a point.</summary>
    public const float PointAxisLength = 0.1f;

    private readonly List<EditorJointLine> _lines = [];

    public IReadOnlyList<EditorJointLine> Lines => _lines;

    /// <summary>How many bones of the skin the last collect found.</summary>
    public int BoneCount { get; private set; }

    /// <summary>How many points the last collect found.</summary>
    public int PointCount { get; private set; }

    public IReadOnlyList<EditorJointLine> Collect(World world)
    {
        _lines.Clear();
        BoneCount = 0;
        PointCount = 0;
        if (world == null)
        {
            return _lines;
        }

        var entities = world.Entities;
        for (int index = 0; index < entities.Count; index++)
        {
            CollectEntity(entities[index]);
        }

        return _lines;
    }

    private void CollectEntity(Entity entity)
    {
        // A hidden entity is not drawn: its joints are not shown either, nor those of its children.
        if (entity.ToBeRemoved || !entity.IsVisible)
        {
            return;
        }

        if (entity.RootComponent is SkinnedMeshComponent rootMesh)
        {
            CollectMesh(rootMesh);
        }

        if (entity.Components is IReadOnlyList<EntityComponent> components)
        {
            for (int index = 0; index < components.Count; index++)
            {
                if (components[index] is SkinnedMeshComponent mesh && !ReferenceEquals(mesh, entity.RootComponent))
                {
                    CollectMesh(mesh);
                }
            }
        }

        if (entity.Children is IReadOnlyList<Entity> children)
        {
            for (int index = 0; index < children.Count; index++)
            {
                CollectEntity(children[index]);
            }
        }
    }

    private void CollectMesh(SkinnedMeshComponent mesh)
    {
        SkeletonPoseModel pose = mesh.CurrentModelPose;
        if (pose == null)
        {
            return;
        }

        Matrix world = mesh.WorldMatrixWithScale;
        IReadOnlyList<SkeletonJointDefinition> joints = pose.Skeleton.Joints;
        for (int index = 0; index < joints.Count; index++)
        {
            SkeletonJointDefinition joint = joints[index];
            Matrix jointWorld = pose.GetTransform(index) * world;
            if (joint.SkinPaletteIndex >= 0)
            {
                BoneCount++;
                if (joint.ParentIndex >= 0)
                {
                    Vector3 parent = (pose.GetTransform(joint.ParentIndex) * world).Translation;
                    _lines.Add(new EditorJointLine(parent, jointWorld.Translation, EditorJointLineKind.Bone));
                }

                continue;
            }

            PointCount++;
            AddAxis(jointWorld, Vector3.UnitX);
            AddAxis(jointWorld, Vector3.UnitY);
            AddAxis(jointWorld, Vector3.UnitZ);
        }
    }

    private void AddAxis(in Matrix jointWorld, Vector3 axis)
    {
        Vector3 direction = Vector3.TransformNormal(axis, jointWorld);
        float length = direction.Length();
        if (length <= 0f || !float.IsFinite(length))
        {
            return;
        }

        Vector3 origin = jointWorld.Translation;
        _lines.Add(new EditorJointLine(origin, origin + direction * (PointAxisLength / length), EditorJointLineKind.Point));
    }
}
