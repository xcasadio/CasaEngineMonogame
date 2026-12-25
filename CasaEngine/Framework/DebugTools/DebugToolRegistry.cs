using System.Collections.ObjectModel;
using System.Globalization;
using CasaEngine.Core.Logging;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.Framework.DebugTools;

/// <summary>
/// The debug tools of one game (<c>CasaEngineGame.DebugTools</c>), and the only path that reads and writes them: the menu, the
/// panel of the editor and the remote commands use it (ADR-0485). A build made with <c>CasaEngineDebugTools=false</c> keeps this
/// type, but holds no tool: see <see cref="IsAvailable"/>.
/// </summary>
public sealed class DebugToolRegistry
{
#if CASAENGINE_DEBUG_TOOLS
    private const bool IsBuiltWithTools = true;
#else
    private const bool IsBuiltWithTools = false;
#endif

    private readonly List<DebugTool> _tools = [];
    private readonly Dictionary<string, DebugTool> _toolsById = new(StringComparer.Ordinal);
    private readonly HashSet<string> _failedIds = new(StringComparer.Ordinal);
    private readonly ReadOnlyCollection<DebugTool> _view;

    // The values of the tools of the engine when the session began; null without a session.
    private List<(DebugTool Tool, DebugToolValue Value)> _sessionStart;
    private DebugTool[] _toolsAtStart;
    private bool _isEnabled;
    private bool _isMissingToolsReported;

    internal DebugToolRegistry()
    {
        _view = _tools.AsReadOnly();
    }

    /// <summary>False in a build without the tools: nothing can be registered nor enabled.</summary>
    public bool IsAvailable => IsBuiltWithTools;

    /// <summary>
    /// False by default: the tools answer no key and show nothing. Turning them off ends every effect of the tools of the
    /// engine; turning them on again starts none of them.
    /// </summary>
    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            if (value && !IsAvailable)
            {
                ReportMissingTools();
                return;
            }

