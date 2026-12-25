using System;
using System.Collections.Generic;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.DebugTools;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// The tools <see cref="DebugToolsDemo"/> adds to the registry while it runs: what a game does to show its own values in the
/// tools of the engine. A file of its own, so a test can compile it without the rest of the demos.
/// </summary>
internal sealed class DebugToolsDemoTools
{
    // What a player changes in the menu and that would follow them to the other demos, where the menu is off.
    private static readonly string[] EngineToolIds = 
        {
            "time.pause", "time.speed", "camera.free", "physics.debug_draw", "physics.debug_mode", "perf.measure", "perf.overlay",
            "draw.spatial_index", "draw.camera_occluders", "draw.skeletons", "draw.navigation", "inspect.overlay", "ui.inspect",
        };

    /// <summary>The category of the shapes the script of the demo draws.</summary>
    public const string DrawCategory = "demo";


    /// <summary>The same each time: the pause on an error stops once per message, until errors.clear.</summary>
    public const string ErrorMessage = "Debug tools demo: an error raised on demand.";

    private readonly DebugTool[] _tools;
    private readonly List<(DebugTool Tool, DebugToolValue Value)> _valuesBefore = new();

    public DebugToolsDemoTools(Action<int> dropBoxes, Func<float> readSpin, Action<float> writeSpin,
        Func<float> readLoad, Action<float> writeLoad)
    {
        _tools = new DebugTool[]
        {
            new DebugAction("demo.drop_boxes", "Drop boxes", "Demo", "Drops boxes from the top again.", dropBoxes, 8),
            new DebugNumber("demo.spin_speed", "Cube spin", "Demo", "How fast the scripted cube turns.", 0f, 4f, "turns/s", readSpin, writeSpin),
            new DebugNumber("demo.load_ms", "Extra load", "Demo", "Time the script of the cube wastes each frame, to see a hitch.",
                0f, 100f, "ms", readLoad, writeLoad),
            new DebugAction("demo.error", "Raise error", "Demo", "Logs an error, to try errors.pause.", _ => Logs.WriteError(ErrorMessage), 1),
        };
    }

    /// <summary>Notes the values of the tools of the engine, then adds those of the demo.</summary>
    public void Add(DebugToolRegistry registry)
    {
        _valuesBefore.Clear();
        foreach (string id in EngineToolIds)
        {
            if (registry.TryFind(id, out var tool))
            {
                _valuesBefore.Add((tool, registry.Read(tool)));
            }
        }

        foreach (var tool in _tools)
        {
            registry.Register(tool);
        }
    }

    /// <summary>Gives the tools of the engine the values noted by <see cref="Add"/>, then removes those of the demo.</summary>
    public void Remove(DebugToolRegistry registry)
    {
        // A tool unavailable here (no physics view in a test) refuses the write, and there is nothing to give back.
        foreach (var (tool, value) in _valuesBefore)
        {
            registry.TrySet(tool, value);
        }

        _valuesBefore.Clear();
        foreach (var tool in _tools)
        {
            registry.Unregister(tool);
        }

        // The switch of the category the script drew in: the engine keeps it until the session ends.
        if (registry.TryFind("draw.script." + DrawCategory, out var category))
        {
            registry.Unregister(category);
        }
    }
}
