namespace CasaEngine.Editor.Extensibility;

/// <summary>A menu command of a plugin.</summary>
public sealed class EditorMenuCommand
{
    public required string Label { get; init; }

    /// <summary>Runs the command. An exception is logged with the plugin and the command, and the editor goes on.</summary>
    public required Action Execute { get; init; }

    /// <summary>Read each time the menu opens; always enabled when null.</summary>
    public Func<bool> IsEnabled { get; init; }
}
