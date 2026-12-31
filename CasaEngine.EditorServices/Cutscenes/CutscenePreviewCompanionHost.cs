using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Rendering.ScreenEffects;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// The <see cref="ICutsceneEffectHost"/> of a companion cutscene of the preview (ADR-0383, P4): it gives the services of the
/// host of the preview, read at each call, and passes it every request to the game, except an <c>ExitOnInput</c>, which it
/// refuses without arming a watch: the input watch of the preview stays the one of the edited cutscene (O5). It notes that a
/// companion asked for one.
/// </summary>
public sealed class CutscenePreviewCompanionHost : ICutsceneEffectHost
{
    private readonly ICutsceneEffectHost _previewHost;
    private readonly Action _exitOnInputSkipped;

    /// <param name="previewHost">The host of the preview, which the edited cutscene uses.</param>
    /// <param name="exitOnInputSkipped">Called the first time an <c>ExitOnInput</c> is refused, or null.</param>
    public CutscenePreviewCompanionHost(ICutsceneEffectHost previewHost, Action exitOnInputSkipped = null)
    {
        ArgumentNullException.ThrowIfNull(previewHost);

        _previewHost = previewHost;
        _exitOnInputSkipped = exitOnInputSkipped;
    }

    /// <summary>True once the companion asked for an <c>ExitOnInput</c>, which was refused and armed nothing.</summary>
    public bool SkippedExitOnInput { get; private set; }

    /// <inheritdoc />
    public AudioService Audio => _previewHost.Audio;

    /// <inheritdoc />
    public ScreenEffectService ScreenEffects => _previewHost.ScreenEffects;

    /// <inheritdoc />
    public float? GetDialogueReadSeconds(ShowDialogueCutsceneActionData action) => _previewHost.GetDialogueReadSeconds(action);

    /// <inheritdoc />
    public bool AllowGameRequest(CutsceneActionData action)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (action is ExitOnInputCutsceneActionData)
        {
            if (!SkippedExitOnInput)
            {
                SkippedExitOnInput = true;
                _exitOnInputSkipped?.Invoke();
            }

            return false;
        }

        return _previewHost.AllowGameRequest(action);
    }
}
