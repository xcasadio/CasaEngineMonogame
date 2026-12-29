using System.Runtime.InteropServices;

namespace CasaEngine.Framework.DebugTools.Internal;

/// <summary>
/// What opening the timestamp queries gave: the queries, or why there are none. <paramref name="IsFinal"/> is false
/// when asking again later may succeed.
/// </summary>
internal readonly record struct GpuQuerySupport(IGpuQueries Queries, string Reason, bool IsFinal);

/// <summary>
/// The OpenGL timestamp queries of the context MonoGame draws with (ADR-0507), their functions taken from SDL.
/// They bind nothing and change no state of the context.
/// </summary>
internal sealed class GlGpuQueries : IGpuQueries
{
    private const int QueryResult = 0x8866;
    private const int QueryResultAvailable = 0x8867;
    private const int TimestampTarget = 0x8E28;

    private static readonly string[] SdlNames = ["SDL2", "SDL2.dll", "libSDL2-2.0.so.0", "libSDL2-2.0.0.dylib"];

    private readonly GenQueries _genQueries;
    private readonly DeleteQueries _deleteQueries;
    private readonly QueryCounter _queryCounter;
    private readonly GetQueryObjectUInt _getAvailable;
    private readonly GetQueryObjectUInt64 _getResult;
    private readonly GetError _getError;

    private GlGpuQueries(IntPtr genQueries, IntPtr deleteQueries, IntPtr queryCounter, IntPtr getAvailable, IntPtr getResult, IntPtr getError)
    {
        _genQueries = Marshal.GetDelegateForFunctionPointer<GenQueries>(genQueries);
        _deleteQueries = Marshal.GetDelegateForFunctionPointer<DeleteQueries>(deleteQueries);
        _queryCounter = Marshal.GetDelegateForFunctionPointer<QueryCounter>(queryCounter);
        _getAvailable = Marshal.GetDelegateForFunctionPointer<GetQueryObjectUInt>(getAvailable);
        _getResult = Marshal.GetDelegateForFunctionPointer<GetQueryObjectUInt64>(getResult);
        _getError = Marshal.GetDelegateForFunctionPointer<GetError>(getError);
    }

    // Loaded once: asking again while there is no context allocates nothing.
    private static GetCurrentContext _currentContext;
    private static ExtensionSupported _extensionSupported;
    private static GetProcAddress _getProcAddress;

    public static GpuQuerySupport Open()
    {
        if (_getProcAddress == null && !TryLoadSdl())
        {
            return new GpuQuerySupport(null, "SDL could not be loaded.", true);
        }

        if (_currentContext() == IntPtr.Zero)
        {
            return new GpuQuerySupport(null, "No OpenGL context to measure yet.", false);
        }

        if (_extensionSupported("GL_ARB_timer_query") == 0)
        {
            return new GpuQuerySupport(null, "The graphics card has no timer queries (GL_ARB_timer_query).", true);
        }

        var genQueries = _getProcAddress("glGenQueries");
        var deleteQueries = _getProcAddress("glDeleteQueries");
        var queryCounter = _getProcAddress("glQueryCounter");
        var getAvailable = _getProcAddress("glGetQueryObjectuiv");
        var getResult = _getProcAddress("glGetQueryObjectui64v");
        var getError = _getProcAddress("glGetError");
        if (genQueries == IntPtr.Zero || deleteQueries == IntPtr.Zero || queryCounter == IntPtr.Zero
            || getAvailable == IntPtr.Zero || getResult == IntPtr.Zero || getError == IntPtr.Zero)
        {
            return new GpuQuerySupport(null, "The graphics driver does not give the timer query functions.", true);
        }

        return new GpuQuerySupport(new GlGpuQueries(genQueries, deleteQueries, queryCounter, getAvailable, getResult, getError), null, true);
    }

    private static bool TryLoadSdl()
    {
        IntPtr sdl = IntPtr.Zero;
        for (int i = 0; i < SdlNames.Length && sdl == IntPtr.Zero; i++)
        {
            NativeLibrary.TryLoad(SdlNames[i], typeof(GlGpuQueries).Assembly, null, out sdl);
        }

        if (sdl == IntPtr.Zero
            || !NativeLibrary.TryGetExport(sdl, "SDL_GL_GetCurrentContext", out var currentContextAddress)
            || !NativeLibrary.TryGetExport(sdl, "SDL_GL_ExtensionSupported", out var extensionAddress)
            || !NativeLibrary.TryGetExport(sdl, "SDL_GL_GetProcAddress", out var procAddressAddress))
        {
            return false;
        }

        _currentContext = Marshal.GetDelegateForFunctionPointer<GetCurrentContext>(currentContextAddress);
        _extensionSupported = Marshal.GetDelegateForFunctionPointer<ExtensionSupported>(extensionAddress);
        _getProcAddress = Marshal.GetDelegateForFunctionPointer<GetProcAddress>(procAddressAddress);
        return true;
    }

    public int Create()
    {
        _genQueries(1, out uint query);
        return (int)query;
    }

    public void Delete(int query)
    {
        uint name = (uint)query;
        _deleteQueries(1, in name);
    }

    public void Timestamp(int query) => _queryCounter((uint)query, TimestampTarget);

    public bool IsReady(int query)
    {
        _getAvailable((uint)query, QueryResultAvailable, out uint available);
        return available != 0;
    }

    public ulong Nanoseconds(int query)
    {
        _getResult((uint)query, QueryResult, out ulong result);
        return result;
    }

    /// <summary>The pending OpenGL error, 0 when there is none; it is cleared.</summary>
    public int Error() => _getError();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate IntPtr GetCurrentContext();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int ExtensionSupported([MarshalAs(UnmanagedType.LPStr)] string extension);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate IntPtr GetProcAddress([MarshalAs(UnmanagedType.LPStr)] string function);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void GenQueries(int count, out uint query);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void DeleteQueries(int count, in uint query);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void QueryCounter(uint query, int target);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void GetQueryObjectUInt(uint query, int parameter, out uint value);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void GetQueryObjectUInt64(uint query, int parameter, out ulong value);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int GetError();
}
