using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>What the debug line renderer keeps before a flush: no device is needed to add lines.</summary>
public class Line3dRendererTests
{
    [Fact]
    public void MoreLinesThanOneBatch_AreAllKept()
    {
        var rig = new Rig();

        rig.Add(6000);

        Assert.Equal(6000, rig.Lines.PendingLineCount);
        Assert.Equal(0, rig.Lines.FrameDroppedLineCount);
    }

    [Fact]
    public void LinesBeyondTheMaximum_AreDroppedAndCounted_BothListsTogether()
    {
        var rig = new Rig();

        rig.Add(Line3dRendererComponent.MaximumLinesPerView - 1);
        rig.Lines.AddOverlayLine(Vector3.Zero, Vector3.One, Color.Red);
        rig.Lines.AddOverlayLine(Vector3.Zero, Vector3.One, Color.Red);
        rig.Add(2);

        Assert.Equal(Line3dRendererComponent.MaximumLinesPerView, rig.Lines.PendingLineCount);
        Assert.Equal(3, rig.Lines.FrameDroppedLineCount);

        rig.Lines.Update(new GameTime());

        Assert.Equal(0, rig.Lines.FrameDroppedLineCount);
    }

    [Fact]
    public void AddingLines_AllocatesNothingOnceTheListsHaveGrown()
    {
        var rig = new Rig();
        rig.Add(6000);
        rig.Lines.AddOverlayLine(Vector3.Zero, Vector3.One, Color.Red);
        rig.Clear();

        long before = AllocationWindow.Start();
        rig.Add(6000);
        rig.Lines.AddOverlayLine(Vector3.Zero, Vector3.One, Color.Red);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
    }

    private sealed class Rig
    {
        public Rig()
        {
            // A game without its constructor, so no window: the component only needs the component list.
            var game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(game, new GameComponentCollection());
            Lines = new Line3dRendererComponent(game);
        }

        public Line3dRendererComponent Lines { get; }

        public void Add(int count)
        {
            for (int index = 0; index < count; index++)
            {
                Lines.AddLine(Vector3.Zero, Vector3.One, Color.White);
            }
        }

        // The lines are dropped by the flush of a view, which needs a device.
        public void Clear() => typeof(Line3dRendererComponent)
            .GetMethod("Clear", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(Lines, null);
    }
}
