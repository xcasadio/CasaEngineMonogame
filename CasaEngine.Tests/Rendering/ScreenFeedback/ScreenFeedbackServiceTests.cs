using System.Runtime.CompilerServices;
using CasaEngine.Framework.Rendering.ScreenFeedback;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering.ScreenFeedback;

/// <summary>
/// ADR-0284, T1.2: the state of the screen feedback pass and its per-tour decision, provable without a GPU. The effect
/// is an uninitialised <see cref="Effect"/>: the service only holds it.
/// </summary>
public class ScreenFeedbackServiceTests
{
    private const int Width = 640;
    private const int Height = 480;

    private static Effect AnEffect() => (Effect)RuntimeHelpers.GetUninitializedObject(typeof(Effect));

    private static ScreenFeedbackService Started()
    {
        var service = new ScreenFeedbackService();
        service.Start(AnEffect());
        return service;
    }

    /// <summary>One tour of the target view: eligible, retention off, at the default size.</summary>
    private static ScreenFeedbackDecision Tour(
        ScreenFeedbackService service, bool eligible = true, bool retain = false, int width = Width, int height = Height)
        => service.Decide(isTargetView: true, eligible, retain, width, height);

    [Fact]
    public void Start_WithANullEffect_IsRefused()
    {
        var service = new ScreenFeedbackService();

        Assert.Throws<ArgumentNullException>(() => service.Start(null!));
        Assert.False(service.IsActive);
    }

    [Fact]
    public void Start_TurnsThePassOn_AndKeepsTheEffectAndTheOptions()
    {
        var service = new ScreenFeedbackService();
        var effect = AnEffect();
        var options = new ScreenFeedbackOptions();

        service.Start(effect, options);

        Assert.True(service.IsActive);
        Assert.Same(effect, service.Effect);
        Assert.Same(options, service.Options);
        Assert.Equal(1, service.StartCount);
    }

    [Fact]
    public void Start_WithoutOptions_UsesTheDefault()
    {
        var service = Started();

        Assert.Same(ScreenFeedbackOptions.Default, service.Options);
    }

    [Fact]
    public void Step_WithoutStart_DoesNothing()
    {
        var service = new ScreenFeedbackService();

        service.Step();

        Assert.False(service.StepPending);
        Assert.Equal(ScreenFeedbackAction.None, Tour(service).Action);
    }

    [Fact]
    public void Stop_ResetsEverything()
    {
        var service = Started();
        service.Step();
        Tour(service);
        service.Step();

        service.Stop();

        Assert.False(service.IsActive);
        Assert.Null(service.Effect);
        Assert.False(service.StepPending);
        Assert.False(service.HasOutput);
        Assert.Equal(default, Tour(service));
    }

    [Fact]
    public void Stop_GivesTheLiveImageBack_ThenAStartBeginsAgainFromAnEmptyHistory()
    {
        var service = Started();
        service.Step();
        Tour(service);
        service.Stop();

        service.Start(AnEffect());
        service.Step();

        var decision = Tour(service);

        Assert.Equal(ScreenFeedbackAction.Apply, decision.Action);
        Assert.False(decision.HistoryValid);
    }

    [Fact]
    public void BeforeTheFirstStep_NothingIsDone()
    {
        var service = Started();

        Assert.Equal(ScreenFeedbackAction.None, Tour(service).Action);
    }

    [Fact]
    public void AStep_GivesOneApplyTour_ThenShowsTheLastOutput()
    {
        var service = Started();
        service.Step();

        Assert.Equal(ScreenFeedbackAction.Apply, Tour(service).Action);
        Assert.Equal(ScreenFeedbackAction.ShowLast, Tour(service).Action);
        Assert.Equal(ScreenFeedbackAction.ShowLast, Tour(service).Action);
    }

    [Fact]
    public void TwoSteps_InTheSameTour_CountForOne()
    {
        var service = Started();
        service.Step();
        service.Step();

        Assert.Equal(ScreenFeedbackAction.Apply, Tour(service).Action);
        Assert.Equal(ScreenFeedbackAction.ShowLast, Tour(service).Action);
    }

    [Fact]
    public void ANewStep_AppliesAgain()
    {
        var service = Started();
        service.Step();
        Tour(service);
        Tour(service);
        service.Step();

        Assert.Equal(ScreenFeedbackAction.Apply, Tour(service).Action);
    }

    [Fact]
    public void TheFirstStepHasNoHistory_TheNextOnesDo()
    {
        var service = Started();

        service.Step();
        Assert.False(Tour(service).HistoryValid);

        service.Step();
        Assert.True(Tour(service).HistoryValid);

        service.Step();
        Assert.True(Tour(service).HistoryValid);
    }

    [Fact]
    public void ASizeChange_EmptiesTheHistoryAgain()
    {
        var service = Started();
        service.Step();
        Tour(service);
        service.Step();
        Assert.True(Tour(service).HistoryValid);

        service.Step();
        var resized = Tour(service, width: Width * 2, height: Height * 2);

        Assert.Equal(ScreenFeedbackAction.Apply, resized.Action);
        Assert.False(resized.HistoryValid);

        service.Step();
        Assert.True(Tour(service, width: Width * 2, height: Height * 2).HistoryValid);
    }

