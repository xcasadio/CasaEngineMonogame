using CasaEngine.Framework.Dialogue.UI;

namespace CasaEngine.Framework.Dialogue.Yarn;

/// <summary>
/// Lets the dialogue box drive a Yarn dialogue (ADR-0446): each request of the box to go on from a whole line
/// (<see cref="DialogueScreen.ContinueRequested"/>) continues the runner, and the box closes when the dialogue is over. The
/// box does not depend on Yarn; this binding is the only link.
/// </summary>
public static class DialogueScreenYarnBinding
{
    /// <summary>
    /// Subscribes <paramref name="screen"/>'s request to go on to <paramref name="runner"/>. A request continues the runner; when
    /// the runner is not running, or stops on that request, the box closes (<see cref="DialogueScreen.Close"/>, with its
    /// animation).
    /// <para/>
    /// The runner stops with its box (ADR-0569): when the box has closed, at the end of its animation, when it is disposed, and when
    /// its view goes away. A box that is only taken off its view, to be shown again, does not stop it; nor does a box that closes
    /// after the runner was given to another one, or after another dialogue was started. A box of
    /// <see cref="DialogueBoxes"/> that leaves its view is disposed.
    /// <para/>
    /// Disposing the result takes everything back.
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
        private object _closingDialogue;
        private bool _disposed;

        public Binding(DialogueScreen screen, YarnDialogueRunner runner)
        {
            _screen = screen;
            _runner = runner;
            _runner.Driver = this;
            _screen.ContinueRequested += OnContinueRequested;
            _screen.Closing += OnClosing;
            _screen.Closed += OnClosed;
            _screen.Gone += OnGone;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _screen.ContinueRequested -= OnContinueRequested;
            _screen.Closing -= OnClosing;
            _screen.Closed -= OnClosed;
            _screen.Gone -= OnGone;
            if (ReferenceEquals(_runner.Driver, this))
            {
                _runner.Driver = null;
            }
        }

        private void OnClosing() => _closingDialogue = _runner.CurrentDialogue;

        private void OnClosed(object sender, EventArgs e)
        {
            // Not a dialogue started since the box began to close: the game may show the box again for it.
            if (ReferenceEquals(_runner.CurrentDialogue, _closingDialogue))
            {
                OnGone();
            }

            _closingDialogue = null;
        }

        private void OnGone()
        {
            if (_runner.CurrentDialogue != null && ReferenceEquals(_runner.Driver, this))
            {
                _runner.Stop();
            }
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
