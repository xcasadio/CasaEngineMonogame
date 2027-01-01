namespace CasaEngine.Framework.Animations;

public sealed class AnimationClipNode : IAnimationGraphRuntimeNode, IAnimationGraphRootMotionNode
{
    private readonly AnimationClipSampler _sampler = new();
    private bool _loop;
    private bool _loopChanged;
    private float _rootMotionSeconds; // played since the step began, loop wraps not taken out

    public AnimationClipNode(AnimationClip clip, bool loop = true)
    {
        Clip = clip ?? throw new ArgumentNullException(nameof(clip));
        _loop = loop;
    }

    public AnimationClip Clip { get; }

    public SkeletonDefinition Skeleton => Clip.Skeleton;

    public float TimeSeconds { get; set; }

    public bool Loop
    {
        get => _loop;
        set
        {
            _loopChanged |= _loop != value;
            _loop = value;
        }
    }

    public float Speed { get; set; } = 1f;

    public void Advance(float elapsedSeconds)
    {
        if (Math.Abs(elapsedSeconds) <= float.Epsilon || Math.Abs(Speed) <= float.Epsilon)
        {
            return;
        }

        var nextTimeSeconds = TimeSeconds + (elapsedSeconds * Speed);
        var playedSeconds = elapsedSeconds * Speed;
        if (Loop && Clip.LoopPeriodSeconds > float.Epsilon)
        {
            nextTimeSeconds %= Clip.LoopPeriodSeconds;
            if (nextTimeSeconds < 0f)
            {
                nextTimeSeconds += Clip.LoopPeriodSeconds;
            }
        }
        else
        {
            nextTimeSeconds = Math.Clamp(nextTimeSeconds, 0f, Clip.DurationSeconds);
            playedSeconds = nextTimeSeconds - TimeSeconds;
        }

        TimeSeconds = nextTimeSeconds;
        _rootMotionSeconds += playedSeconds;
    }

    void IAnimationGraphRootMotionNode.BeginRootMotionStep(AnimationController controller)
    {
        controller.HoldGraphClipFacing(this);
        _rootMotionSeconds = 0f;
    }

    bool IAnimationGraphRootMotionNode.TryGetRootMotion(AnimationController controller, out RootMotionStep step)
    {
        if (_loopChanged)
        {
            _loopChanged = false;
            controller.RestartSway();
        }

        // From the time before the step, which is before the start of the cycle when the step wrapped.
        step = controller.ComputeClipRootMotionStep(
            Clip, Loop, TimeSeconds - _rootMotionSeconds, TimeSeconds, controller.GetGraphClipFacing(this));
        return true;
    }

    public void Evaluate(SkeletonPoseLocal outputPose)
    {
        ArgumentNullException.ThrowIfNull(outputPose);

        if (!ReferenceEquals(outputPose.Skeleton, Skeleton))
        {
            throw new ArgumentException("The output pose targets a different skeleton.", nameof(outputPose));
        }

        _sampler.Sample(Clip, TimeSeconds, outputPose, Loop);
    }
}