using MGUI.Shared.Assets;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.UI.Backend.MonoGame.Assets;

/// <summary>An image of the engine for the UI: the image the drawing code of MGUI takes.</summary>
public class CasaMonoGameImageResource : MonoGameImageResource
{
    public CasaMonoGameImageResource(Texture2D texture)
        : base(texture)
    {
    }
}
