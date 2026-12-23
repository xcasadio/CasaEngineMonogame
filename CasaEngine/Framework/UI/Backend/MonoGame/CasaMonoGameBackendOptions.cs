using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.UI.Backend.MonoGame.Assets;
using CasaEngine.Framework.UI.Backend.MonoGame.Primitives;
using MGUI.Shared.Assets;
using MGUI.Shared.Text.Engines;

namespace CasaEngine.Framework.UI.Backend.MonoGame;

public sealed class CasaMonoGameBackendOptions
{
    public static Func<CasaDrawTransaction, IShapeRenderer2D> CreateAposShapeRendererFactory()
        => transaction => CreateOptionalAposShapeRenderer(transaction);

    public IUIAssetProvider AssetProvider { get; init; }

    /// <summary>The game's asset manager, so the default <see cref="CasaUIAssetProvider"/> can resolve UI images
    /// named by a catalogued sprite asset (ADR-0038, ADR-0016). Ignored when <see cref="AssetProvider"/> is set.</summary>
    public AssetContentManager AssetContentManager { get; init; }

    /// <summary>The audio service the default <see cref="CasaUIAssetProvider"/> plays video audio on (ADR-0162). Ignored when
    /// <see cref="AssetProvider"/> is set.</summary>
    public AudioService AudioService { get; init; }
    public ITextMeasurementEngine TextEngine { get; init; }

    /// <summary>The time of the host when the runtime is created, in the clock of <c>PreviewUpdate</c>. The first frame of the UI
    /// takes the time since then, not the time since the host started (ADR-0082). Zero for a UI created with its host.</summary>
    internal TimeSpan StartTime { get; init; }

    public Action<CasaBackendAdapterRegistry> ConfigureAdapters { get; init; }
    public Func<CasaDrawTransaction, IShapeRenderer2D> CreateShapeRenderer { get; init; }

    internal static CasaMonoGameBackendOptions Default { get; } = new();

    private static IShapeRenderer2D CreateOptionalAposShapeRenderer(CasaDrawTransaction transaction)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        const string assemblyName = "CasaEngine.AposShapes";
        const string typeName = "CasaEngine.Framework.UI.Backend.MonoGame.Primitives.CasaAposShapeRenderer2D";
        string qualifiedTypeName = $"{typeName}, {assemblyName}";

        Type rendererType = Type.GetType(qualifiedTypeName, throwOnError: false);
        if (rendererType == null)
        {
            throw new InvalidOperationException(
                $"The optional Apos renderer backend requires the '{assemblyName}' assembly. Reference CasaEngine.AposShapes to enable {nameof(CreateAposShapeRendererFactory)}().");
        }

        if (!typeof(IShapeRenderer2D).IsAssignableFrom(rendererType))
        {
            throw new InvalidOperationException($"Optional renderer type '{qualifiedTypeName}' does not implement {nameof(IShapeRenderer2D)}.");
        }

        if (Activator.CreateInstance(rendererType, transaction) is not IShapeRenderer2D renderer)
        {
            throw new InvalidOperationException($"Unable to instantiate optional renderer type '{qualifiedTypeName}'.");
        }

        return renderer;
    }
}