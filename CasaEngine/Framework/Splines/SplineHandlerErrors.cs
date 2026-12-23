using System.Runtime.ExceptionServices;

namespace CasaEngine.Framework.Splines;

/// <summary>
/// Keeps the exceptions of the handlers of one notification, so that a handler that throws does not hide the change from the
/// next ones. The caller then gets the exception as it was, or an <see cref="AggregateException"/> for several.
/// </summary>
internal struct SplineHandlerErrors
{
    private List<Exception> _exceptions;

    public void Add(Exception exception) => (_exceptions ??= new List<Exception>()).Add(exception);

    public readonly void ThrowIfAny()
    {
        if (_exceptions == null)
        {
            return;
        }

        if (_exceptions.Count == 1)
        {
            ExceptionDispatchInfo.Throw(_exceptions[0]);
        }

        throw new AggregateException(_exceptions);
    }
}
