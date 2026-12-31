using CasaEngine.Framework.Application;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Framework.UI;
using Microsoft.Xna.Framework;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// Shows the dialogue boxes of a preview world in the view of the preview (ADR-0569). The interface of that view gets the design
/// resolution the world has in the game, and the time of the preview: still in pause, slowed or sped up with it, and none of the
/// time of a seek, whose lines are shown whole. The engine keeps these settings internal; this service sees them and the editor does not.
/// </summary>
/// <param name="getView">The interface of the view of the preview, read when a box opens; null shows nothing.</param>
/// <param name="getProjectResolution">The virtual resolution of the project, or null.</param>
public sealed class CutscenePreviewDialogues(Func<IUIViewRuntime?> getView, Func<VirtualResolutionSettings?> getProjectResolution) : IUIRootDriver
{
    private readonly WorldVirtualResolutionState _resolution = new();
    private World? _world;
    private UIRoot? _root;
    private double _pendingSeconds;

    Point? IUIRootDriver.DesignResolution
        => GameManager.DesignResolutionOf(_resolution.Active(getProjectResolution(), externalViewManagement: false));

    TimeSpan IUIRootDriver.TakeElapsedTime()
    {
        TimeSpan elapsed = TimeSpan.FromSeconds(_pendingSeconds);
        _pendingSeconds = 0d;
        return elapsed;
    }

    /// <summary>Makes the boxes of <paramref name="world"/>, just loaded, open in the view of the preview.</summary>
    public void Attach(World world)
    {
        ArgumentNullException.ThrowIfNull(world);

        _world = world;
        _pendingSeconds = 0d;
        _resolution.UseWorld(getProjectResolution(), world.VirtualResolution, world.UsesWindowResolution);
        world.DialogueBoxes.ViewSource = GetView;
    }

    /// <summary>Forgets the world, which is about to be replaced or dropped, and gives the interface its own time and resolution back.</summary>
    public void Detach()
    {
        ReleaseRoot();
        _world = null;
        _pendingSeconds = 0d;
    }

    /// <summary>Gives the boxes the time of one step of the preview, for the next update of the interface.</summary>
    public void Advance(float seconds) => _pendingSeconds += seconds;

    /// <summary>
    /// Ends what the boxes were doing: a line being typed is whole, a box that opens is open, one that closes is gone. After a move of the
    /// playhead and after a stop, when the time that would have shown it was not given to the interface.
    /// </summary>
    public void Settle()
    {
        _pendingSeconds = 0d;
        _world?.DialogueBoxes.Settle();
    }

    private IUIViewRuntime? GetView()
    {
        IUIViewRuntime? view = getView();
        if (!ReferenceEquals(view, _root))
        {
            ReleaseRoot();
            _root = view as UIRoot;
        }

        if (_root != null)
        {
            _root.Driver = this;
        }

        return view;
    }

    private void ReleaseRoot()
    {
        if (_root != null)
        {
            _root.Driver = null;
            _root = null;
        }
    }
}
