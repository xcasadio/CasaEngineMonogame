using CasaEngine.Core.Time;

namespace CasaEngine.Framework.Gameplay;

public abstract class ObjectiveGameplayMode : GameplayMode
{
    protected List<GameplayObjective> Objectives { get; } = [];

    public IReadOnlyList<GameplayObjective> ActiveObjectives => Objectives;

    protected override void OnInitialize()
    {
        for (int index = 0; index < Objectives.Count; index++)
        {
            GameplayObjective objective = Objectives[index];
            objective.Initialize(Context);
        }

        RegisterListeners();
    }

    /// <summary>Resets the objectives and listens to the events again. An override calls the base.</summary>
    public override void Restart()
    {
        for (int index = 0; index < Objectives.Count; index++)
        {
            Objectives[index].Reset();
        }

        RegisterListeners();
    }

    public override void Update(FrameTime frameTime)
    {
        for (int index = 0; index < Objectives.Count; index++)
        {
            Objectives[index].Update(frameTime);
        }
    }

    public override GameplayResult EvaluateResult()
    {
        bool hasObjective = false;

        for (int index = 0; index < Objectives.Count; index++)
        {
            GameplayObjective objective = Objectives[index];
            hasObjective = true;

            if (objective.IsFailed)
            {
                return GameplayResult.Failure;
            }

            if (!objective.IsCompleted)
            {
                return GameplayResult.Running;
            }
        }

        return hasObjective ? GameplayResult.Success : GameplayResult.Running;
    }

    public override void Stop()
    {
        UnregisterListeners();
    }

    // The bus registers a listener once, so registering again after a restart adds no double.
    private void RegisterListeners()
    {
        for (int index = 0; index < Objectives.Count; index++)
        {
            if (Objectives[index] is IGameplayEventListener listener)
            {
                Context.Events.Register(listener);
            }
        }
    }

    // Also called by the runner when the mode is cancelled: it is not stopped then, but it listens no more.
    internal void UnregisterListeners()
    {
        for (int index = 0; index < Objectives.Count; index++)
        {
            if (Objectives[index] is IGameplayEventListener listener)
            {
                Context.Events.Unregister(listener);
            }
        }
    }
}