namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// A cutscene that the editor preview plays with the cutscene of a <see cref="CutsceneBindingComponent"/> (ADR-0356): its
/// asset, and the time of the clock of the bound cutscene at which it starts. A negative start means that it started before
/// the bound cutscene. Editor data: the game never reads it.
/// </summary>
/// <param name="CutsceneAssetId">Id of the companion cutscene asset.</param>
/// <param name="StartSeconds">Start on the clock of the bound cutscene, in seconds; a finite number.</param>
public readonly record struct CutscenePreviewCompanion(Guid CutsceneAssetId, float StartSeconds);
