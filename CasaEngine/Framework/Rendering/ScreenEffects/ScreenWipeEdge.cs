namespace CasaEngine.Framework.Rendering.ScreenEffects;

/// <summary>
/// The edge of the view the covered part of the screen overlay is anchored to while
/// <see cref="ScreenEffectService.Coverage"/> is below 1: a coverage growing from 0 to 1 sweeps the
/// overlay from that edge across the view.
/// </summary>
public enum ScreenWipeEdge
{
    Left,
    Right,
    Top,
    Bottom,
}
