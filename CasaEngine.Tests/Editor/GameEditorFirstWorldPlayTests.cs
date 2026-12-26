#nullable enable

using CasaEngine.EditorServices.PlayMode;
using CasaEngine.Tests.Application;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// Play asked in the frame that opened a project, before the first update of the hosted game: the first world is opened under its
/// own guard, so that a session never runs while the editor still waits for that world.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class GameEditorFirstWorldPlayTests : IDisposable
{
    private readonly UninitializedGameEditor _editor = new();
    private readonly RecordingController _controller;

    public GameEditorFirstWorldPlayTests()
    {
        _controller = new RecordingController(() => (_editor.Manager.CurrentWorld, IsFirstWorldPending));
        _editor.Set("_playModeService", new EditorPlayModeService(_controller));
    }

    public void Dispose() => _editor.Dispose();

    [Fact]
    public void TheSessionStarts_OnceTheFirstWorldIsOpen_AndNoLongerWaitedFor()
    {
        var world = HeadlessGameRig.NewWorld("First", "camera");
        _editor.Manager.SetWorldToLoad(world);
        _editor.Set("_firstWorldToOpen", "First.world");

        _editor.Call("StartPlayMode", EditorPlayOptions.Default);

        // Still waited for, the next frame would take an exception of the game for a world that does not open.
        var (current, isPending) = Assert.Single(_controller.Starts);
        Assert.Same(world, current);
        Assert.False(isPending);
        Assert.False(_editor.Keeper.IsWaiting(world));
        Assert.False(_editor.MessageBoxes.HasPendingOrOpen);
    }

    [Fact]
    public void AFirstWorldThatDoesNotOpen_RefusesPlay_AndIsWaitedForBehindAnEmptyWorld()
    {
        _editor.Manager.SetWorldToLoad("missing.world");
        _editor.Set("_firstWorldToOpen", "missing.world");

        _editor.Call("StartPlayMode", EditorPlayOptions.Default);

        Assert.Empty(_controller.Starts);
        Assert.False(IsFirstWorldPending);
        Assert.Equal("Empty", _editor.Manager.CurrentWorld.Name);
        Assert.True(_editor.Keeper.IsWaiting(_editor.Manager.CurrentWorld));
        Assert.True(_editor.MessageBoxes.HasPendingOrOpen);
    }

    private bool IsFirstWorldPending => _editor.Get("_firstWorldToOpen") != null;

    /// <summary>Records what the editor shows when a session starts; no game runs.</summary>
    private sealed class RecordingController(Func<(World? Current, bool IsPending)> read) : IEditorPlaySessionController
    {
        public List<(World? Current, bool IsPending)> Starts { get; } = [];

        public bool StartSession()
        {
            Starts.Add(read());
            return true;
        }

        public void StopSession()
        {
        }

        public void SetPaused(bool paused)
        {
        }
    }
}
