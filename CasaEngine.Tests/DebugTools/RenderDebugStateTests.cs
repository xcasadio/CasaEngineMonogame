using CasaEngine.Framework.Application;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Tests.Application;
using Xunit;

namespace CasaEngine.Tests.DebugTools;

/// <summary>The effect switches of the debug tools: what they change on the views, and what they leave alone.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class RenderDebugStateTests
{
    private readonly HeadlessGameRig _rig = new(GameplayExecutionPolicies.Runtime);
    private readonly DebugToolRegistry _tools;

    public RenderDebugStateTests()
    {
        _rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("First", "Camera"));
        _rig.UpdateWorld();
        _rig.Update();
        _tools = _rig.Game.DebugTools;
        _tools.IsEnabled = true;
        World.EnvironmentSettings.Shadows.Enabled = true;
        World.EnvironmentSettings.Fog.Mode = FogMode.Linear;
        World.EnvironmentSettings.MarkDirty();
    }

    private RenderView View => _rig.Manager.GameViews[0];

    private Framework.Scene.World.World World => _rig.Manager.CurrentWorld;

    [Fact]
    public void ASwitch_ChangesNeitherTheWorldNorTheCachedEnvironment()
    {
        Set("render.fog", DebugToolValue.Toggle(false));
        Set("render.shadows", DebugToolValue.Toggle(false));

        Assert.False(Read("render.fog").AsBool());
        Assert.True(World.EnvironmentSettings.Shadows.Enabled);
        Assert.Equal(FogMode.Linear, World.EnvironmentSettings.Fog.Mode);
        var resolved = EnvironmentResolver.Resolve(View);
        Assert.Equal(FogMode.Linear, resolved.FogMode);
        Assert.Equal(FogMode.Off, View.DebugState.Apply(in resolved).FogMode);
        Assert.True(View.DebugState.HideShadows);
    }

    [Theory]
    [InlineData("render.bloom")]
    [InlineData("render.ssao")]
    [InlineData("render.antialiasing")]
    [InlineData("render.tonemap")]
    public void AnEffectTheWorldDoesNotUse_IsUnavailable_AndSaysWhy(string id)
    {
        var result = _tools.TrySet(Find(id), DebugToolValue.Toggle(false));

        Assert.False(result.Succeeded);
        Assert.NotEmpty(result.Error);
        Assert.Null(View.DebugState);
    }

    [Fact]
    public void TheExposureOffset_FollowsTheExposureTheGameAnimates()
    {
        World.EnvironmentSettings.ColorPipeline.Mode = ColorPipelineMode.LinearHdr;
        World.EnvironmentSettings.MarkDirty();
        Set("render.exposure", DebugToolValue.Number(1f));

        foreach (float exposure in new[] { 0.5f, 2f })
        {
            World.EnvironmentSettings.ColorPipeline.Exposure = exposure;
            World.EnvironmentSettings.MarkDirty();
            var resolved = EnvironmentResolver.Resolve(View);

            Assert.Equal(exposure * 2f, View.DebugState.Apply(in resolved).Exposure, 5);
        }
    }

    [Fact]
    public void ANewWorld_GetsTheStateAtTheNextFrame()
    {
        Set("render.fog", DebugToolValue.Toggle(false));
        var first = View;

        _rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("Second", "Camera"));
        _rig.UpdateWorld();
        // What the input component of the game calls each frame, after the world of the frame is loaded.
        _rig.Game.UpdateDebugTools(default, default);

        Assert.NotSame(first, View);
        Assert.NotNull(View.DebugState);
        Assert.True(View.DebugState.HideFog);
    }

    [Fact]
    public void EverythingPutBack_LeavesTheViewsWithoutAState()
    {
        Set("render.fog", DebugToolValue.Toggle(false));
        Set("render.fog", DebugToolValue.Toggle(true));
        Assert.Null(View.DebugState);

        Set("render.shadows", DebugToolValue.Toggle(false));
        Assert.True(_tools.TryRun(Find("render.reset")).Succeeded);
        Assert.Null(View.DebugState);
        Assert.True(Read("render.shadows").AsBool());
    }

    [Fact]
    public void AHiddenFamily_IsAlwaysAvailable_AndComesBackWithTheReset()
    {
        foreach (string id in new[] { "render.sky", "render.opaque", "render.transparent", "render.particles", "render.interface" })
        {
            Set(id, DebugToolValue.Toggle(false));
            Assert.False(Read(id).AsBool(), id);
        }

        Assert.True(View.DebugState is { HideSky: true, HideOpaque: true, HideTransparent: true, HideParticles: true });
        Assert.True(_rig.Game.RenderDebug.HidesInterface);

        Assert.True(_tools.TryRun(Find("render.reset")).Succeeded);

        Assert.Null(View.DebugState);
        Assert.False(_rig.Game.RenderDebug.HidesInterface);
    }

    [Fact]
    public void TheView_ReachesTheViews_AndNormalGivesThemBack()
    {
        Set("render.view", DebugToolValue.Choice(1));
        Assert.Equal(DebugRenderMode.Wireframe, View.DebugState.Mode);

        Set("render.view", DebugToolValue.Choice(0));
        Assert.Null(View.DebugState);
    }

    [Fact]
    public void TheFreeze_NeedsTheFreeCamera_AndIsLiftedWithIt()
    {
        var refused = _tools.TrySet(Find("render.freeze_visible"), DebugToolValue.Toggle(true));
        Assert.False(refused.Succeeded);
        Assert.NotEmpty(refused.Error);

        Set("camera.free", DebugToolValue.Toggle(true));
        Set("render.freeze_visible", DebugToolValue.Toggle(true));
        Assert.True(View.DebugState.FreezeVisible);

        Set("camera.free", DebugToolValue.Toggle(false));
        _rig.Game.UpdateDebugTools(default, default);

        Assert.False(Read("render.freeze_visible").AsBool());
        Assert.Null(View.DebugState);
    }

    [Fact]
    public void UnderTheEditorOutsidePlay_ThePreviewsAreLeftAlone()
    {
        var rig = new HeadlessGameRig(GameplayExecutionPolicies.EditorPreview);
        rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("Edited", "Camera"));
        rig.UpdateWorld();
        rig.Update();
        var preview = HeadlessGameRig.NewView("Preview");
        preview.World = HeadlessGameRig.NewWorld("Preview", "Camera");
        rig.Manager.ViewManager.Add(preview);
        var tools = rig.Game.DebugTools;
        tools.IsEnabled = true;
        Assert.True(tools.TryFind("render.view", out var view));

        Assert.True(tools.TrySet(view, DebugToolValue.Choice(1)).Succeeded);
        rig.Game.UpdateDebugTools(default, default);

        Assert.Null(preview.DebugState);
    }

    [Fact]
    public void TheFreeze_IsLiftedWhenTheWorldChanges()
    {
        Set("camera.free", DebugToolValue.Toggle(true));
        _rig.Game.UpdateDebugTools(default, default);
        Set("render.freeze_visible", DebugToolValue.Toggle(true));
        View.DebugState.FrozenViewProjection = Microsoft.Xna.Framework.Matrix.Identity;

        _rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("Second", "Camera"));
        _rig.UpdateWorld();
        _rig.Game.UpdateDebugTools(default, default);

        Assert.False(Read("render.freeze_visible").AsBool());
        Assert.Null(View.DebugState);
    }

    [Fact]
    public void TheEndOfASession_GivesBackWhatWasSetBeforeIt()
    {
        Set("render.fog", DebugToolValue.Toggle(false));
        _tools.BeginSession();
        var session = new GameSession(_rig.Game);
        Set("render.shadows", DebugToolValue.Toggle(false));

        session.End();

        Assert.False(Read("render.fog").AsBool());
        Assert.True(Read("render.shadows").AsBool());
    }

    [Theory]
    [InlineData("draw.skeletons")]
    [InlineData("draw.navigation")]
    public void TheEndOfASession_GivesBackTheDrawingsSetBeforeIt(string id)
    {
        Set(id, DebugToolValue.Toggle(true));
        _tools.BeginSession();
        var session = new GameSession(_rig.Game);

        session.End();

        Assert.True(Read(id).AsBool());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheEndOfTheSessionOrOfTheTools_GivesTheViewsBack(bool endOfSession)
    {
        _tools.BeginSession();
        Set("render.fog", DebugToolValue.Toggle(false));

        if (endOfSession)
        {
            _tools.EndSession();
        }
        else
        {
            _tools.IsEnabled = false;
        }

        Assert.Null(View.DebugState);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFrame_AllocatesNothing_AtRestAsWithACut(bool cut)
    {
        if (cut)
        {
            Set("render.fog", DebugToolValue.Toggle(false));
        }

        var renderDebug = _rig.Game.RenderDebug;
        renderDebug.Update();

        long before = AllocationWindow.Start();
        for (int i = 0; i < 100; i++)
        {
            renderDebug.Update();
        }

        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
    }

    private DebugTool Find(string id)
    {
        Assert.True(_tools.TryFind(id, out var tool), id);
        return tool;
    }

    private void Set(string id, DebugToolValue value)
    {
        var result = _tools.TrySet(Find(id), value);
        Assert.True(result.Succeeded, result.Error);
    }

    private DebugToolValue Read(string id) => _tools.Read(Find(id));
}
