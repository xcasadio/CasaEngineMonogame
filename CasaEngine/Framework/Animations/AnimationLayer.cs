namespace CasaEngine.Framework.Animations;

public sealed class AnimationLayer
{
    public AnimationLayer(int index, SkeletonDefinition skeleton)
    {
        Index = index;
        Mask = BoneMask.CreateFullBody(skeleton);
        Weight = 1f;
        BlendMode = AnimationLayerBlendMode.Override;
    }

    public int Index { get; }

    public AnimationState State { get; private set; }

    public BoneMask Mask { get; private set; }

    public float Weight { get; private set; }

    public AnimationLayerBlendMode BlendMode { get; private set; }

    public bool Enabled { get; private set; }

    /// <summary>
    /// The state whose events the last advance owes, null when it owes none, and the times it went between. Read before any handler
    /// runs, so a handler that changes a layer does not change what the step owes (ADR-0579).
    /// </summary>
    internal AnimationState EventState { get; set; }

    internal float EventPreviousTimeSeconds { get; set; }

    internal float EventCurrentTimeSeconds { get; set; }

    public void Configure(AnimationClip clip, BoneMask mask, float weight, AnimationLayerBlendMode blendMode, bool loop, float speed)
    {
        State = new AnimationState(clip, loop, speed);
        Mask = mask ?? BoneMask.CreateFullBody(clip.Skeleton);
        Weight = Math.Clamp(weight, 0f, 1f);
        BlendMode = blendMode;
        Enabled = true;
    }

    public void Clear()
    {
        State = null;
        Weight = 1f;
        BlendMode = AnimationLayerBlendMode.Override;
        Enabled = false;
    }

    public void SetWeight(float weight)
    {
        Weight = Math.Clamp(weight, 0f, 1f);
    }

    public void Pause()
    {
        State?.Pause();
    }

    public void Resume()
    {
        State?.Resume();
    }

    public void Update(float elapsedSeconds)
    {
        State?.Update(elapsedSeconds);
    }

    /// <summary>Advances the layer clip whatever its paused state, for <see cref="AnimationController.Advance"/>.</summary>
    internal void AdvanceForced(float elapsedSeconds)
    {
        State?.AdvanceForced(elapsedSeconds);
    }
}