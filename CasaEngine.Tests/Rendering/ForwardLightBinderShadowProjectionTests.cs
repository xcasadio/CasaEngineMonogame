using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Rendering.Shadows;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// What <see cref="ForwardLightBinder"/> hands to the receiver shaders for the two projections of the directional shadow map
/// (ADR-0147): the linear depth range of the <see cref="ShadowLight"/> (0 and 0 for the orthographic map and without a shadow)
/// and the fade band measured against the extent of the map. The binder only binds a light that has a shadow atlas, which is a
/// render target, so the cases need a device (skipped where none can be created); they only create a 4x4 target.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class ForwardLightBinderShadowProjectionTests
{
    private static readonly Vector3 LightDirection = new(-0.5f, -1.0f, -0.5f);

    [GpuFact]
    public void Perspective_BindsTheLinearDepthOfTheShadowLight()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            ForwardLightBindingSnapshot snapshot = Snapshot(settings =>
            {
                settings.Projection = ShadowProjection.Perspective;
                settings.NearPlane = 2.0f;
                settings.FarPlane = 220.0f;
            });

            Assert.Equal(1, snapshot.ActiveShadowLightCount);
            Assert.Equal(2.0f, snapshot.ShadowLinearDepthNear);
            Assert.InRange(Math.Abs(snapshot.ShadowLinearDepthScale - 1.0f / (220.0f - 2.0f)), 0.0, 1e-9);
        });
    }

    [GpuFact]
    public void Perspective_BindsTheScaleOfTheResolvedFarPlaneWhenTheNearPlaneIsAboveIt()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            ForwardLightBindingSnapshot snapshot = Snapshot(settings =>
            {
                settings.Projection = ShadowProjection.Perspective;
                settings.NearPlane = 500.0f;
            });

            float resolvedFar = ShadowPass.ResolvePerspectiveFarPlane(500.0f, 200.0f);
            Assert.Equal(500.0f, snapshot.ShadowLinearDepthNear);
            Assert.InRange(Math.Abs(snapshot.ShadowLinearDepthScale - 1.0f / (resolvedFar - 500.0f)), 0.0, 1e-9);
            Assert.True(snapshot.ShadowLinearDepthScale > 0.0f);
        });
    }

    [GpuFact]
    public void Orthographic_BindsNoLinearDepth()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            ForwardLightBindingSnapshot snapshot = Snapshot(settings =>
            {
                // The perspective parameters have no effect while the projection is orthographic.
                settings.NearPlane = 2.0f;
                settings.FarPlane = 220.0f;
            });

            Assert.Equal(1, snapshot.ActiveShadowLightCount);
            Assert.Equal(0.0f, snapshot.ShadowLinearDepthNear);
            Assert.Equal(0.0f, snapshot.ShadowLinearDepthScale);
        });
    }

    [GpuFact]
    public void Perspective_MeasuresTheFadeBandAgainstHalfTheViewWidth()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            // ViewWidth 80: half-width 40. FadeDistance 20 is half of it.
            ForwardLightBindingSnapshot half = Snapshot(settings =>
            {
                settings.Projection = ShadowProjection.Perspective;
                settings.ViewWidth = 80.0f;
                settings.FadeDistance = 20.0f;
            });
            Assert.InRange(Math.Abs(half.ShadowFadeWidth - 0.5f), 0.0, 1e-6);

            // A band wider than the half-width is limited to it (the whole map fades).
            ForwardLightBindingSnapshot wide = Snapshot(settings =>
            {
                settings.Projection = ShadowProjection.Perspective;
                settings.ViewWidth = 80.0f;
                settings.FadeDistance = 60.0f;
            });
            Assert.Equal(1.0f, wide.ShadowFadeWidth);

            // FadeDistance is still bounded by MaxDistance, as the setting itself reads it back.
            ForwardLightBindingSnapshot bounded = Snapshot(settings =>
            {
                settings.Projection = ShadowProjection.Perspective;
                settings.ViewWidth = 80.0f;
                settings.MaxDistance = 10.0f;
                settings.FadeDistance = 30.0f;
            });
            Assert.InRange(Math.Abs(bounded.ShadowFadeWidth - 0.25f), 0.0, 1e-6);

            ForwardLightBindingSnapshot none = Snapshot(settings =>
            {
                settings.Projection = ShadowProjection.Perspective;
                settings.ViewWidth = 80.0f;
            });
            Assert.Equal(0.0f, none.ShadowFadeWidth);
        });
    }

    [GpuFact]
    public void Orthographic_KeepsTheFadeBandAgainstTheMaxDistance()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            ForwardLightBindingSnapshot snapshot = Snapshot(settings =>
            {
                settings.MaxDistance = 80.0f;
                settings.FadeDistance = 20.0f;
                settings.ViewWidth = 10.0f;
            });

            Assert.InRange(Math.Abs(snapshot.ShadowFadeWidth - 0.25f), 0.0, 1e-6);
        });
    }

    private static ForwardLightBindingSnapshot Snapshot(Action<ShadowSettings> configure)
    {
        var shadows = new ForwardShadowResources();
        shadows.Settings.Enabled = true;
        configure(shadows.Settings);

        using var atlas = new RenderTarget2D(GpuDeviceHost.Instance.GraphicsDevice, 4, 4, false, SurfaceFormat.Single, DepthFormat.None);
        shadows.ShadowMapAtlas = atlas;
        shadows.AddVisibleLight(ShadowPass.CreateDirectionalShadowLight(shadows.Settings, 0, Vector3.Zero, LightDirection, 4));

        return ForwardLightBinder.CreateSnapshot(null, shadows);
    }
}
