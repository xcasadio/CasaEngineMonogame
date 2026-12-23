using MGUI.Core.UI;
using MGUI.Core.UI.Animation;

namespace CasaEngine.Framework.UI;

/// <summary>
/// The animation paths the engine adds to MGUI's registry, through its public <see cref="UIAnimationTargets.Register{T}"/>
/// (ADR-0334). MGUI itself is not changed.
/// </summary>
public static class UIEngineAnimationTargets
{
    /// <summary>The tint of an <see cref="MGImage"/>, <see cref="MGImage.TextureColor"/>. Any other element is refused.</summary>
    public const string ImageTextureColor = "Image.TextureColor";

    private static readonly object RegisterLock = new();
    private static bool _isRegistered;

    /// <summary>Registers the paths once. Called by every <see cref="DataDrivenScreen"/> before it checks its animations.</summary>
    public static void EnsureRegistered()
    {
        lock (RegisterLock)
        {
            if (_isRegistered)
            {
                return;
            }

            _isRegistered = true;
            UIAnimationTargets.Register(new ImageTextureColorTarget());
        }
    }

    /// <summary>
    /// A plain target: the animation engine keeps the base value it read when it started. A tint MGUI leaves null draws
    /// white, so null reads as <see cref="Color.White"/>, which draws the same.
    /// </summary>
    private sealed class ImageTextureColorTarget : IUIAnimationTarget<Color>
    {
        public string Path => ImageTextureColor;

        public bool IsStoreBacked => false;

        public Type RequiredOwnerType => typeof(MGImage);

        public Color GetValue(MGElement element) => Require(element).TextureColor ?? Color.White;

        public void SetValue(MGElement element, Color value, string animationName) => Require(element).TextureColor = value;

        public void RestoreBaseValue(MGElement element, Color baseValue) => Require(element).TextureColor = baseValue;

        private static MGImage Require(MGElement element)
            => element as MGImage ?? throw new InvalidOperationException($"'{ImageTextureColor}' animates an Image, not a {element?.GetType().Name}.");
    }
}
