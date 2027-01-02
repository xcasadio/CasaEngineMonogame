using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.UI.Backend.MonoGame.Assets;
using MGUI.Shared.Assets;
using MGUI.Shared.Text.Engines;

namespace CasaEngine.Framework.UI.Backend.MonoGame;

public sealed class CasaMonoGameBackendOptions
{
    public IUIAssetProvider AssetProvider { get; init; }

    /// <summary>The game's asset manager, so the default <see cref="CasaUIAssetProvider"/> can resolve UI images
    /// named by a catalogued sprite asset (ADR-0038, ADR-0016). Ignored when <see cref="AssetProvider"/> is set.</summary>
    public AssetContentManager AssetContentManager { get; init; }

    /// <summary>The audio service the default <see cref="CasaUIAssetProvider"/> plays video audio on (ADR-0162). Ignored when
    /// <see cref="AssetProvider"/> is set.</summary>
    public AudioService AudioService { get; init; }
    public ITextMeasurementEngine TextEngine { get; init; }

    internal static CasaMonoGameBackendOptions Default { get; } = new();
}
