using CasaEngine.Framework.Rendering.FrozenFrames;
using Xunit;

namespace CasaEngine.Tests.Rendering.FrozenFrames;

/// <summary>
/// E19.TR-4a, T1a: the pure drawing decision (D-TR4A-7). The old rule is the condition of
/// <c>RenderPipeline.Render</c>: <c>IsBackBuffer &amp;&amp; initialRenderTarget == null &amp;&amp; Shadows.Enabled
/// &amp;&amp; ClearColorBuffer</c>.
/// </summary>
public class FrameCapturePlannerTests
{
    /// <summary>An eligible target view with the retention on, shadows off, nothing requested.</summary>
    private static FrameCaptureInputs Eligible() => new(
        ShadowsEnabled: false,
        ClearColorBuffer: true,
        InitialTargetIsBackBuffer: true,
        SurfaceIsBackBuffer: true,
        ViewRectangleIsEmpty: false,
        RetentionEnabled: true,
        IsTargetView: true,
        CaptureRequested: false,
        RetainedFrameValid: true);

    [Theory]
    // shadows, clear, initialIsBackBuffer, surfaceIsBackBuffer -> shadows && clear && initial && surface
    [InlineData(false, false, false, false, false)]
    [InlineData(false, false, false, true, false)]
    [InlineData(false, false, true, false, false)]
    [InlineData(false, false, true, true, false)]
    [InlineData(false, true, false, false, false)]
    [InlineData(false, true, false, true, false)]
    [InlineData(false, true, true, false, false)]
    [InlineData(false, true, true, true, false)]
    [InlineData(true, false, false, false, false)]
    [InlineData(true, false, false, true, false)]
    [InlineData(true, false, true, false, false)]
    [InlineData(true, false, true, true, false)]
    [InlineData(true, true, false, false, false)]
    [InlineData(true, true, false, true, false)]
    [InlineData(true, true, true, false, false)]
    [InlineData(true, true, true, true, true)]
    public void WithoutRetention_TheOldRuleHolds(bool shadows, bool clear, bool initialIsBackBuffer, bool surfaceIsBackBuffer, bool expected)
    {
        var inputs = Eligible() with
        {
            ShadowsEnabled = shadows,
            ClearColorBuffer = clear,
            InitialTargetIsBackBuffer = initialIsBackBuffer,
            SurfaceIsBackBuffer = surfaceIsBackBuffer,
            RetentionEnabled = false,
        };

        Assert.Equal(expected, FrameCapturePlanner.Plan(in inputs).UseSceneRt);
    }

    [Fact]
    public void Retention_OnTheTargetView_RedirectsEvenWithoutShadows()
    {
        var inputs = Eligible();

        Assert.False(inputs.ShadowsEnabled);
        Assert.True(FrameCapturePlanner.Plan(in inputs).UseSceneRt);
    }

    [Fact]
    public void Retention_IgnoresANonTargetView()
    {
        var inputs = Eligible() with { IsTargetView = false };

        Assert.False(FrameCapturePlanner.Plan(in inputs).UseSceneRt);
    }

    [Theory]
    [InlineData(false, true, true, false)] // no colour clear
    [InlineData(true, false, true, false)] // initial target is not the back buffer
    [InlineData(true, true, false, false)] // surface is a render target
    [InlineData(true, true, true, true)]   // empty rectangle
    public void Retention_NeedsAClearedBackBufferView(bool clear, bool initialIsBackBuffer, bool surfaceIsBackBuffer, bool emptyRectangle)
    {
        var inputs = Eligible() with
        {
            ClearColorBuffer = clear,
            InitialTargetIsBackBuffer = initialIsBackBuffer,
            SurfaceIsBackBuffer = surfaceIsBackBuffer,
            ViewRectangleIsEmpty = emptyRectangle,
        };

        Assert.False(FrameCapturePlanner.Plan(in inputs).UseSceneRt);
    }

    [Fact]
    public void Request_OnTheTargetView_CopiesWhenAFrameIsRetained()
    {
        var inputs = Eligible() with { CaptureRequested = true };

        var plan = FrameCapturePlanner.Plan(in inputs);

        Assert.True(plan.UseSceneRt);
        Assert.True(plan.CopyRetainedFrameToCapture);
        Assert.False(plan.CaptureUnavailable);
    }

    [Theory]
    [InlineData("invalid retained frame")]
    [InlineData("option off")]
    [InlineData("ineligible view")]
    public void Request_WithoutARetainedFrame_IsUnavailable(string cause)
    {
        var inputs = Eligible() with { CaptureRequested = true };
        inputs = cause switch
        {
            "invalid retained frame" => inputs with { RetainedFrameValid = false },
            "option off" => inputs with { RetentionEnabled = false },
            _ => inputs with { ClearColorBuffer = false },
        };

        var plan = FrameCapturePlanner.Plan(in inputs);

        Assert.False(plan.CopyRetainedFrameToCapture);
        Assert.True(plan.CaptureUnavailable);
    }

