using CasaEngine.Framework.Application;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Framework.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Animation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.UI.Backend;

/// <summary>
/// The clock of a view's UI starts when the view is created, whenever its world is loaded (ADR-0082). Runs a real
/// <see cref="CasaEngineGame"/> from its <c>Update</c> to the <see cref="UIRoot"/> of each world, on given times.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class WorldChangeUiClockGpuTests
{
    private static readonly TimeSpan Step = TimeSpan.FromTicks(166667);
    private static readonly TimeSpan TimeBeforeTheChange = TimeSpan.FromSeconds(8);

    [GpuFact]
    public void TheUIOfTheFirstWorld_StartsWithTheGame()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            RunningGame game = new();
            game.LoadFirstWorld();

            game.Frame(Step);

            Assert.Equal(Step, game.UI.Runtime.UpdateArgs.FrameElapsed);
        });
    }

    [GpuFact]
    public void TheUIOfANewWorld_TakesOneStepOnItsFirstFrame()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            RunningGame game = new();
            game.LoadFirstWorld();
            game.Frame(TimeBeforeTheChange);
            UIRoot uiOfTheFirstWorld = game.UI;

            game.ChangeWorld();
            Assert.NotSame(uiOfTheFirstWorld, game.UI);
            game.Frame(Step);

            Assert.Equal(Step, game.UI.Runtime.UpdateArgs.FrameElapsed);
            Assert.Equal(TimeBeforeTheChange + Step + Step, game.UI.Runtime.UpdateArgs.TotalElapsed);

            game.Frame(Step);
            Assert.Equal(Step, game.UI.Runtime.UpdateArgs.FrameElapsed);
        });
    }

    [GpuFact]
    public void AnAnimationStartedWithANewWorld_PlaysItsWholeLength()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            RunningGame game = new();
            game.LoadFirstWorld();
            game.Frame(TimeBeforeTheChange);

            // Where the first screen of a world, or the cutscene that opens one, starts its animations.
            MGBorder border = null;
            UIAnimation animation = null;
            game.Game.GameManager.WorldLoaded += (_, _) =>
            {
                MGWindow window = new(game.UI.Desktop, 0, 0, 100, 100);
                border = new MGBorder(window);
                window.SetContent(border);
                game.UI.Desktop.Windows.Add(window);
                animation = border.Animate("Opacity", 0f, 1f, TimeSpan.FromTicks(Step.Ticks * 10)).Play();
            };

            game.ChangeWorld();
            game.Frame(Step);

            Assert.True(animation.IsActive);
            Assert.InRange(border.Opacity, 0.05f, 0.15f);

            for (int i = 0; i < 10; i++)
            {
                game.Frame(Step);
            }

            Assert.Equal(UIAnimationState.Completed, animation.State);
            Assert.Equal(1f, border.Opacity);
        });
    }

    /// <summary>
    /// A game on the shared device, driven one Update at a time. It is not disposed: MonoGame would close SDL, which the
    /// window of <see cref="GpuDeviceHost"/> still uses.
    /// </summary>
    private sealed class RunningGame
    {
        private TimeSpan _total;

        public HostedGame Game { get; } = new(GpuDeviceHost.Instance.Game.Gdm);

        public UIRoot UI => (UIRoot)Game.GameManager.ViewManager.Views.Single().UIView;

        /// <summary>The Update MonoGame runs before its loop, at time zero: it loads the first world.</summary>
        public void LoadFirstWorld()
        {
            Game.GameManager.SetWorldToLoad(new World { Name = "First" });
            Game.InitializeHost();
            Frame(TimeSpan.Zero);
        }

        /// <summary>The Update that replaces the world, as the one after a <c>change_world</c>.</summary>
        public void ChangeWorld()
        {
            Game.GameManager.SetWorldToLoad(new World { Name = "Second" });
            Frame(Step);
        }

        public void Frame(TimeSpan elapsed)
        {
            _total += elapsed;
            Game.UpdateHost(new GameTime(_total, elapsed));
        }
    }

    private sealed class HostedGame : CasaEngineGame
    {
        public HostedGame(IGraphicsDeviceService device)
            : base(null, device, new EngineRuntimeContext(new ProjectSettings(), AppContext.BaseDirectory, _ => null, _ => null))
        {
            ContentPath = Path.Combine(AppContext.BaseDirectory, "Content");
        }

        /// <summary>Initializes as a hosted game, which leaves the back buffer it is lent alone, then runs as a game.</summary>
        public void InitializeHost()
        {
            RenderTargetPool sharedPool = RenderTargetPool.Shared;
            ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;
            Initialize();
            ExecutionPolicy = GameplayExecutionPolicies.Runtime;

            // Initialize installs the pool of this game for the whole process: the other tests keep theirs.
            RenderTargetPool.Shared = sharedPool;
        }

        public void UpdateHost(GameTime gameTime) => Update(gameTime);
    }
}
