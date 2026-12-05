using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.ScreenFeedback;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Application.Components;

/// <summary>
/// Holds the <see cref="ScreenFeedbackService"/> the game drives, points the pass at the active view and gives its
/// history targets back once the game stopped it (ADR-0284).
/// </summary>
/// <remarks>
/// The pass itself runs inside <see cref="RenderPipeline"/>, at the end of the rendering of the target view. The
/// component draws nothing and registers no overlay. Nothing is turned on by default: the pass is inactive until the
/// game calls <see cref="ScreenFeedbackService.Start"/>.
/// </remarks>
public class ScreenFeedbackComponent : GameComponent
{
    private readonly CasaEngineGame _game;

    public ScreenFeedbackComponent(Game game) : base(game)
    {
        ArgumentNullException.ThrowIfNull(game);

        _game = game as CasaEngineGame;
        Service = new ScreenFeedbackService();
        Pass = new ScreenFeedbackPass(Service);

        UpdateOrder = (int)ComponentUpdateOrder.ScreenFeedback;
        game.Components.Add(this);
    }

    /// <summary>The state the game DLL pushes to.</summary>
    public ScreenFeedbackService Service { get; }

    internal ScreenFeedbackPass Pass { get; }

    public override void Update(GameTime gameTime)
    {
        Pass.TargetView = _game?.GameManager?.ViewManager?.ActiveView;

        if (!Service.IsActive)
        {
            Pass.ReleaseTargets();
        }

        base.Update(gameTime);
    }

    protected override void Dispose(bool disposing)
    {
        try
        {
            if (disposing)
            {
                Pass.Dispose();
            }
        }
        finally
        {
            base.Dispose(disposing);
        }
    }
}
