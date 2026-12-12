using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Rendering;

[Collection(ProjectEnvironmentCollection.Name)]
public class SkinnedMeshBoundsTests
{
    private const int PaletteLength = 4;

    [Fact]
    public void IdentityPalette_GivesTheExtentOfTheVertices()
    {
        var meshes = new[] { Mesh(Vertex(new Vector3(-1, 0, -2), 0), Vertex(new Vector3(3, 5, 1), 1)) };

        BoundingBox bounds = Bounds(meshes, [], Identity(), Matrix.Identity);

        Assert.Equal(new Vector3(-1, 0, -2), bounds.Min);
        Assert.Equal(new Vector3(3, 5, 1), bounds.Max);
    }

    [Fact]
    public void AMovedBone_MovesOnlyTheVerticesItWeighs()
    {
        var meshes = new[] { Mesh(Vertex(new Vector3(0, 0, 0), 0), Vertex(new Vector3(1, 1, 1), 1)) };
        Matrix[] palette = Identity();
        palette[1] = Matrix.CreateTranslation(10, 0, 0);

        BoundingBox bounds = Bounds(meshes, [], palette, Matrix.Identity);

        Assert.Equal(Vector3.Zero, bounds.Min);
        Assert.Equal(new Vector3(11, 1, 1), bounds.Max);
    }

    [Fact]
    public void AScaledPalette_ShrinksTheBindSpaceVertices()
    {
        // A rig whose bones scale centimeter vertices down to meters: the bind-space extent is 100 times the drawn mesh.
        var meshes = new[] { Mesh(Vertex(new Vector3(-50, 0, -20), 0), Vertex(new Vector3(50, 180, 20), 0)) };
        Matrix[] palette = Identity();
        palette[0] = Matrix.CreateScale(0.01f);

        BoundingBox bounds = Bounds(meshes, [], palette, Matrix.Identity);

        AssertNear(new Vector3(-0.5f, 0f, -0.2f), bounds.Min);
        AssertNear(new Vector3(0.5f, 1.8f, 0.2f), bounds.Max);
    }

    [Fact]
    public void ABlendedVertex_StaysInsideTheBoxesOfItsBones()
    {
        var vertex = Vertex(new Vector3(1, 0, 0), 0);
        vertex.BlendIndices = new Vector4(0, 1, 0, 0);
        vertex.BlendWeights = new Vector4(0.5f, 0.5f, 0, 0);
        var meshes = new[] { Mesh(vertex) };
        Matrix[] palette = Identity();
        palette[1] = Matrix.CreateTranslation(0, 4, 0);

        BoundingBox bounds = Bounds(meshes, [], palette, Matrix.Identity);

        // The shader puts the vertex at (1, 2, 0), between (1, 0, 0) and (1, 4, 0).
        Assert.Equal(ContainmentType.Contains, bounds.Contains(new Vector3(1, 2, 0)));
        Assert.Equal(new Vector3(1, 0, 0), bounds.Min);
        Assert.Equal(new Vector3(1, 4, 0), bounds.Max);
    }

    [Fact]
    public void TheWorld_IsAppliedAfterTheBone()
    {
        var meshes = new[] { Mesh(Vertex(new Vector3(1, 0, 0), 0)) };
        Matrix[] palette = Identity();
        palette[0] = Matrix.CreateScale(2f);

        BoundingBox bounds = Bounds(meshes, [], palette, Matrix.CreateTranslation(0, 0, 5));

        Assert.Equal(new Vector3(2, 0, 5), bounds.Min);
        Assert.Equal(new Vector3(2, 0, 5), bounds.Max);
    }

    [Fact]
    public void VerticesWithoutWeight_FollowTheWorldOnly()
    {
        var unweighted = Vertex(new Vector3(0, 3, 0), 0);
        unweighted.BlendWeights = Vector4.Zero;
        var outOfPalette = Vertex(new Vector3(0, -3, 0), PaletteLength + 2);
        var meshes = new[] { Mesh(unweighted, outOfPalette) };
        Matrix[] palette = Identity();
        palette[0] = Matrix.CreateTranslation(100, 0, 0);

        BoundingBox bounds = Bounds(meshes, [], palette, Matrix.Identity);

        Assert.Equal(new Vector3(0, -3, 0), bounds.Min);
        Assert.Equal(new Vector3(0, 3, 0), bounds.Max);
    }

    [Fact]
    public void MorphTargets_WidenTheBoxesByTheirFarthestReach()
    {
        // A target holds absolute positions: the vertex at (10, 0, 0) moves up by 2 and left by 1, up by 1.
        var meshes = new[] { Mesh(Vertex(new Vector3(10, 0, 0), 0)) };
        MorphTarget[] targets =
        [
            new MorphTarget(0, 0, "mesh", "up", 0f, [new Vector3(10, 2, 0)]),
            new MorphTarget(0, 1, "mesh", "left", 0f, [new Vector3(9, 1, 0)]),
            new MorphTarget(1, 0, "other", "far", 0f, [new Vector3(50, 0, 0)]),
        ];

        BoundingBox bounds = Bounds(meshes, targets, Identity(), Matrix.Identity);

        Assert.Equal(new Vector3(9, 0, 0), bounds.Min);
        Assert.Equal(new Vector3(10, 3, 0), bounds.Max);
    }

