using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.ScreenTransitions;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Application.Components;

/// <summary>
/// Draws the transition of <see cref="ScreenTransitionService"/> over the active view: above its interface and the frozen image, below the screen effect veil (ADR-0405).
/// </summary>
public class ScreenTransitionComponent : GameComponent, IPostUIOverlay
{
    private readonly CasaEngineGame _game;
    private RenderView _registeredOverlayView;
    private Texture2D _pixel;
    private bool _isDisposed;

    public ScreenTransitionComponent(Game game) : base(game)
    {
        ArgumentNullException.ThrowIfNull(game);

        _game = game as CasaEngineGame;
        Service = new ScreenTransitionService();

        UpdateOrder = (int)ComponentUpdateOrder.ScreenTransitions;
        game.Components.Add(this);
    }

    /// <summary>The state the game pushes to.</summary>
    public ScreenTransitionService Service { get; }

    public override void Update(GameTime gameTime)
    {
        UpdateRegistration(_game?.GameManager?.ViewManager?.ActiveView);
        base.Update(gameTime);
    }

    private void UpdateRegistration(RenderView activeView)
    {
        var target = Service.Current != null ? activeView : null;
        if (ReferenceEquals(_registeredOverlayView, target))
        {
            return;
        }

        _registeredOverlayView?.UnregisterPostUIOverlay(this);
        target?.RegisterPostUIOverlay(this, PostUIOverlayOrder.ScreenTransition);
        _registeredOverlayView = target;
    }

    public void Draw(GraphicsDevice graphicsDevice, RenderView view, in RenderFrame frame)
    {
        var size = view.Surface.ViewportRect;
        var spriteBatch = _game?.SpriteBatch;
        if (Service.Current == null || spriteBatch == null || size.Width <= 0 || size.Height <= 0)
        {
            return;
        }

        if (_pixel == null)
        {
            _pixel = new Texture2D(graphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
        }

        ScreenTransitionRenderer.Draw(spriteBatch, _game.FrozenFrameComponent?.Retention.CapturedTexture, _pixel,
            Service.Current, Service.ElapsedSeconds, Service.Seed, size.Width, size.Height);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_isDisposed)
        {
            _registeredOverlayView?.UnregisterPostUIOverlay(this);
            _registeredOverlayView = null;
            _pixel?.Dispose();
            _pixel = null;
            _isDisposed = true;
        }

        base.Dispose(disposing);
    }
}
