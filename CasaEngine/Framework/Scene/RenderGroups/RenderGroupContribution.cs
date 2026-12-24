namespace CasaEngine.Framework.Scene.RenderGroups;

/// <summary>The tint one source gives to one render group (ADR-0404 D2). Pooled by <see cref="RenderGroupSystem"/>.</summary>
internal sealed class RenderGroupContribution
{
    /// <summary>The system that made this contribution.</summary>
    public required RenderGroupSystem System { get; init; }

    /// <summary>The name of the tinted group.</summary>
    public string Group { get; set; }

    /// <summary>The tint of the logic.</summary>
    public RenderGroupTint Tint { get; set; }

    /// <summary>True from <see cref="RenderGroupSystem.AddTint"/> until the tint is removed.</summary>
    public bool IsHeld { get; set; }

    /// <summary>Changes each time the contribution is given back, so that an older handle becomes stale.</summary>
    public int Generation { get; set; }
}
