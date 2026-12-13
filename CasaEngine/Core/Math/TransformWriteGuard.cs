namespace CasaEngine.Core.Math;

/// <summary>
/// Counts the render scopes open on the current thread (ADR-0317). In <c>DEBUG</c>, a <see cref="LocalTransform"/> written
/// while one is open is a developer error: drawing reads the drawn state and must not change the logic state. The count is
/// per thread, so tests running in parallel do not see each other's scopes. Nothing is counted or checked in other builds.
/// </summary>
public static class TransformWriteGuard
{
#if DEBUG
    [ThreadStatic]
    private static int _openScopes;
#endif

    /// <summary>True when a render scope is open on the current thread (always false outside <c>DEBUG</c>).</summary>
    public static bool IsScopeOpen
    {
        get
        {
#if DEBUG
            return _openScopes > 0;
#else
            return false;
#endif
        }
    }

    internal static void Enter()
    {
#if DEBUG
        _openScopes++;
#endif
    }

    internal static void Exit()
    {
#if DEBUG
        if (_openScopes > 0)
        {
            _openScopes--;
        }
#endif
    }

    /// <summary>Throws in <c>DEBUG</c> when a render scope is open on the current thread.</summary>
    [System.Diagnostics.Conditional("DEBUG")]
    internal static void ThrowIfScopeOpen()
    {
#if DEBUG
        if (_openScopes > 0)
        {
            throw new InvalidOperationException("A transform was written while the world is drawn (ADR-0317): drawing must not change the logic state.");
        }
#endif
    }
}