    [Fact]
    public void ASizeChange_WithoutAStep_ShowsTheLiveImage_AndDropsTheOutput()
    {
        var service = Started();
        service.Step();
        Tour(service);

        var resized = Tour(service, width: Width * 2, height: Height * 2);

        Assert.Equal(ScreenFeedbackAction.None, resized.Action);
        Assert.False(service.HasOutput);
    }

    [Fact]
    public void ANonTargetView_IsLeftAlone_AndKeepsTheStepPending()
    {
        var service = Started();
        service.Step();

        var decision = service.Decide(isTargetView: false, eligible: true, retainThisFrame: false, Width, Height);

        Assert.Equal(default, decision);
        Assert.True(service.StepPending);
        Assert.Equal(ScreenFeedbackAction.Apply, Tour(service).Action);
    }

    [Fact]
    public void ANonTargetView_OfAnotherSize_DoesNotDropTheOutput()
    {
        var service = Started();
        service.Step();
        Tour(service);

        service.Decide(isTargetView: false, eligible: false, retainThisFrame: false, 10, 10);

        Assert.True(service.HasOutput);
        Assert.Equal(ScreenFeedbackAction.ShowLast, Tour(service).Action);
    }

    [Fact]
    public void AnIneligibleTargetView_DoesNothing_AndWarnsOncePerStart()
    {
        var service = Started();
        service.Step();

        var first = Tour(service, eligible: false);
        var second = Tour(service, eligible: false);

        Assert.Equal(ScreenFeedbackAction.None, first.Action);
        Assert.True(first.WarnIneligible);
        Assert.Equal(ScreenFeedbackAction.None, second.Action);
        Assert.False(second.WarnIneligible);

        service.Stop();
        service.Start(AnEffect());

        Assert.True(Tour(service, eligible: false).WarnIneligible);
    }

    [Fact]
    public void AnIneligibleTargetView_DoesNotConsumeTheStep()
    {
        var service = Started();
        service.Step();
        Tour(service, eligible: false);

        Assert.True(service.StepPending);
        Assert.Equal(ScreenFeedbackAction.Apply, Tour(service).Action);
    }

    [Fact]
    public void WithTheRetentionOn_TheOutputGoesBackIntoTheRetainedTarget()
    {
        var service = Started();
        service.Step();

        Assert.True(Tour(service, retain: true).CopyOutputToRetainedTarget);

        var shown = Tour(service, retain: true);
        Assert.Equal(ScreenFeedbackAction.ShowLast, shown.Action);
        Assert.True(shown.CopyOutputToRetainedTarget);
    }

    [Fact]
    public void WithoutTheRetention_TheOutputGoesBackIntoTheSceneTarget()
    {
        var service = Started();
        service.Step();

        Assert.False(Tour(service).CopyOutputToRetainedTarget);
        Assert.False(Tour(service).CopyOutputToRetainedTarget);
    }

    [Fact]
    public void ARestart_WhileActive_StartsAgainFromAnEmptyHistory()
    {
        var service = Started();
        service.Step();
        Tour(service);

        service.Start(AnEffect());

        Assert.False(service.HasOutput);
        service.Step();
        Assert.False(Tour(service).HistoryValid);
        Assert.Equal(2, service.StartCount);
    }

    // ---- ADR-0290: the scope ----

    [Fact]
    public void TheScopeIsView_ByDefault()
    {
        Assert.Equal(ScreenFeedbackScope.View, new ScreenFeedbackOptions().Scope);
        Assert.Equal(ScreenFeedbackScope.View, ScreenFeedbackOptions.Default.Scope);
        Assert.Equal(ScreenFeedbackScope.View, new ScreenFeedbackService().Scope);
        Assert.Equal(ScreenFeedbackScope.View, Started().Scope);
    }

    [Fact]
    public void TheScopeOfStart_IsKeptUntilStop()
    {
        var service = new ScreenFeedbackService();
        service.Start(AnEffect(), new ScreenFeedbackOptions { Scope = ScreenFeedbackScope.Window });

        Assert.Equal(ScreenFeedbackScope.Window, service.Scope);
        service.Step();
        Tour(service);
        Assert.Equal(ScreenFeedbackScope.Window, service.Scope);

        service.Stop();

        Assert.Equal(ScreenFeedbackScope.View, service.Scope);
    }

    [Fact]
    public void ARestart_TakesTheNewScope()
    {
        var service = new ScreenFeedbackService();
        service.Start(AnEffect(), new ScreenFeedbackOptions { Scope = ScreenFeedbackScope.Window });

        service.Start(AnEffect());

        Assert.Equal(ScreenFeedbackScope.View, service.Scope);
    }

    [Fact]
    public void AWindowResize_GivesAnInvalidHistory_AtTheSizeTheServiceIsGiven()
    {
        // In the window scope the pipeline gives the service the size of the window, not the size of the view.
        var service = new ScreenFeedbackService();
        service.Start(AnEffect(), new ScreenFeedbackOptions { Scope = ScreenFeedbackScope.Window });

        service.Step();
        Assert.False(Tour(service, width: 256, height: 192).HistoryValid);
        service.Step();
        Assert.True(Tour(service, width: 256, height: 192).HistoryValid);

        service.Step();
        var resized = Tour(service, width: 320, height: 200);

        Assert.Equal(ScreenFeedbackAction.Apply, resized.Action);
        Assert.False(resized.HistoryValid);
    }
}
