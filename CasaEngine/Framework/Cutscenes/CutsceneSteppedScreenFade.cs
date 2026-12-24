using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.ScreenEffects;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// A FadeScreen that a director on a game-driven clock evaluates at its steps (ADR-0398 D1): the action poses the value of each
/// step on the screen effect service, and the director poses its target at once when the play ends before the last step
/// (ADR-0398 D5). Built once when the action starts; posing allocates nothing.
/// </summary>
internal sealed class CutsceneSteppedScreenFade
{
    private readonly ScreenEffectService _service;
    private readonly FadeScreenCutsceneActionData _action;
    private readonly Color _from;
    private readonly Color _to;
    private readonly int _steps;
    private readonly ScreenTransitionMask _mask;
    private bool _isOver;

    /// <summary>
    /// Reads the colour the fade starts from and, for the explicit form of the action, sets the order then the layer of the
    /// overlay. The colour-only form starts from the colour of the overlay, opaque, and keeps its order and layer.
    /// </summary>
    public CutsceneSteppedScreenFade(ScreenEffectService service, FadeScreenCutsceneActionData action, int steps, ScreenTransitionMask mask)
    {
        _service = service;
        _action = action;
        _steps = steps;
        _mask = mask;
        if (action.IsExplicit)
        {
            _from = action.From.GetValueOrDefault();
            _to = action.To.GetValueOrDefault();
            service.SortOrder = action.SortOrder;
            service.Layer = action.Layer.GetValueOrDefault(ScreenEffectLayer.BelowUI);
        }
        else
        {
            _from = new Color(service.R, service.G, service.B, (byte)255);
            _to = new Color(action.R, action.G, action.B, (byte)255);
        }
    }

    /// <summary>Poses step <paramref name="step"/>, from 1: that part of the way, and the exact target on the last one.</summary>
    public void PoseStep(int step)
    {
        if (step >= _steps)
        {
            Finish();
        }
        else if (!_isOver)
        {
            Pose(step / (float)_steps);
        }
    }

    /// <summary>Poses the exact target; the fade poses nothing more.</summary>
    public void Finish()
    {
        if (!_isOver)
        {
            _isOver = true;
            Pose(1f);
        }
    }

    private void Pose(float progress)
    {
        SpriteBlendMode blend = _action.BlendMode;
        if (_mask != null)
        {
            _service.PoseFade(
                _from.R, _from.G, _from.B, _from.A, _to.R, _to.G, _to.B, _to.A, progress, blend, _mask,
                _action.MaskFrom.GetValueOrDefault(),
                _action.MaskTo.GetValueOrDefault(),
                _action.MaskSoftness.GetValueOrDefault(FadeScreenCutsceneActionData.DefaultMaskSoftness),
                _action.MaskInvert.GetValueOrDefault());
        }
        else if (_action.WipeEdge is { } edge)
        {
            _service.PoseFade(
                _from.R, _from.G, _from.B, _from.A, _to.R, _to.G, _to.B, _to.A, progress, blend, edge,
                _action.WipeFrom.GetValueOrDefault(1f),
                _action.WipeTo.GetValueOrDefault(1f));
        }
        else
        {
            _service.PoseFade(_from.R, _from.G, _from.B, _from.A, _to.R, _to.G, _to.B, _to.A, progress, blend);
        }
    }
}
