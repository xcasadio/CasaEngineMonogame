using CasaEngine.Demos.Demos;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Tests.Application;
using Xunit;

namespace CasaEngine.Tests.DebugTools;

/// <summary>The two tools of the debug tools demo, which come and go with it.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class DebugToolsDemoTests
{
    [Fact]
    public void TheToolsOfTheDemo_AreAddedThenRemovedWithIt()
    {
        var registry = new HeadlessGameRig().Game.DebugTools;
        int dropped = 0;
        float spin = 1f;
        var tools = new DebugToolsDemoTools(count => dropped += count, () => spin, value => spin = value);

        // Twice: the demo can be left and entered again.
        for (int i = 0; i < 2; i++)
        {
            tools.Add(registry);
            Assert.True(registry.TryFind("demo.drop_boxes", out var drop));
            Assert.True(registry.TryFind("demo.spin_speed", out var speed));

            Assert.True(registry.TryRun(drop, 3).Succeeded);
            Assert.True(registry.TrySet(speed, DebugToolValue.Number(2f)).Succeeded);
            Assert.Equal(2f, spin);

            tools.Remove(registry);
            Assert.False(registry.TryFind("demo.drop_boxes", out _));
            Assert.False(registry.TryFind("demo.spin_speed", out _));
        }

        Assert.Equal(6, dropped);
    }
}
