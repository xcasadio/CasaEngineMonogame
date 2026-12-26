namespace CasaEngine.Framework.DebugTools;

/// <summary>Something to run, from 1 to <see cref="MaximumCount"/> times at once.</summary>
public sealed class DebugAction : DebugTool
{
    public DebugAction(string id, string title, string category, string help, Action<int> run, int maximumCount = 1,
        Func<bool> isPending = null)
        : base(id, title, category, help)
    {
        Run = run ?? throw new ArgumentNullException(nameof(run));
        MaximumCount = maximumCount;
        IsPending = isPending;
    }

    public override DebugToolKind Kind => DebugToolKind.Action;

    public int MaximumCount { get; }

    internal Action<int> Run { get; }

    /// <summary>True while what was run is not over; null when it is over at once.</summary>
    internal Func<bool> IsPending { get; }

    /// <summary>Changes when what was pending was given up before it was over; null when it cannot be.</summary>
    internal Func<int> Interruptions { get; init; }

    internal override string Validate()
        => base.Validate() ?? (MaximumCount >= 1 ? null : "The maximum count must be at least 1.");
}
