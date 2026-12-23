using System.Collections.Generic;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Runtime.Overlays;

/// <summary>What a line of the joint overlay shows, which gives its color (ADR-0381).</summary>
public enum EditorJointLineKind
{
    /// <summary>A skeleton bone, from its parent joint to it.</summary>
    Bone,

    /// <summary>An axis of a point: a joint without skin, such as an empty attach node of the glTF, or a declared attach point (ADR-0395).</summary>
    Point,

    /// <summary>A line of a joint the selection cites, drawn even when the "Joints" button is off (ADR-0381 O4).</summary>
    Highlight,
}

/// <summary>One line of the joint overlay, in world space.</summary>
public readonly record struct EditorJointLine(Vector3 Start, Vector3 End, EditorJointLineKind Kind);

/// <summary>
/// A joint the selection cites, to draw highlighted: the mesh whose logical pose holds it and its index in that skeleton. It is
/// drawn only while that mesh is in the world shown, so a joint of a replaced world or stand-in never is.
/// </summary>
public readonly record struct EditorJointHighlight(SkinnedMeshComponent Mesh, int JointIndex);

/// <summary>
/// Collects the joints of the skinned models of a world as lines (ADR-0381 D2, D8): for each <see cref="SkinnedMeshComponent"/>
/// of a drawn entity, its logical pose (<see cref="SkinnedMeshComponent.CurrentModelPose"/>, the one the actions read) placed by
/// <see cref="SceneComponent.WorldMatrixWithScale"/>. A skeleton bone is a segment from its parent joint; a point is three
/// short axes along its own axes; a joint the selection cites is a larger cross. Reuses its lists: nothing is allocated once the
/// lists have grown to the size of the world.
/// </summary>
public sealed class EditorJointOverlayCollector
{
    /// <summary>The length, in world units, of each axis of a point.</summary>
    public const float PointAxisLength = 0.1f;

    /// <summary>The length, in world units, of each half axis of the cross that marks a highlighted joint.</summary>
    public const float HighlightAxisLength = 0.2f;

    private static readonly EditorJointHighlight[] NoHighlight = [];

    private readonly List<EditorJointLine> _lines = [];
    private readonly List<EditorJointLine> _highlightLines = [];
    private IReadOnlyList<EditorJointHighlight> _highlights = NoHighlight;
    private bool _includeJoints;

    public IReadOnlyList<EditorJointLine> Lines => _lines;

    /// <summary>The lines of the highlighted joints found by the last collect, drawn over <see cref="Lines"/>.</summary>
    public IReadOnlyList<EditorJointLine> HighlightLines => _highlightLines;

    /// <summary>How many highlighted joints the last collect found in the world.</summary>
    public int HighlightCount { get; private set; }

    /// <summary>How many skeleton bones the last collect found.</summary>
    public int BoneCount { get; private set; }

    /// <summary>How many points the last collect found.</summary>
    public int PointCount { get; private set; }

    public IReadOnlyList<EditorJointLine> Collect(World world) => Collect(world, true, NoHighlight);

    /// <summary>
    /// Collects the joints of <paramref name="world"/> when <paramref name="includeJoints"/> is true, and the crosses of the
    /// <paramref name="highlights"/> whose mesh is drawn in it (<see cref="HighlightLines"/>), whether or not the joints are.
    /// </summary>
    public IReadOnlyList<EditorJointLine> Collect(World world, bool includeJoints, IReadOnlyList<EditorJointHighlight> highlights)
    {
        _lines.Clear();
        _highlightLines.Clear();
        BoneCount = 0;
        PointCount = 0;
        HighlightCount = 0;
        _includeJoints = includeJoints;
        _highlights = highlights ?? NoHighlight;
        if (world == null || (!includeJoints && _highlights.Count == 0))
        {
            _highlights = NoHighlight;
            return _lines;
        }

        var entities = world.Entities;
        for (int index = 0; index < entities.Count; index++)
        {
            CollectEntity(entities[index]);
        }

        // The list belongs to the caller: it is not kept past the collect.
        _highlights = NoHighlight;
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
        for (int index = 0; index < _highlights.Count; index++)
        {
            EditorJointHighlight highlight = _highlights[index];
            if (ReferenceEquals(highlight.Mesh, mesh) && (uint)highlight.JointIndex < (uint)joints.Count)
            {
                AddHighlight(pose, world, joints, highlight.JointIndex);
            }
        }

        if (!_includeJoints)
        {
            return;
        }

        for (int index = 0; index < joints.Count; index++)
        {
            SkeletonJointDefinition joint = joints[index];
            Matrix jointWorld = pose.GetTransform(index) * world;
            if (joint.IsSkeletonBone)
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

    // A cross along the three axes of the joint, and for a skeleton bone its segment from its parent.
    private void AddHighlight(SkeletonPoseModel pose, in Matrix world, IReadOnlyList<SkeletonJointDefinition> joints, int index)
    {
        HighlightCount++;
        Matrix jointWorld = pose.GetTransform(index) * world;
        Vector3 origin = jointWorld.Translation;
        AddCrossAxis(jointWorld, origin, Vector3.UnitX);
        AddCrossAxis(jointWorld, origin, Vector3.UnitY);
        AddCrossAxis(jointWorld, origin, Vector3.UnitZ);
        SkeletonJointDefinition joint = joints[index];
        if (joint.IsSkeletonBone && joint.ParentIndex >= 0)
        {
            Vector3 parent = (pose.GetTransform(joint.ParentIndex) * world).Translation;
            _highlightLines.Add(new EditorJointLine(parent, origin, EditorJointLineKind.Highlight));
        }
    }

    private void AddCrossAxis(in Matrix jointWorld, Vector3 origin, Vector3 axis)
    {
        Vector3 direction = Vector3.TransformNormal(axis, jointWorld);
        float length = direction.Length();
        if (length <= 0f || !float.IsFinite(length))
        {
            return;
        }

        Vector3 half = direction * (HighlightAxisLength / length);
        _highlightLines.Add(new EditorJointLine(origin - half, origin + half, EditorJointLineKind.Highlight));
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
