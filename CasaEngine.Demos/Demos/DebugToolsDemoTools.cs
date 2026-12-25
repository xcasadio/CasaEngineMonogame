using System;
using CasaEngine.Framework.DebugTools;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// The tools <see cref="DebugToolsDemo"/> adds to the registry while it runs: what a game does to show its own values in the
/// tools of the engine. A file of its own, so a test can compile it without the rest of the demos.
/// </summary>
internal sealed class DebugToolsDemoTools
{
    private readonly DebugTool[] _tools;

    public DebugToolsDemoTools(Action<int> dropBoxes, Func<float> readSpin, Action<float> writeSpin)
    {
        _tools = new DebugTool[]
        {
            new DebugAction("demo.drop_boxes", "Drop boxes", "Demo", "Drops boxes from the top again.", dropBoxes, 8),
            new DebugNumber("demo.spin_speed", "Cube spin", "Demo", "How fast the scripted cube turns.", 0f, 4f, "turns/s", readSpin, writeSpin),
        };
    }

    public void Add(DebugToolRegistry registry)
    {
        foreach (var tool in _tools)
        {
            registry.Register(tool);
        }
    }

    public void Remove(DebugToolRegistry registry)
    {
        foreach (var tool in _tools)
        {
            registry.Unregister(tool);
        }
    }
}
