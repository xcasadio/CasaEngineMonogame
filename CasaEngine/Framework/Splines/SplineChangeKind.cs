namespace CasaEngine.Framework.Splines;

/// <summary>What a <see cref="Spline.Changed"/> notification reports (ADR-0392).</summary>
public enum SplineChangeKind
{
    /// <summary>The curve changed inside an edit session: more changes may follow, build a light preview.</summary>
    Preview,

    /// <summary>The curve changed outside any session, or a session that changed it was committed.</summary>
    Committed,

    /// <summary>A session that changed the curve was cancelled: the curve has its content from before the session.</summary>
    Cancelled,
}

/// <summary>Receives the changes of a <see cref="Spline"/>. It must not modify <paramref name="spline"/>.</summary>
public delegate void SplineChangedHandler(Spline spline, SplineChangeKind kind);