    [Fact]
    public void AMorphTargetBelowTheVertex_KeepsTheMorphedVertexInside()
    {
        var meshes = new[] { Mesh(Vertex(new Vector3(10, 0, 0), 0)) };
        MorphTarget[] targets = [new MorphTarget(0, 0, "mesh", "shrink", 0f, [new Vector3(5, 0, 0)])];

        BoundingBox bounds = Bounds(meshes, targets, Identity(), Matrix.Identity);

        Assert.Equal(new Vector3(5, 0, 0), bounds.Min);
        Assert.Equal(new Vector3(10, 0, 0), bounds.Max);
    }

    [Fact]
    public void AMeshWithoutVertices_HasNoBoxes()
    {
        var meshes = new[] { new RiggedModel.RiggedModelMesh() };

        SkinnedMeshBounds.JointBox[][] boxes = SkinnedMeshBounds.Build(meshes, [], PaletteLength);

        Assert.Null(boxes[0]);
    }

    [Fact]
    public void TheSoldier_IsBoundedAtItsDrawnSize_InItsBindPoseAndWhileWalking()
    {
        string path = Path.Combine(FindRepositoryRoot(), "CasaEngine.Demos", "Content", "SkinnedMesh", "Soldier.glb");
        RiggedModel model = new GltfRiggedModelReader().LoadAsset(path);
        Assert.NotNull(model);
        using var runtime = new SkinnedMeshAnimationRuntime(model);

        BoundingBox bindPose = PoseBounds(model, runtime);
        AssertHumanSized(bindPose);

        Assert.True(runtime.PlayAnimation("Walk", loop: true));
        runtime.Update(0.4f);
        BoundingBox walking = PoseBounds(model, runtime);
        AssertHumanSized(walking);
        Assert.NotEqual(bindPose, walking);
    }

    private static BoundingBox PoseBounds(RiggedModel model, ISkinnedMeshPoseProvider pose)
    {
        BoundingBox bounds = default;
        bool hasBounds = false;
        for (int meshIndex = 0; meshIndex < model.Meshes.Length; meshIndex++)
        {
            SkinnedMeshBounds.Expand(
                model.GetSkinnedJointBoxes(meshIndex), pose.SkinningPalette, pose.GetMeshNodeTransform(model.Meshes[meshIndex]),
                ref bounds, ref hasBounds);
        }

        Assert.True(hasBounds);
        return bounds;
    }

    private static void AssertHumanSized(BoundingBox bounds)
    {
        Vector3 size = bounds.Max - bounds.Min;
        float height = MathF.Max(size.Y, MathF.Max(size.X, size.Z));
        Assert.InRange(height, 1.4f, 2.4f);
    }

    private static BoundingBox Bounds(RiggedModel.RiggedModelMesh[] meshes, MorphTarget[] targets, Matrix[] palette, Matrix world)
    {
        SkinnedMeshBounds.JointBox[][] boxes = SkinnedMeshBounds.Build(meshes, targets, PaletteLength);
        BoundingBox bounds = default;
        bool hasBounds = false;
        for (int meshIndex = 0; meshIndex < boxes.Length; meshIndex++)
        {
            SkinnedMeshBounds.Expand(boxes[meshIndex], palette, world, ref bounds, ref hasBounds);
        }

        Assert.True(hasBounds);
        return bounds;
    }

    private static RiggedModel.RiggedModelMesh Mesh(params VertexPositionTextureNormalTangentWeights[] vertices)
    {
        return new RiggedModel.RiggedModelMesh { Vertices = vertices };
    }

    private static VertexPositionTextureNormalTangentWeights Vertex(Vector3 position, int bone)
    {
        return new VertexPositionTextureNormalTangentWeights
        {
            Position = position,
            BlendIndices = new Vector4(bone, 0, 0, 0),
            BlendWeights = new Vector4(1, 0, 0, 0),
        };
    }

    private static Matrix[] Identity()
    {
        var palette = new Matrix[PaletteLength];
        for (int i = 0; i < palette.Length; i++)
        {
            palette[i] = Matrix.Identity;
        }

        return palette;
    }

    private static void AssertNear(Vector3 expected, Vector3 actual)
    {
        Assert.Equal(expected.X, actual.X, 4);
        Assert.Equal(expected.Y, actual.Y, 4);
        Assert.Equal(expected.Z, actual.Z, 4);
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "CasaEngine", "Framework")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("repository root not found from " + AppContext.BaseDirectory);
    }
}
