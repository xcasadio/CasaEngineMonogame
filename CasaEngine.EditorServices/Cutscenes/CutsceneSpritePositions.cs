namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// Answers the timeline with the position of a sprite before the cutscene moves it (ADR-0311): given an entity name, its x and
/// y in the world when a play starts, or null when the timeline cannot tell. It stands for the preview world.
/// </summary>
public delegate (double X, double Y)? CutsceneSpritePositionLookup(string entityName);