    [Fact]
    public void Request_OnANonTargetView_StaysPending()
    {
        var inputs = Eligible() with { CaptureRequested = true, IsTargetView = false };

        var plan = FrameCapturePlanner.Plan(in inputs);

        Assert.False(plan.CopyRetainedFrameToCapture);
        Assert.False(plan.CaptureUnavailable);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NoRequest_NeverCopiesNorFails(bool retainedFrameValid)
    {
        var inputs = Eligible() with { CaptureRequested = false, RetainedFrameValid = retainedFrameValid };

        var plan = FrameCapturePlanner.Plan(in inputs);

        Assert.False(plan.CopyRetainedFrameToCapture);
        Assert.False(plan.CaptureUnavailable);
    }

    // ---- Screen feedback pass (ADR-0284) ----

    [Fact]
    public void ScreenFeedback_ForcesTheSceneTarget_OnlyOnTheEligibleTargetView()
    {
        var inputs = Eligible() with { RetentionEnabled = false, ScreenFeedbackActive = true };

        var plan = FrameCapturePlanner.Plan(in inputs);

        Assert.True(plan.UseSceneRt);
        Assert.True(plan.ScreenFeedbackEligible);
        Assert.False(plan.RetainThisFrame);
    }

    [Fact]
    public void ScreenFeedback_Inactive_ForcesNothing()
    {
        var inputs = Eligible() with { RetentionEnabled = false, ScreenFeedbackActive = false };

        var plan = FrameCapturePlanner.Plan(in inputs);

        Assert.False(plan.UseSceneRt);
        Assert.False(plan.ScreenFeedbackEligible);
    }

    [Theory]
    [InlineData("not the target view")]
    [InlineData("no colour clear")]
    [InlineData("initial target is not the back buffer")]
    [InlineData("surface is a render target")]
    [InlineData("empty rectangle")]
    public void ScreenFeedback_ForcesNothing_WhenAnEligibilityConditionFails(string cause)
    {
        var inputs = Eligible() with { RetentionEnabled = false, ScreenFeedbackActive = true };
        inputs = cause switch
        {
            "not the target view" => inputs with { IsTargetView = false },
            "no colour clear" => inputs with { ClearColorBuffer = false },
            "initial target is not the back buffer" => inputs with { InitialTargetIsBackBuffer = false },
            "surface is a render target" => inputs with { SurfaceIsBackBuffer = false },
            _ => inputs with { ViewRectangleIsEmpty = true },
        };

        var plan = FrameCapturePlanner.Plan(in inputs);

        Assert.False(plan.UseSceneRt);
        Assert.False(plan.ScreenFeedbackEligible);
    }

    [Fact]
    public void ScreenFeedback_WithTheRetention_StillRetainsTheFrame()
    {
        var inputs = Eligible() with { ScreenFeedbackActive = true };

        var plan = FrameCapturePlanner.Plan(in inputs);

        Assert.True(plan.UseSceneRt);
        Assert.True(plan.RetainThisFrame);
        Assert.True(plan.ScreenFeedbackEligible);
    }

    [Fact]
    public void ScreenFeedback_DoesNotChangeTheCaptureDecision()
    {
        var withoutFeedback = Eligible() with { CaptureRequested = true };
        var withFeedback = withoutFeedback with { ScreenFeedbackActive = true };

        var before = FrameCapturePlanner.Plan(in withoutFeedback);
        var after = FrameCapturePlanner.Plan(in withFeedback);

        Assert.Equal(before.CopyRetainedFrameToCapture, after.CopyRetainedFrameToCapture);
        Assert.Equal(before.CaptureUnavailable, after.CaptureUnavailable);
        Assert.Equal(before.RetainThisFrame, after.RetainThisFrame);
    }

    // ---- Screen feedback pass on a view drawn into its own target (ADR-0285) ----

    /// <summary>A target view drawn into the render target of its own surface, as a buffered virtual resolution view is.</summary>
    private static FrameCaptureInputs OnSurface() => Eligible() with
    {
        RetentionEnabled = false,
        ScreenFeedbackActive = true,
        SurfaceIsBackBuffer = false,
        SurfaceHasRenderTarget = true,
    };

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ScreenFeedbackOnSurface_IsEligible_WithoutForcingTheSceneTarget_WhateverTheInitialTarget(bool initialIsBackBuffer)
    {
        var inputs = OnSurface() with { InitialTargetIsBackBuffer = initialIsBackBuffer };

        var plan = FrameCapturePlanner.Plan(in inputs);

        Assert.True(plan.ScreenFeedbackEligible);
        Assert.True(plan.ScreenFeedbackOnSurface);
        Assert.False(plan.UseSceneRt);
        Assert.False(plan.RetainThisFrame);
    }

    [Fact]
    public void ScreenFeedbackOnSurface_IsNotEligible_WhenInactive()
    {
        var inputs = OnSurface() with { ScreenFeedbackActive = false };

        var plan = FrameCapturePlanner.Plan(in inputs);

        Assert.False(plan.ScreenFeedbackEligible);
        Assert.False(plan.ScreenFeedbackOnSurface);
    }

    [Theory]
    [InlineData("not the target view")]
    [InlineData("no colour clear")]
    [InlineData("no render target")]
    [InlineData("empty rectangle")]
    public void ScreenFeedbackOnSurface_IsNotEligible_WhenAConditionFails(string cause)
    {
        var inputs = OnSurface();
        inputs = cause switch
        {
            "not the target view" => inputs with { IsTargetView = false },
            "no colour clear" => inputs with { ClearColorBuffer = false },
            "no render target" => inputs with { SurfaceHasRenderTarget = false },
            _ => inputs with { ViewRectangleIsEmpty = true },
        };

        var plan = FrameCapturePlanner.Plan(in inputs);

        Assert.False(plan.ScreenFeedbackOnSurface);
        Assert.False(plan.UseSceneRt);
        Assert.False(plan.RetainThisFrame);
    }

    [Fact]
    public void ScreenFeedbackOnSurface_DoesNotChangeTheBackBufferCase()
    {
        var inputs = Eligible() with { RetentionEnabled = false, ScreenFeedbackActive = true };

        var plan = FrameCapturePlanner.Plan(in inputs);

        Assert.True(plan.ScreenFeedbackEligible);
        Assert.False(plan.ScreenFeedbackOnSurface);
        Assert.True(plan.UseSceneRt);
    }
}
