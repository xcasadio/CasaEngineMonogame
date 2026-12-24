using CasaEngine.Framework.Configuration.Project;

namespace CasaEngine.Framework.Application;

/// <summary>
/// The virtual resolution in force for the loaded world (ADR-0087): the world's own declaration when it has one,
/// composed with the project's <c>ScaleUI</c>, otherwise the project's setting. The composition is built once per world
/// load, so reading it every frame allocates nothing. A world that declares the mode <c>Window</c> has none, whatever the
/// project declares (ADR-0300).
/// </summary>
internal sealed class WorldVirtualResolutionState
{
    private VirtualResolutionSettings _composed;

    /// <summary>True while the loaded world declares the mode <c>Window</c> (ADR-0300).</summary>
    public bool UsesWindow { get; private set; }

    private bool _windowScalesUI;

    /// <summary>Called when a world is loaded, before its views are built. A null block falls back to the project.</summary>
    public void UseWorld(VirtualResolutionSettings project, VirtualResolutionSettings worldBlock)
        => UseWorld(project, worldBlock, usesWindow: false);

    /// <summary>
    /// Called when a world is loaded, before its views are built. A null block falls back to the project, unless the world
    /// uses the whole window (<paramref name="usesWindow"/>), which has no resolution at all. With
    /// <paramref name="windowScalesUI"/>, its screens still take the design resolution of the project (ADR-0482).
    /// </summary>
    public void UseWorld(
        VirtualResolutionSettings project, VirtualResolutionSettings worldBlock, bool usesWindow, bool windowScalesUI = false)
    {
        UsesWindow = usesWindow;
        _windowScalesUI = usesWindow && windowScalesUI;
        _composed = usesWindow || worldBlock == null ? null : Compose(project, worldBlock);
    }

    /// <summary>The resolution the views and screens use, or null under external view management (the editor) or for a world that uses the whole window.</summary>
    public VirtualResolutionSettings Active(VirtualResolutionSettings project, bool externalViewManagement)
        => externalViewManagement || UsesWindow ? null : _composed ?? project;

    /// <summary>
    /// The resolution the data-driven screens are written at. It is the active one, except in a world that uses the whole
    /// window and declares <c>scale_ui</c> (ADR-0482): its view has none, but its screens take the project's. Null under
    /// external view management (the editor).
    /// </summary>
    public VirtualResolutionSettings ForScreens(VirtualResolutionSettings project, bool externalViewManagement)
        => _windowScalesUI && !externalViewManagement ? project : Active(project, externalViewManagement);

    /// <summary>A world block keeps its size and mode and takes <c>ScaleUI</c> from the project, false without one.</summary>
    public static VirtualResolutionSettings Compose(VirtualResolutionSettings project, VirtualResolutionSettings worldBlock)
        => new()
        {
            Width = worldBlock.Width,
            Height = worldBlock.Height,
            Mode = worldBlock.Mode,
            ScaleUI = project?.ScaleUI ?? false,
        };
}