            bool isTurnedOff = _isEnabled && !value;
            _isEnabled = value;
            if (isTurnedOff)
            {
                TurnedOff?.Invoke();
            }
        }
    }

    /// <summary>The key that opens and closes the in-game menu.</summary>
    public Keys MenuKey { get; set; } = Keys.F10;

    /// <summary>Changes when a tool enters or leaves.</summary>
    public int Version { get; private set; }

    /// <summary>Ends the effects of the tools of the engine; set with them.</summary>
    /// <summary>The entity chosen in the entities inspector, for the tools that act on it; held weakly.</summary>
    internal WeakReference<CasaEngine.Framework.Scene.Entities.Entity> Selection { get; } = new(null);

    internal Action TurnedOff { get; set; }

    /// <summary>What a request to pause does; set with the tools of the engine.</summary>
    internal Action<string> PauseRequested { get; set; }

    /// <summary>
    /// Asks the game to pause at the start of its next frame, for <paramref name="reason"/>, which <c>errors.last</c> gives. Does
    /// nothing while the tools are off or left out of the build.
    /// </summary>
    public void RequestPause(string reason)
    {
        ArgumentNullException.ThrowIfNull(reason);
        if (IsAvailable && IsEnabled)
        {
            PauseRequested?.Invoke(reason);
        }
    }

    /// <summary>In the order they were registered.</summary>
    public IReadOnlyList<DebugTool> Tools => _view;

    /// <summary>Adds a tool.</summary>
    /// <exception cref="ArgumentException">The id is taken, or the description is invalid.</exception>
    public void Register(DebugTool tool)
    {
        ArgumentNullException.ThrowIfNull(tool);
        if (!IsAvailable)
        {
            ReportMissingTools();
            return;
        }

        string invalid = tool.Validate();
        if (invalid != null)
        {
            throw new ArgumentException($"Debug tool '{tool.Id}': {invalid}", nameof(tool));
        }

        if (!_toolsById.TryAdd(tool.Id, tool))
        {
            throw new ArgumentException($"A debug tool '{tool.Id}' is already registered.", nameof(tool));
        }

        _tools.Add(tool);
        Version++;
    }

    public bool Unregister(DebugTool tool)
    {
        ArgumentNullException.ThrowIfNull(tool);
        int index = _tools.IndexOf(tool);
        if (index < 0)
        {
            return false;
        }

        _tools.RemoveAt(index);
        _toolsById.Remove(tool.Id);
        _failedIds.Remove(tool.Id);
        Version++;
        return true;
    }

    public bool TryFind(string id, out DebugTool tool)
    {
        ArgumentNullException.ThrowIfNull(id);
        return _toolsById.TryGetValue(id, out tool);
    }

    /// <summary>
    /// Why the tool cannot be used now, or null. A tool that throws is unavailable and the reason says the error. Ask this
    /// rather than <see cref="DebugTool.Unavailable"/>, which belongs to the tool and may throw.
    /// </summary>
    public string UnavailableReason(DebugTool tool)
    {
        ArgumentNullException.ThrowIfNull(tool);
        try
        {
            return tool.Unavailable?.Invoke();
        }
        catch (Exception exception)
        {
            return Report(tool, exception);
        }
    }

    /// <summary>Read before and after a run: a change means what was run was given up.</summary>
    internal int Interruptions(DebugAction action) => action.Interruptions?.Invoke() ?? 0;

    /// <summary>
    /// True while what an action ran is not over. False with <paramref name="error"/> when the tool cannot tell.
    /// </summary>
    internal bool IsPending(DebugAction action, out string error)
    {
        error = null;
        try
        {
            return action.IsPending?.Invoke() == true;
        }
        catch (Exception exception)
        {
            error = Report(action, exception);
            return false;
        }
    }

    /// <summary>
    /// The current value. An action has none. A tool that throws gives a value of kind <see cref="DebugToolKind.Readout"/> with
    /// the error.
    /// </summary>
    public DebugToolValue Read(DebugTool tool)
    {
        ArgumentNullException.ThrowIfNull(tool);
        try
        {
            return tool switch
            {
                DebugToggle toggle => DebugToolValue.Toggle(toggle.Read()),
                DebugNumber number => DebugToolValue.Number(number.Read()),
                DebugChoice choice => DebugToolValue.Choice(choice.Read()),
                DebugVector vector => DebugToolValue.Vector(vector.Read()),
                DebugReadout readout => DebugToolValue.Text(readout.Read()),
                _ => DebugToolValue.NoValue,
            };
        }
        catch (Exception exception)
        {
            return DebugToolValue.Text(Report(tool, exception));
        }
    }

    /// <summary>Writes a value once its kind, bounds and finiteness are checked; a refused value changes nothing.</summary>
    public DebugToolResult TrySet(DebugTool tool, in DebugToolValue value)
    {
        ArgumentNullException.ThrowIfNull(tool);
        try
        {
            string refusal = Refusal(tool);
            if (refusal != null)
            {
                return DebugToolResult.Failure(refusal);
            }

            if (tool.Kind is DebugToolKind.Readout or DebugToolKind.Action)
            {
                return DebugToolResult.Failure($"'{tool.Id}' is a {tool.Kind}: it cannot be set.");
            }

            if (value.Kind != tool.Kind)
            {
                return DebugToolResult.Failure($"'{tool.Id}' takes a {tool.Kind}, not a {value.Kind}.");
            }

            string invalid = InvalidValue(tool, value);
            if (invalid != null)
            {
                return DebugToolResult.Failure(invalid);
            }

            Write(tool, value);
            return DebugToolResult.Success;
        }
        catch (Exception exception)
        {
            return DebugToolResult.Failure(Report(tool, exception));
        }
    }

    /// <summary>Runs an action <paramref name="count"/> times, from 1 to its maximum.</summary>
    public DebugToolResult TryRun(DebugTool tool, int count = 1)
    {
        ArgumentNullException.ThrowIfNull(tool);
        try
        {
            string refusal = Refusal(tool);
            if (refusal != null)
            {
                return DebugToolResult.Failure(refusal);
            }

            if (tool is not DebugAction action)
            {
                return DebugToolResult.Failure($"'{tool.Id}' is a {tool.Kind}: it cannot be run.");
            }

            if (count < 1 || count > action.MaximumCount)
            {
                return DebugToolResult.Failure($"'{tool.Id}' runs from 1 to {action.MaximumCount} times, not {count}.");
            }

            action.Run(count);
            return DebugToolResult.Success;
        }
        catch (Exception exception)
        {
            return DebugToolResult.Failure(Report(tool, exception));
        }
    }

    /// <summary>What is registered from here belongs to the game, and the values of the tools of the engine are noted.</summary>
    internal void BeginSession()
    {
        _toolsAtStart = [.. _tools];
        _sessionStart = new List<(DebugTool, DebugToolValue)>(_tools.Count);
        foreach (var tool in _tools)
        {
            if (tool.Kind is not (DebugToolKind.Readout or DebugToolKind.Action))
            {
                var value = Read(tool);
                if (value.Kind == tool.Kind)
                {
                    _sessionStart.Add((tool, value));
                }
            }
        }
    }

    /// <summary>
    /// Removes the tools of the game, puts back those of before the session the game removed, then gives the tools of the engine
    /// the values they had when the session began. Without a session, nothing.
    /// </summary>
    internal void EndSession()
    {
        var sessionStart = _sessionStart;
        if (sessionStart == null)
        {
            return;
        }

        _sessionStart = null;
        for (int index = _tools.Count - 1; index >= 0; index--)
        {
            if (Array.IndexOf(_toolsAtStart, _tools[index]) < 0)
            {
                Unregister(_tools[index]);
            }
        }

        // What is left is part of the start; fewer means that the game removed one.
        if (_tools.Count != _toolsAtStart.Length)
        {
            _tools.Clear();
            _toolsById.Clear();
            foreach (var tool in _toolsAtStart)
            {
                _tools.Add(tool);
                _toolsById.Add(tool.Id, tool);
            }

            Version++;
        }

        _toolsAtStart = null;

        // Written directly: a tool may be unavailable once the session is over.
        foreach (var (tool, value) in sessionStart)
        {
            try
            {
                Write(tool, value);
            }
            catch (Exception exception)
            {
                Report(tool, exception);
            }
        }
    }

    private static void Write(DebugTool tool, in DebugToolValue value)
    {
        switch (tool)
        {
            case DebugToggle toggle:
                toggle.Write(value.AsBool());
                break;
            case DebugNumber number:
                number.Write(value.AsNumber());
                break;
            case DebugChoice choice:
                choice.Write(value.AsChoice());
                break;
            case DebugVector vector:
                vector.Write(value.AsVector());
                break;
        }
    }

    /// <summary>Why the tool cannot be used now, or null.</summary>
    private string Refusal(DebugTool tool)
    {
        if (!_toolsById.TryGetValue(tool.Id, out var registered) || !ReferenceEquals(registered, tool))
        {
            return $"'{tool.Id}' is not registered.";
        }

        string reason = UnavailableReason(tool);
        return reason == null ? null : $"'{tool.Id}' is not available: {reason}";
    }

    private string InvalidValue(DebugTool tool, in DebugToolValue value)
    {
        switch (tool)
        {
            case DebugNumber number:
                float asked = value.AsNumber();
                // NaN fails both comparisons.
                return asked >= number.Minimum && asked <= number.Maximum
                    ? null
                    : string.Create(CultureInfo.InvariantCulture,
                        $"'{tool.Id}' takes a number from {number.Minimum} to {number.Maximum}, not {asked}; it is {number.Read()}.");
            case DebugChoice choice:
                int index = value.AsChoice();
                return index >= 0 && index < choice.Options.Count
                    ? null
                    : $"'{tool.Id}' takes one of: {string.Join(", ", choice.Options)}. There is no choice {index}; it is {choice.Read()}.";
            case DebugVector vector:
                Vector3 point = value.AsVector();
                return float.IsFinite(point.X) && float.IsFinite(point.Y) && float.IsFinite(point.Z)
                    ? null
                    : string.Create(CultureInfo.InvariantCulture,
                        $"'{tool.Id}' takes three finite numbers, not {point}; it is {vector.Read()}.");
            default:
                return null;
        }
    }

    // A tool of a game must not break the editor nor the loop: its exception is logged once and given back as text.
    private string Report(DebugTool tool, Exception exception)
    {
        string error = $"Debug tool '{tool.Id}' failed: {exception.Message}";
        if (_failedIds.Add(tool.Id))
        {
            Logs.WriteError($"{error}{Environment.NewLine}{exception.StackTrace}");
        }

        return error;
    }

    private void ReportMissingTools()
    {
        if (_isMissingToolsReported)
        {
            return;
        }

        _isMissingToolsReported = true;
        Logs.WriteWarning("This build of CasaEngine has no debug tools (CasaEngineDebugTools=false).");
    }
}
