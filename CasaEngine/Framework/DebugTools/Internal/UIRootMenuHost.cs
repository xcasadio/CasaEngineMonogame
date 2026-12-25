using CasaEngine.Framework.Application;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.UI;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.DebugTools.Internal;

/// <summary>A <see cref="UIRoot"/> over the whole window, in window pixels.</summary>
internal sealed class UIRootMenuHost : IDebugMenuHost
{
    private readonly CasaEngineGame _game;
    private readonly BackBufferSurface _surface;
    private readonly UIRoot _root;

    public UIRootMenuHost(CasaEngineGame game)
    {
        _game = game;
        _surface = new BackBufferSurface(Rectangle.Empty);
        _root = new UIRoot(game, _surface, game.RuntimeContext);
        FollowWindow();
    }

    public MGDesktop Desktop => _root.Desktop;

    public bool IsMouseVisible
    {
        get => _game.IsMouseVisible;
        set => _game.IsMouseVisible = value;
    }

    public void Update(GameTime gameTime)
    {
        FollowWindow();
        _root.Update(gameTime);
    }

    public void Draw()
    {
        using var guard = new GraphicsStateGuard(_game.GraphicsDevice);
        _surface.Apply(_game.GraphicsDevice);
        _root.Draw();
    }

    public void Dispose() => _root.Dispose();

    private void FollowWindow()
    {
        var area = new Rectangle(0, 0, Math.Max(1, _game.ScreenSizeWidth), Math.Max(1, _game.ScreenSizeHeight));
        if (area != _surface.ViewportRect)
        {
            _surface.ViewportRect = area;
            _root.UpdateMetrics(new UIViewMetrics(area.Size, area.Size, 1f, area));
        }
    }
}
