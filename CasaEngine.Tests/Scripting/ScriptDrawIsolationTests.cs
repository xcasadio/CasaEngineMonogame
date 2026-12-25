using CasaEngine.Core.Logging;
using CasaEngine.Editor;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scripting;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Scripting;

/// <summary>A script the rebuilt world makes from its class name, as a project script: that takes a top-level type.</summary>
public sealed class ReloadedScriptDrawFixture : GameplayProxy
{
    public static bool IsBroken;
    public static int DrawCount;

    public override void Draw()
    {
        DrawCount++;
        if (IsBroken)
        {
            throw new InvalidOperationException("broken project script");
        }
    }

    public override void InitializeWithWorld(World world) { }
    public override void Update(float elapsedTime) { }
    public override void OnHit(Collision collision) { }
    public override void OnHitEnded(Collision collision) { }
    public override void OnBeginPlay(World world) { }
    public override void OnEndPlay(World world) { }
    public override ReloadedScriptDrawFixture Clone() => new();
}

/// <summary>
/// ADR-0516: while a world is edited, a script that throws in its draw is no longer drawn, the rest of the scene is, and the
/// error is logged once. A play session and a game let the exception out as before. The logs are global state.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ScriptDrawIsolationTests : IDisposable
{
    private readonly ErrorLogger _logger = new();

    public ScriptDrawIsolationTests() => Logs.AddLogger(_logger);

    public void Dispose() => Logs.Close();

    private sealed class Script : GameplayProxy
    {
        public Action OnDraw = () => { };
        public int DrawCount;

        public override void Draw()
        {
            DrawCount++;
            OnDraw();
        }

        public override void InitializeWithWorld(World world) { }
        public override void Update(float elapsedTime) { }
        public override void OnHit(Collision collision) { }
        public override void OnHitEnded(Collision collision) { }
        public override void OnBeginPlay(World world) { }
        public override void OnEndPlay(World world) { }
        public override Script Clone() => new() { OnDraw = OnDraw };
    }

    private sealed class ErrorLogger : ILogger
    {
        public List<string> Errors { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) { }
        public void WriteError(string msg) => Errors.Add(msg);
    }

    private static void Broken() => throw new InvalidOperationException("broken script");

    private static (WorldVideoHarness Harness, Entity Entity, Script Script) NewScene(
        GameplayExecutionPolicy policy, Action onDraw, GraphicsDevice device = null)
    {
        var harness = new WorldVideoHarness(null, device);
        harness.Game.ExecutionPolicy = policy;
        var script = new Script { OnDraw = onDraw };
        var entity = new Entity { Name = "Lamp" };
        entity.SetGameplayProxy(script);
        harness.AddToWorld(entity);
        return (harness, entity, script);
    }

    public static TheoryData<bool> EditPolicies() => new() { false, true };

    [Theory]
    [MemberData(nameof(EditPolicies))]
    public void WhileEditing_TheFailingScriptIsNotDrawnAgain_TheOthersAre_AndTheErrorIsLoggedOnce(bool livePreview)
    {
        var policy = livePreview ? GameplayExecutionPolicies.EditorLivePreview : GameplayExecutionPolicies.EditorPreview;
        var harness = new WorldVideoHarness(null);
        harness.Game.ExecutionPolicy = policy;
        var broken = new Script { OnDraw = Broken };
        var entity = new Entity { Name = "Lamp" };
        entity.SetGameplayProxy(broken);
        var child = new Script { OnDraw = Broken };
        var childEntity = new Entity { Name = "Bulb" };
        childEntity.SetGameplayProxy(child);
        entity.AddChild(childEntity);
        harness.AddToWorld(entity);
        var sibling = new Script();
        var siblingEntity = new Entity { Name = "Chair" };
        siblingEntity.SetGameplayProxy(sibling);
        harness.AddToWorld(siblingEntity);

        for (int frame = 0; frame < 3; frame++)
        {
            entity.Draw(0f);
            siblingEntity.Draw(0f);
        }

        Assert.Equal(1, broken.DrawCount);
        Assert.Equal(1, child.DrawCount);
        Assert.Equal(3, sibling.DrawCount);
        Assert.Equal(2, _logger.Errors.Count);
        string error = _logger.Errors.Single(message => message.Contains("'Lamp'"));
        Assert.Contains(typeof(Script).FullName!, error);
        Assert.Contains("broken script", error);
        Assert.Contains(nameof(Broken), error);
    }

    [Fact]
    public void InPlayAndInAGame_TheExceptionPropagates_EvenForAScriptDisabledWhileEditing()
    {
        var (harness, entity, script) = NewScene(GameplayExecutionPolicies.EditorPreview, Broken);
        entity.Draw(0f);

        foreach (var policy in new[]
        {
            GameplayExecutionPolicies.Runtime,
            GameplayExecutionPolicies.EditorSimulation,
            GameplayExecutionPolicies.EditorFullGame,
        })
        {
            harness.Game.ExecutionPolicy = policy;
            Assert.Throws<InvalidOperationException>(() => entity.Draw(0f));
        }

        // Back to editing, as after a play session: the edited entity is the same, its script stays disabled.
        harness.Game.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;
        int drawn = script.DrawCount;
        entity.Draw(0f);

        Assert.Equal(drawn, script.DrawCount);
        Assert.Single(_logger.Errors);
    }

    [Fact]
    public void ANewScriptInstance_AsAfterACompilation_IsDrawnAgain()
    {
        var (_, entity, _) = NewScene(GameplayExecutionPolicies.EditorPreview, Broken);
        entity.Draw(0f);

        // The copy the reload of the scripts makes of the world starts enabled.
        Assert.False(entity.Clone().IsGameplayProxyDrawDisabled);

        var rebuilt = new Script();
        entity.SetGameplayProxy(rebuilt);
        entity.Draw(0f);

        Assert.Equal(1, rebuilt.DrawCount);
    }

    [Fact]
    public void TheWorldRebuiltByAScriptReload_DrawsTheScriptAgain_AndTellsOnceMoreWhenItStillFails()
    {
        // The rebuilt world makes its script from the class name, as for a project script.
        ElementFactory.RegisterScriptAssembly(typeof(ReloadedScriptDrawFixture).Assembly);
        // A world reads its entities only once a catalogue is loaded, here an empty one.
        string catalog = Path.GetTempFileName();
        File.WriteAllText(catalog, "{}");
        AssetCatalog.Load(catalog);
        var rig = new HeadlessGameRig(GameplayExecutionPolicies.EditorPreview);
        var world = new World { Name = "edited", FileName = "edited.world" };
        world.LoadContent(rig.Game);
        EditorWorldEditingService.AddEntity(world, new Entity { Name = "Lamp", GameplayProxyClassName = typeof(ReloadedScriptDrawFixture).FullName });
        rig.Manager.RestoreWorld(world);
        rig.UpdateWorld();
        ReloadedScriptDrawFixture.IsBroken = true;
        ReloadedScriptDrawFixture.DrawCount = 0;
        try
        {
            DrawThreeFrames();
            Assert.Equal(1, ReloadedScriptDrawFixture.DrawCount);
            Assert.Single(_logger.Errors);

            // Compiled again, still broken: drawn once more, and told once more.
            Reload();
            DrawThreeFrames();
            Assert.Equal(2, ReloadedScriptDrawFixture.DrawCount);
            Assert.Equal(2, _logger.Errors.Count);

            // Compiled again, repaired: drawn at every frame.
            ReloadedScriptDrawFixture.IsBroken = false;
            Reload();
            DrawThreeFrames();
            Assert.Equal(5, ReloadedScriptDrawFixture.DrawCount);
            Assert.Equal(2, _logger.Errors.Count);
        }
        finally
        {
            ReloadedScriptDrawFixture.IsBroken = false;
            rig.Manager.CurrentWorld?.Clear();
            ElementFactory.UnregisterScriptAssembly(typeof(ReloadedScriptDrawFixture).Assembly);
            AssetCatalog.ClearInternal();
            File.Delete(catalog);
        }

        void Reload()
        {
            var previous = rig.Manager.CurrentWorld;
            GameEditor.PrepareWorldsForScriptReload(rig.Manager, () => { });
            Assert.NotSame(previous, rig.Manager.CurrentWorld);
            // The manager loads the rebuilt world at its next update.
            rig.UpdateWorld();
        }

        void DrawThreeFrames()
        {
            var entity = Assert.Single(rig.Manager.CurrentWorld.Entities);
            for (int frame = 0; frame < 3; frame++)
            {
                entity.Draw(0f);
            }
        }
    }

    [GpuFact]
    public void AScriptThatDoesNotFail_AllocatesNothingPerFrame()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var spriteBatch = new SpriteBatch(device);
            using var target = new RenderTarget2D(device, 64, 64);
            var (harness, entity, _) = NewScene(GameplayExecutionPolicies.EditorPreview, () => { }, device);
            harness.Game.SpriteBatch = spriteBatch;
            try
            {
                device.SetRenderTarget(target);
                for (int frame = 0; frame < 3; frame++)
                {
                    entity.Draw(0f);
                }

                long before = AllocationWindow.Start();
                for (int frame = 0; frame < 100; frame++)
                {
                    entity.Draw(0f);
                }

                Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
            }
            finally
            {
                device.SetRenderTarget(null);
            }
        });
    }

    [GpuFact]
    public void TheStateTheScriptLeftOpen_IsRestored_AndTheSharedSpriteBatchCanBeginAgain()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var spriteBatch = new SpriteBatch(device);
            using var before = new RenderTarget2D(device, 64, 64);
            using var left = new RenderTarget2D(device, 16, 16);
            var (harness, entity, _) = NewScene(GameplayExecutionPolicies.EditorPreview, () =>
            {
                device.SetRenderTarget(left);
                spriteBatch.Begin(SpriteSortMode.Immediate);
                device.BlendState = BlendState.Additive;
                device.BlendFactor = Color.Red;
                device.DepthStencilState = DepthStencilState.None;
                device.RasterizerState = RasterizerState.CullNone;
                device.SamplerStates[0] = SamplerState.PointClamp;
                device.SamplerStates[5] = SamplerState.PointWrap;
                device.ScissorRectangle = new Rectangle(1, 2, 3, 4);
                device.Viewport = new Viewport(1, 2, 3, 4);
                Broken();
            }, device);
            harness.Game.SpriteBatch = spriteBatch;

            device.SetRenderTarget(before);
            device.Viewport = new Viewport(8, 8, 32, 32);
            device.ScissorRectangle = new Rectangle(4, 4, 40, 40);
            device.BlendState = BlendState.AlphaBlend;
            device.BlendFactor = Color.White;
            device.DepthStencilState = DepthStencilState.Default;
            device.RasterizerState = RasterizerState.CullClockwise;
            device.SamplerStates[0] = SamplerState.LinearWrap;
            device.SamplerStates[5] = SamplerState.LinearClamp;
            try
            {
                entity.Draw(0f);

                Assert.Same(before, Assert.Single(device.GetRenderTargets()).RenderTarget);
                Assert.Equal(new Rectangle(8, 8, 32, 32), device.Viewport.Bounds);
                Assert.Equal(new Rectangle(4, 4, 40, 40), device.ScissorRectangle);
                Assert.Same(BlendState.AlphaBlend, device.BlendState);
                Assert.Equal(Color.White, device.BlendFactor);
                Assert.Same(DepthStencilState.Default, device.DepthStencilState);
                Assert.Same(RasterizerState.CullClockwise, device.RasterizerState);
                Assert.Same(SamplerState.LinearWrap, device.SamplerStates[0]);
                Assert.Same(SamplerState.LinearClamp, device.SamplerStates[5]);
                spriteBatch.Begin();
                spriteBatch.End();
            }
            finally
            {
                device.SetRenderTarget(null);
            }
        });
    }
}
