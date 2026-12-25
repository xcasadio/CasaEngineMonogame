using CasaEngine.Engine.Physics;
using CasaEngine.Framework.AI.Navigation;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Animation;
using CasaEngine.Tests.Application;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.DebugTools;

/// <summary>The drawings of the engine as tools: what they write, what they give back and what they draw.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EngineDrawToolsTests
{
    private readonly HeadlessGameRig _rig = new(GameplayExecutionPolicies.Runtime);
    private readonly DebugToolRegistry _tools;
    private readonly Line3dRendererComponent _lines;
    private readonly PhysicsDebugViewRendererComponent _physics;
    private readonly Entity _walker = new() { Name = "Walker", RootComponent = new PerspectiveCameraComponent() };
    private readonly Entity _idle = new() { Name = "Idle", RootComponent = new PerspectiveCameraComponent() };
    private readonly Entity _model;

    public EngineDrawToolsTests()
    {
        _lines = new Line3dRendererComponent(_rig.Game);
        _physics = new PhysicsDebugViewRendererComponent(_rig.Game);
        _rig.Set(typeof(CasaEngineGame), "<Line3dRendererComponent>k__BackingField", _lines);
        _rig.Set(typeof(CasaEngineGame), "<PhysicsDebugViewRendererComponent>k__BackingField", _physics);

        var mesh = new SkinnedMeshComponent { SkinnedMesh = AnimationEventSoundPlaybackTests.CreateSkinnedMesh([]) };
        _model = new Entity { Name = "Model", RootComponent = mesh };
        _walker.AddComponent(new NavigationAgentComponent());
        _idle.AddComponent(new NavigationAgentComponent());

        var world = HeadlessGameRig.NewWorld("First", "Camera");
        world.AddEntity(_walker);
        world.AddEntity(_idle);
        world.AddEntity(_model);
        Load(world);

        _tools = _rig.Game.DebugTools;
        _tools.IsEnabled = true;
    }

    private RenderView View => _rig.Manager.GameViews[0];

    private World World => _rig.Manager.CurrentWorld;

    [Fact]
    public void ThePhysicsDrawing_IsTheModeOfTheGame_AndIsGivenBack()
    {
        _physics.DebugMode = PhysicsDebugDrawModes.DrawWireframe;
        Assert.Equal(0, Read("physics.debug_mode").AsChoice());

        Set("physics.debug_mode", DebugToolValue.Choice(2));
        Assert.Equal(PhysicsDebugDrawModes.DrawAabb, _physics.DebugMode);

        _tools.IsEnabled = false;

        Assert.Equal(PhysicsDebugDrawModes.DrawWireframe, _physics.DebugMode);
    }

    [Theory]
    [InlineData("draw.spatial_index")]
    [InlineData("draw.camera_occluders")]
    public void AWorldSetting_ReadsTheWorld_FollowsTheNextOne_AndIsGivenBack(string id)
    {
        bool Of(World world) => id == "draw.spatial_index" ? world.DisplaySpacePartitioning : world.DisplayCameraOccluders;
        var first = World;
        Set(id, DebugToolValue.Toggle(true));
        Assert.True(Of(first));

        var second = HeadlessGameRig.NewWorld("Second", "Camera");
        Load(second);

        Assert.True(Of(second));
        Assert.False(Of(first));
        Assert.True(Read(id).AsBool());

        _tools.IsEnabled = false;

        Assert.False(Of(second));
    }

    [Fact]
    public void AValueTheGameSet_IsReadAndComesBack()
    {
        World.DisplaySpacePartitioning = true;
        Assert.True(Read("draw.spatial_index").AsBool());

        Set("draw.spatial_index", DebugToolValue.Toggle(false));
        Assert.False(World.DisplaySpacePartitioning);
        _rig.Game.ResetEngineDraw();

        Assert.True(World.DisplaySpacePartitioning);
    }

    [Fact]
    public void Navigation_DrawsThePathOfTheAgentThatHasOne()
    {
        var path = new NavigationPath();
        path.Points.Add(Vector3.Zero);
        path.Points.Add(Vector3.UnitX);
        path.Points.Add(Vector3.One);
        typeof(NavigationAgentComponent).GetProperty(nameof(NavigationAgentComponent.CurrentPath))!
            .SetValue(_walker.GetComponent<NavigationAgentComponent>(), path);

        Set("draw.navigation", DebugToolValue.Toggle(true));
        _rig.Game.EngineDraw.RenderForView(View);

        Assert.Equal(2, _lines.PendingLineCount);
    }

    [Fact]
    public void Skeletons_AreDrawnForTheVisibleModelsOnly()
    {
        Set("draw.skeletons", DebugToolValue.Toggle(true));
        _model.IsVisible = false;
        _rig.Game.EngineDraw.RenderForView(View);
        Assert.Equal(0, _lines.PendingLineCount);

        _model.IsVisible = true;
        _rig.Game.EngineDraw.RenderForView(View);

        Assert.True(_lines.PendingLineCount > 0);
    }

    [Fact]
    public void WithTheDrawingsOff_NothingIsDrawnNorAllocated()
    {
        _rig.Game.EngineDraw.Update();
        _rig.Game.EngineDraw.RenderForView(View);
        var view = View;

        var before = AllocationWindow.Start();
        for (int i = 0; i < 100; i++)
        {
            _rig.Game.EngineDraw.Update();
            _rig.Game.EngineDraw.RenderForView(view);
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(0, _lines.PendingLineCount);
    }

    [Fact]
    public void TheLinesOfTheLastFrame_ThatWereLost_AreCounted()
    {
        for (int i = 0; i < Line3dRendererComponent.MaximumLinesPerView + 3; i++)
        {
            _lines.AddLine(Vector3.Zero, Vector3.One, Color.White);
        }

        _lines.Update(HeadlessGameRig.Time());

        Assert.Equal("3", Read("draw.lost_lines").AsText());
    }

    private void Load(World world)
    {
        _rig.Manager.SetWorldToLoad(world);
        _rig.UpdateWorld();
        _rig.Update();
        // What the input component of the game calls each frame, after the world of the frame is loaded.
        _rig.Game.UpdateDebugTools(default, default);
    }

    private void Set(string id, DebugToolValue value)
    {
        var result = _tools.TrySet(Find(id), value);
        Assert.True(result.Succeeded, result.Error);
    }

    private DebugToolValue Read(string id) => _tools.Read(Find(id));

    private DebugTool Find(string id)
    {
        Assert.True(_tools.TryFind(id, out var tool), id);
        return tool;
    }
}
