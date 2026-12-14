using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// The posed bounds of a skinned mesh follow its skinning palette: the component marks them when the pose changed, so the
/// world moves the entity in its spatial index, and leaves them alone while the pose holds.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class SkinnedMeshComponentBoundsDirtyTests
{
    private const float Step = 0.1f;

    [Fact]
    public void Runtime_RaisesThePoseVersion_OnlyWhenThePaletteChanges()
    {
        using var runtime = new SkinnedMeshAnimationRuntime(LoadSoldier());
        int bindPoseVersion = runtime.PoseVersion;

        runtime.Update(Step);
        Assert.Equal(bindPoseVersion, runtime.PoseVersion);

        Assert.True(runtime.PlayAnimation("Walk", loop: true));
        int walkVersion = runtime.PoseVersion;
        runtime.Update(Step);
        Assert.NotEqual(walkVersion, runtime.PoseVersion);

        runtime.PauseAnimation();
        int pausedVersion = runtime.PoseVersion;
        runtime.Update(Step);
        runtime.Update(Step);
        Assert.Equal(pausedVersion, runtime.PoseVersion);
    }

    [Fact]
    public void AWalkingCharacter_MarksItsBounds_AtEachUpdate()
    {
        var component = CreateComponent();
        component.Update(Step);
        component.ClearBoundingBoxDirtyRecursive();

        Assert.True(component.PlayAnimation("Walk"));
        for (int frame = 0; frame < 3; frame++)
        {
            component.Update(Step);
            Assert.True(component.IsBoundingBoxDirty);
            component.ClearBoundingBoxDirtyRecursive();
        }
    }

    [Fact]
    public void AHeldPose_LeavesTheBoundsUnmarked()
    {
        var component = CreateComponent();
        component.Update(Step);
        component.ClearBoundingBoxDirtyRecursive();

        component.Update(Step);
        component.Update(Step);

        Assert.False(component.IsBoundingBoxDirty);
    }

    [Fact]
    public void APoseChangedBetweenUpdates_IsMarkedAtTheNextUpdate()
    {
        var component = CreateComponent();
        component.PlayAnimation("Walk");
        component.PauseAnimation();
        component.Update(Step);
        component.ClearBoundingBoxDirtyRecursive();

        component.SeekAnimation(0.5f);
        Assert.False(component.IsBoundingBoxDirty);
        component.Update(Step);

        Assert.True(component.IsBoundingBoxDirty);
    }

    [Fact]
    public void ANewModel_MarksTheBounds()
    {
        var component = CreateComponent();
        component.Update(Step);
        component.ClearBoundingBoxDirtyRecursive();

        component.SkinnedMesh = CreateSkinnedMesh();
        component.Update(Step);

        Assert.True(component.IsBoundingBoxDirty);
    }

    private static SkinnedMeshComponent CreateComponent()
    {
        return new SkinnedMeshComponent { SkinnedMesh = CreateSkinnedMesh() };
    }

    private static SkinnedMesh CreateSkinnedMesh()
    {
        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(LoadSoldier());
        return skinnedMesh;
    }

    private static RiggedModel LoadSoldier()
    {
        string path = Path.Combine(FindRepositoryRoot(), "CasaEngine.Demos", "Content", "SkinnedMesh", "Soldier.glb");
        RiggedModel model = new GltfRiggedModelReader().LoadAsset(path);
        Assert.NotNull(model);
        return model;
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
