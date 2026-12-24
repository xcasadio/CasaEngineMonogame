using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.FrozenFrames;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.Audio;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering.ScreenTransitions;

/// <summary>Which kept image a transition draws (ADR-0456).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ScreenTransitionImageTests
{
    [Fact]
    public void AfterACaptureThatFailed_TheEarlierImageIsNotDrawn()
    {
        var rig = new HeadlessGameRig(GameplayExecutionPolicies.EditorFullGame);
        rig.AddServices(new FakeAudioBackend());
        var frozenFrame = rig.Game.FrozenFrameComponent;

        // The target of an earlier capture, still alive.
        var earlier = (RenderTarget2D)RuntimeHelpers.GetUninitializedObject(typeof(RenderTarget2D));
        GC.SuppressFinalize(earlier);
        typeof(FrameRetention).GetField("_captured", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(frozenFrame.Retention, earlier);
        frozenFrame.Service.CompleteCapture(64, 48);
        Assert.Same(earlier, rig.Game.ScreenTransitionComponent.KeptImage);

        frozenFrame.Service.RequestCapture();
        frozenFrame.Service.FailCapture();

        Assert.Null(rig.Game.ScreenTransitionComponent.KeptImage);
    }
}
