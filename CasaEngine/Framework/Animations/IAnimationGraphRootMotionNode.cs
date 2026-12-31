namespace CasaEngine.Framework.Animations;

/// <summary>A graph node that gives the move of the character itself, from its clips, instead of leaving it to the output pose (ADR-0579).</summary>
internal interface IAnimationGraphRootMotionNode : IAnimationGraphNode
{
    /// <summary>Called before the graph advances: the move is the one made from here.</summary>
    void BeginRootMotionStep(AnimationController controller);

    /// <summary>False when an input of the node cannot give its move.</summary>
    bool TryGetRootMotion(AnimationController controller, out RootMotionDelta delta);
}
