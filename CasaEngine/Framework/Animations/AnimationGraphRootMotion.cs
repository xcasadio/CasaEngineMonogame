namespace CasaEngine.Framework.Animations;

/// <summary>How the blend nodes of a graph ask their inputs for the move of the character (ADR-0579).</summary>
internal static class AnimationGraphRootMotion
{
    public static void BeginStep(IAnimationGraphNode node, AnimationController controller)
    {
        (node as IAnimationGraphRootMotionNode)?.BeginRootMotionStep(controller);
    }

    public static bool TryGet(IAnimationGraphNode node, AnimationController controller, out RootMotionDelta delta)
    {
        if (node is IAnimationGraphRootMotionNode source)
        {
            return source.TryGetRootMotion(controller, out delta);
        }

        delta = RootMotionDelta.Identity;
        return false;
    }

    /// <summary>The move of two inputs mixed as their poses are.</summary>
    public static bool TryBlend(
        IAnimationGraphNode source,
        IAnimationGraphNode target,
        float weight,
        AnimationController controller,
        out RootMotionDelta delta)
    {
        delta = RootMotionDelta.Identity;
        if (!TryGet(source, controller, out var sourceDelta) || !TryGet(target, controller, out var targetDelta))
        {
            return false;
        }

        delta = AnimationController.BlendRootMotion(sourceDelta, targetDelta, weight);
        return true;
    }
}
