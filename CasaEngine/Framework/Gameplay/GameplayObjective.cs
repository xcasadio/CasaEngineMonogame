using CasaEngine.Core.Time;

namespace CasaEngine.Framework.Gameplay;

public abstract class GameplayObjective
{
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public bool IsCompleted { get; protected set; }
    public bool IsFailed { get; protected set; }

    public virtual void Initialize(GameplayContext context)
    {
    }

    /// <summary>
    /// Brings the objective back to its state before play: <see cref="ObjectiveGameplayMode"/> calls it on a restart. An
    /// objective with progress of its own overrides it and calls the base.
    /// </summary>
    public virtual void Reset()
    {
        IsCompleted = false;
        IsFailed = false;
    }

    public virtual void Update(FrameTime frameTime)
    {
    }
}