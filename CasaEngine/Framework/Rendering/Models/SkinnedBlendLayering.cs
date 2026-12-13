namespace CasaEngine.Framework.Rendering.Models;

/// <summary>
/// Which layers of a skinned mesh component's blended primitives reach the target (ADR-0316). A blended primitive does not write
/// depth, so where the component covers itself on screen (an arm in front of the body) every layer is blended.
/// </summary>
public enum SkinnedBlendLayering
{
    /// <summary>Every layer is blended: the behaviour without this option.</summary>
    AllLayers,

    /// <summary>
    /// Only the nearest layer is blended: before the first colour draw of the component's blended primitives, their depth is written
    /// without colour, then their colour is tested with <c>LessEqual</c> and does not write depth.
    /// </summary>
    NearestLayer,
}
