namespace CasaEngine.Framework.Animations;

/// <summary>How the blend nodes of a graph ask their inputs for the move of the character (ADR-0579).</summary>
internal static class AnimationGraphRootMotion
{
    public static void BeginStep(IAnimationGraphNode node, AnimationController controller)
    {
        (node as IAnimationGraphRootMotionNode)?.BeginRootMotionStep(controller);
    }

    public static bool TryGet(IAnimationGraphNode node, AnimationController controller, out RootMotionStep step)
    {
        if (node is IAnimationGraphRootMotionNode source)
        {
            return source.TryGetRootMotion(controller, out step);
        }

        step = RootMotionStep.Identity;
        return false;
    }

    /// <summary>The move of two inputs mixed as their poses are.</summary>
    public static bool TryBlend(
        IAnimationGraphNode source,
        IAnimationGraphNode target,
        float weight,
        AnimationController controller,
        out RootMotionStep step)
    {
        step = RootMotionStep.Identity;
        if (!TryGet(source, controller, out var sourceStep) || !TryGet(target, controller, out var targetStep))
        {
            return false;
        }

        step = AnimationController.BlendRootMotion(sourceStep, targetStep, weight);
        return true;
    }
}
