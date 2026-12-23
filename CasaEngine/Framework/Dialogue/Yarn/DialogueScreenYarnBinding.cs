using CasaEngine.Framework.Dialogue.UI;

namespace CasaEngine.Framework.Dialogue.Yarn;

/// <summary>
/// Lets the dialogue box drive a Yarn dialogue (ADR-0410): each request of the box to go on from a whole line
/// (<see cref="DialogueScreen.ContinueRequested"/>) continues the runner, and the box closes when the dialogue is over. The
/// box does not depend on Yarn; this binding is the only link.
/// </summary>
public static class DialogueScreenYarnBinding
{
    /// <summary>
    /// Subscribes <paramref name="screen"/>'s request to go on to <paramref name="runner"/>. A request continues the runner; when
    /// the runner is not running, or stops on that request, the box closes (<see cref="DialogueScreen.Close"/>, with its
    /// animation). Disposing the result takes the subscription back.
    /// </summary>
    public static IDisposable ContinueWith(DialogueScreen screen, YarnDialogueRunner runner)
    {
        ArgumentNullException.ThrowIfNull(screen);
        ArgumentNullException.ThrowIfNull(runner);
        return new Binding(screen, runner);
    }

    private sealed class Binding : IDisposable
    {
        private readonly DialogueScreen _screen;
        private readonly YarnDialogueRunner _runner;
        private bool _disposed;

        public Binding(DialogueScreen screen, YarnDialogueRunner runner)
        {
            _screen = screen;
            _runner = runner;
            _screen.ContinueRequested += OnContinueRequested;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _screen.ContinueRequested -= OnContinueRequested;
        }

        private void OnContinueRequested(object sender, EventArgs e)
        {
            if (!_runner.Continue() || !_runner.IsRunning)
            {
                _screen.Close();
            }
        }
    }
}
