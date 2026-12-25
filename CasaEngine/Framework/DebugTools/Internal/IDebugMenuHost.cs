using MGUI.Core.UI;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.DebugTools.Internal;

/// <summary>The interface the in-game menu lives in, of its own: the window interface of the game has a single place.</summary>
internal interface IDebugMenuHost : IDisposable
{
    MGDesktop Desktop { get; }

    void Update(GameTime gameTime);

    void Draw();
}
