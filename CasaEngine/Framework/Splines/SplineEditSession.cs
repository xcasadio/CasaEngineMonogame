namespace CasaEngine.Framework.Splines;

/// <summary>
/// An edit gesture on a <see cref="Spline"/>, opened by <see cref="Spline.BeginEdit"/> (ADR-0392). While it is open, every
/// change of the curve is a <see cref="SplineChangeKind.Preview"/>. Close it with <see cref="Commit"/> or <see cref="Cancel"/>;
/// <see cref="Dispose"/> cancels a session that is still open, so a gesture broken by an exception leaves no half-made edit.
/// </summary>
public sealed class SplineEditSession : IDisposable
{
    internal SplineEditSession(Spline spline)
    {
        Spline = spline;
        Origin = spline.Clone();
    }

    /// <summary>The curve being edited.</summary>
    public Spline Spline { get; }

    /// <summary>True until the session is committed, cancelled or disposed.</summary>
    public bool IsOpen => ReferenceEquals(Spline.EditSession, this);

    /// <summary>The content of the curve when the session was opened.</summary>
    internal Spline Origin { get; }

    /// <summary>True once the curve changed during the session.</summary>
    internal bool HasChanges { get; set; }

    /// <summary>
    /// Keeps the changes and closes the session. Reports <see cref="SplineChangeKind.Committed"/> when the curve changed during
    /// the session, even if it came back to its first content: previews were built meanwhile.
    /// </summary>
    /// <exception cref="InvalidOperationException">The session is closed, or the call comes from <see cref="Spline.Changed"/>.</exception>
    public void Commit()
    {
        ThrowIfClosed();
        Spline.EndEdit(this, cancel: false);
    }

    /// <summary>
    /// Gives the curve its content from before the session, bit for bit, and closes the session. Reports
    /// <see cref="SplineChangeKind.Cancelled"/> when the curve changed during the session.
    /// </summary>
    /// <exception cref="InvalidOperationException">The session is closed, or the call comes from <see cref="Spline.Changed"/>.</exception>
    public void Cancel()
    {
        ThrowIfClosed();
        Spline.EndEdit(this, cancel: true);
    }

    /// <summary>Cancels the session when it is still open.</summary>
    public void Dispose()
    {
        if (IsOpen)
        {
            Cancel();
        }
    }

    private void ThrowIfClosed()
    {
        if (!IsOpen)
        {
            throw new InvalidOperationException("The spline edit session is already closed.");
        }
    }
}
