namespace CasaEngine.EditorServices.Scripting;

/// <summary>What a build of the gameplay scripts needs, read from the project before it starts.</summary>
public sealed record ScriptBuildRequest(
    string ProjectPath,
    string CsprojPath,
    string OutputRoot,
    string? GameplayDllName,
    IReadOnlyList<string> Sources);
