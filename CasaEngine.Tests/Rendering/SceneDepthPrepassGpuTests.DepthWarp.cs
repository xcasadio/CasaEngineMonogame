using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.Shadows;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The depth warp in the depth and shadow draws (ADR-0322, T2.3), on a real device: the static and skinned scene depth draws and the
/// static and skinned shadow casters move their vertices like the colour pass does (the covered rows of the target shrink with the
/// warp, the written depth is unchanged for a wall facing the camera), and each draw site writes the constants of the view it draws
/// with and the view-projection of its own pass (the camera's for the depth, the light's for the shadows) without depending on
/// <c>BindGlobals</c>.
/// </summary>
public partial class SceneDepthPrepassGpuTests
{
    // A wall of half-size 10 facing the camera, centred on the pivot height 0, so the warp scales its height about 0.
    private const float WallHalfSize = 10.0f;

    private static ResolvedEnvironmentSettings WarpSettings(float strength)
    {
        return new ResolvedEnvironmentSettings
        {
            DepthWarpEnabled = strength > 0.0f,
            DepthWarpPivotHeight = 0.0f,
            DepthWarpStrength = strength,
        };
    }

    private static int CountRowsBelow(float[] values, int column, float limit)
    {
        int rows = 0;
        for (int y = 0; y < Size; y++)
        {
            if (values[y * Size + column] < limit)
            {
                rows++;
            }
        }

        return rows;
    }

    private static RenderFrame OffsetFrame(RenderFrame frame)
    {
        // A second camera of the same view: elsewhere, looking elsewhere, so none of the three constants can match the first.
        var eye = new Vector3(30.0f, 12.0f, 5.0f);
        Matrix view = Matrix.CreateLookAt(eye, new Vector3(0.0f, 0.0f, -20.0f), Vector3.Up);
        return new RenderFrame(view, frame.Projection, eye, frame.ViewportRect);
    }

    private static void AssertWarpConstants(Effect effect, in RenderFrame frame, in ResolvedEnvironmentSettings environment, in Matrix passViewProjection, string site)
    {
        Vector3 forward = DepthWarpShaderBinder.GetCameraForward(frame.View);
        AssertVector4(site, new Vector4(frame.CameraPosition, environment.DepthWarpStrength), effect.Parameters[ShaderParameterNames.WarpEyeStrength].GetValueVector4());
        AssertVector4(site, new Vector4(forward, environment.DepthWarpPivotHeight), effect.Parameters[ShaderParameterNames.WarpForwardPivot].GetValueVector4());
        AssertVector4(site, DepthWarpShaderBinder.GetViewProjectionRowY(in passViewProjection), effect.Parameters[ShaderParameterNames.WarpViewProjRowY].GetValueVector4());
    }

    private static void AssertVector4(string site, Vector4 expected, Vector4 actual)
    {
        Assert.True(
            MathF.Abs(expected.X - actual.X) < 1e-4f && MathF.Abs(expected.Y - actual.Y) < 1e-4f
            && MathF.Abs(expected.Z - actual.Z) < 1e-4f && MathF.Abs(expected.W - actual.W) < 1e-4f,
            $"{site}: expected {expected}, found {actual}");
    }

    /// <summary>
    /// The compiler may trim the world matrix to the 4x3 the vertex shader reads, so the values are compared as a set: the twelve
    /// elements of the first three columns (the translation row included) of the expected matrix.
    /// </summary>
    private static void AssertWorld(string site, Matrix expected, EffectParameter parameter)
    {
        float[] actual = parameter.GetValueSingleArray();
        float[] elements =
        {
            expected.M11, expected.M12, expected.M13, expected.M21, expected.M22, expected.M23,
            expected.M31, expected.M32, expected.M33, expected.M41, expected.M42, expected.M43,
        };
        float[] found = actual.Length == 16
            ? new[] { actual[0], actual[1], actual[2], actual[4], actual[5], actual[6], actual[8], actual[9], actual[10], actual[12], actual[13], actual[14] }
            : actual;
        Array.Sort(elements);
        Array.Sort(found);
        Assert.Equal(elements.Length, found.Length);
        for (int i = 0; i < elements.Length; i++)
        {
            Assert.True(MathF.Abs(elements[i] - found[i]) < 1e-4f, $"{site}: world element {i} expected {elements[i]}, found {found[i]}");
        }
    }

    private static RenderItem WallItem(Rig rig, StaticModelMesh mesh, MaterialBase material, float distance)
    {
        var item = rig.StaticItem(mesh, material, distance);
        item.World = Matrix.CreateScale(WallHalfSize) * Matrix.CreateTranslation(0.0f, 0.0f, -distance);
        return item;
    }

    private void RunStaticDepth(Rig rig, List<RenderItem> items, in RenderFrame frame, in ResolvedEnvironmentSettings environment)
    {
        var context = rig.Context(rig.Stats);
        context.Frame = frame;
        context.Environment = environment;
        rig.Pass.Execute(context, items, new RenderStateCache(), new ShaderBindCache(), null!);
    }

    private static ShadowSettingsRig CreateShadowRig(Rig rig, float strength)
    {
        var shadows = new ForwardShadowResources();
        shadows.Settings.Enabled = true;
        shadows.Settings.Resolution = Size;
        shadows.Settings.MaxDistance = Size / 2.0f;
        shadows.Settings.DepthRange = 0.0f;

        var lighting = new LightingContext();
        lighting.AddDirectionalLight(new CasaEngine.Framework.Rendering.DirectionalLight(-Vector3.UnitZ, Vector3.One, Vector3.One, 1.0f, castShadows: true));
        Assert.Equal(1, lighting.ActiveDirectionalLightCount);

        var context = rig.Context(rig.Stats);
        context.Lighting = lighting;
        context.Shadows = shadows;
        context.Environment = WarpSettings(strength);
        return new ShadowSettingsRig(context, shadows);
    }

    private readonly record struct ShadowSettingsRig(RenderContext Context, ForwardShadowResources Shadows);

    private static float[] ReadAtlas(Rig rig, RenderTarget2D atlas)
    {
        Assert.Equal(SurfaceFormat.Single, atlas.Format);
        rig.Device.SetRenderTarget(null);
        var values = new float[atlas.Width * atlas.Height];
        atlas.GetData(values);
        return values;
    }

    [GpuFact]
    public void TheStaticDepthDraw_WarpsTheWallLikeTheColourPass_AndKeepsItsDepthForAWallFacingTheCamera()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            var material = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone };
            const float distance = 50.0f;
            var quad = rig.Quad(material, left: true);
            var frame = rig.Context(rig.Stats).Frame;
            int column = Size / 2 - 5;

            // Without warp the wall spans 10 / (50 tan 30 deg) = 35 % of the half height, 11 rows above and below the centre.
            rig.Begin();
            RunStaticDepth(rig, new List<RenderItem> { WallItem(rig, quad, material, distance) }, in frame, WarpSettings(0.0f));
            var plain = rig.ReadDepth();
            int plainRows = CountRowsBelow(plain, column, Background);

            // With k = 0.01 the scale at 50 units is 0.5: the wall is half as high, and still at 50 units from the camera plane.
            rig.Begin();
            RunStaticDepth(rig, new List<RenderItem> { WallItem(rig, quad, material, distance) }, in frame, WarpSettings(0.01f));
            var warped = rig.ReadDepth();
            int warpedRows = CountRowsBelow(warped, column, Background);

            _output.WriteLine($"Static depth wall: {plainRows} rows without warp, {warpedRows} rows with the warp.");
            Assert.InRange(plainRows, 20, 24);
            Assert.InRange(warpedRows, 9, 13);
            Assert.True(MathF.Abs(warped[(Size / 2) * Size + column] - distance) <= 0.5f, $"the warped wall reads {warped[(Size / 2) * Size + column]}");
        });
    }

    [GpuFact]
    public void TheSkinnedDepthDraw_WarpsTheWallLikeTheColourPass_InBothSkinningModes()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            var effect = GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.SkinEffectContentName);
            var shader = new ShaderWrapper(effect);
            using var texture = new Texture2D(rig.Device, 1, 1);
            texture.SetData(new[] { Color.White });
            var frame = rig.Context(rig.Stats).Frame;
            int column = Size / 2 - 5;

            // The quad has a half-size of 100 and the world scales it by 0.1: a wall of half-size 10 at 50 units.
            Matrix world = Matrix.CreateScale(0.1f);
            foreach (var mode in new[] { SkinningMode.LinearBlend, SkinningMode.DualQuaternion })
            {
                var mesh = SkinnedQuad(rig.Device, texture, left: true);
                var pose = new TestPose(500.0f);
                int[] rows = new int[2];
                float[] centre = new float[2];
                for (int i = 0; i < 2; i++)
                {
                    rig.Begin();
                    var context = rig.Context(rig.Stats);
                    context.Environment = WarpSettings(i == 0 ? 0.0f : 0.01f);
                    Assert.True(rig.Prepass.BeginDraw(rig.Device));
                    try
                    {
                        SkinnedMeshRendererComponent.DrawSceneDepthMesh(
                            shader, mesh, world, pose, mode, texture, 0.0f, RasterizerState.CullNone, SamplerState.PointClamp, in context);
                    }
                    finally
                    {
                        rig.Prepass.EndDraw(rig.Device);
                    }

                    var depth = rig.ReadDepth();
                    rows[i] = CountRowsBelow(depth, column, Background);
                    centre[i] = depth[(Size / 2) * Size + column];
                }

                _output.WriteLine($"Skinned depth wall, {mode}: {rows[0]} rows without warp, {rows[1]} rows with the warp.");
                Assert.InRange(rows[0], 20, 24);
                Assert.InRange(rows[1], 9, 13);
                Assert.True(MathF.Abs(centre[1] - 50.0f) <= 0.5f, $"{mode}: the warped wall reads {centre[1]}");
            }
        });
    }

    [GpuFact]
    public void TheStaticShadowCaster_IsWarpedWithTheCameraOfTheView_AndProjectedWithTheLight()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            var material = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone };
            var effect = GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.ShadowDepthContentName);
            var pass = new ShadowPass { ShadowShader = new ShaderWrapper(effect) };
            const float distance = 20.0f;
            var quad = rig.Quad(material, left: true);
            int[] rows = new int[2];

            // The light travels along -Z and the map covers 64 units with 64 texels: one texel per unit. The wall is 20 rows high
            // without warp; with k = 0.025 the scale at 20 units is 0.5, so 10 rows.
            for (int i = 0; i < 2; i++)
            {
                rig.Begin();
                var shadowRig = CreateShadowRig(rig, i == 0 ? 0.0f : 0.025f);
                var items = new List<RenderItem> { WallItem(rig, quad, material, distance) };
                var context = shadowRig.Context;
                pass.Execute(context, items, new RenderStateCache(), new ShaderBindCache(), null!);
                var atlas = ReadAtlas(rig, shadowRig.Shadows.ShadowMapAtlas!);
                rows[i] = CountRowsBelow(atlas, Size / 2 - 5, 0.999f);
            }

            _output.WriteLine($"Static shadow wall: {rows[0]} rows without warp, {rows[1]} rows with the warp.");
            Assert.InRange(rows[0], 19, 21);
            Assert.InRange(rows[1], 9, 11);
        });
    }

    [GpuFact]
    public void TheSkinnedShadowCaster_IsWarpedWithTheCameraOfTheView_InBothSkinningModes()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            using var atlas = new RenderTarget2D(rig.Device, Size, Size, false, SurfaceFormat.Single, DepthFormat.Depth24, 0, RenderTargetUsage.PreserveContents);
            var mesh = SkinnedQuad(rig.Device, texture: null, left: true);
            mesh.IsDoubleSided = true;
            var model = new RiggedModel { Meshes = new[] { mesh } };
            try
            {
                var pose = new TestPose(200.0f);
                foreach (var mode in new[] { SkinningModeSelection.LinearBlend, SkinningModeSelection.DualQuaternion })
                {
                    // One renderer per mode: it keeps the meshes it was given until its flush.
                    using var scope = new RendererScope(GpuDeviceHost.Instance.Game);
                    var renderer = scope.Renderer;
                    renderer.AddMesh(model, Matrix.CreateScale(0.1f), pose, mode);
                    int[] rows = new int[2];
                    for (int i = 0; i < 2; i++)
                    {
                        rig.Begin();
                        var shadowRig = CreateShadowRig(rig, i == 0 ? 0.0f : 0.025f);
                        var settings = shadowRig.Shadows.Settings;
                        ShadowLight light = ShadowPass.CreateDirectionalShadowLight(
                            settings, 0, shadowRig.Context.Frame.CameraPosition, -Vector3.UnitZ, Size);
                        shadowRig.Shadows.ShadowMapAtlas = atlas;
                        shadowRig.Shadows.AddVisibleLight(light);

                        rig.Device.SetRenderTarget(atlas);
                        rig.Device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, Vector4.One, 1.0f, 0);
                        rig.Device.SetRenderTarget(rig.Hdr);

                        var context = shadowRig.Context;
                        renderer.DrawShadowCasters(in context);
                        rows[i] = CountRowsBelow(ReadAtlas(rig, atlas), Size / 2 - 5, 0.999f);
                    }

                    _output.WriteLine($"Skinned shadow wall, {mode}: {rows[0]} rows without warp, {rows[1]} rows with the warp.");
                    Assert.InRange(rows[0], 19, 21);
                    Assert.InRange(rows[1], 9, 11);
                }
            }
            finally
            {
                model.Dispose();
            }
        });
    }

    [GpuFact]
    public void EveryDepthAndShadowDraw_WritesTheConstantsOfTheViewItDraws_AndTheViewProjectionOfItsOwnPass()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            var content = GpuDeviceHost.Instance.Game.Content;
            var sceneDepthEffect = content.Load<Effect>(BuiltInShaderCatalog.SceneDepthContentName);
            var shadowEffect = content.Load<Effect>(BuiltInShaderCatalog.ShadowDepthContentName);
            var skinEffect = content.Load<Effect>(BuiltInShaderCatalog.SkinEffectContentName);
            var material = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone };
            var quad = rig.Quad(material, left: true);
            using var texture = new Texture2D(rig.Device, 1, 1);
            texture.SetData(new[] { Color.White });
            using var scope = new RendererScope(GpuDeviceHost.Instance.Game);
            using var atlas = new RenderTarget2D(rig.Device, Size, Size, false, SurfaceFormat.Single, DepthFormat.Depth24, 0, RenderTargetUsage.PreserveContents);
            var mesh = SkinnedQuad(rig.Device, texture, left: true);
            mesh.IsDoubleSided = true;
            var model = new RiggedModel { Meshes = new[] { mesh } };
            var pose = new TestPose(200.0f);
            Matrix skinnedWorld = Matrix.CreateScale(0.1f) * Matrix.CreateTranslation(3.0f, -2.0f, 1.0f);
            scope.Renderer.AddMesh(model, skinnedWorld, pose, SkinningModeSelection.LinearBlend);
            var shadowPass = new ShadowPass { ShadowShader = new ShaderWrapper(effect: shadowEffect) };
            var skinShader = new ShaderWrapper(skinEffect);

            try
            {
                RenderFrame first = rig.Context(rig.Stats).Frame;
                RenderFrame second = OffsetFrame(first);
                var firstSettings = new ResolvedEnvironmentSettings { DepthWarpEnabled = true, DepthWarpPivotHeight = 1.5f, DepthWarpStrength = 0.02f };
                var secondSettings = new ResolvedEnvironmentSettings { DepthWarpEnabled = true, DepthWarpPivotHeight = -3.0f, DepthWarpStrength = 0.005f };
                var views = new[] { (first, firstSettings), (second, secondSettings) };

                foreach (var (frame, settings) in views)
                {
                    // Static scene depth: the camera's view-projection, and the world matrix of the item.
                    rig.Begin();
                    var depthItem = WallItem(rig, quad, material, 20.0f);
                    RunStaticDepth(rig, new List<RenderItem> { depthItem }, in frame, in settings);
                    Assert.Equal(1, rig.Stats.SceneDepthStaticDraws);
                    AssertWarpConstants(sceneDepthEffect, in frame, in settings, frame.ViewProjection, "static scene depth");
                    AssertWorld("static scene depth", depthItem.World, sceneDepthEffect.Parameters[ShaderParameterNames.World]);

                    // Skinned scene depth: the camera's view-projection.
                    rig.Begin();
                    var depthContext = rig.Context(rig.Stats);
                    depthContext.Frame = frame;
                    depthContext.Environment = settings;
                    Assert.True(rig.Prepass.BeginDraw(rig.Device));
                    try
                    {
                        SkinnedMeshRendererComponent.DrawSceneDepthMesh(
                            skinShader, mesh, skinnedWorld, pose, SkinningMode.LinearBlend, texture, 0.0f,
                            RasterizerState.CullNone, SamplerState.PointClamp, in depthContext);
                    }
                    finally
                    {
                        rig.Prepass.EndDraw(rig.Device);
                    }

                    Assert.Equal(1, rig.Stats.SceneDepthSkinnedDraws);
                    AssertWarpConstants(skinEffect, in frame, in settings, frame.ViewProjection, "skinned scene depth");
                    AssertWorld("skinned scene depth", skinnedWorld, skinEffect.Parameters[ShaderParameterNames.World]);

                    // Static shadow: the light's view-projection, not the camera's.
                    rig.Begin();
                    var shadowRig = CreateShadowRig(rig, settings.DepthWarpStrength);
                    var shadowContext = shadowRig.Context;
                    shadowContext.Frame = frame;
                    shadowContext.Environment = settings;
                    var shadowItem = WallItem(rig, quad, material, 20.0f);
                    shadowPass.Execute(shadowContext, new List<RenderItem> { shadowItem }, new RenderStateCache(), new ShaderBindCache(), null!);
                    Assert.Equal(1, shadowRig.Shadows.VisibleLightCount);
                    Matrix lightViewProjection = shadowRig.Shadows.VisibleLights[0].LightViewProjection;
                    Assert.False(lightViewProjection.Equals(frame.ViewProjection));
                    AssertWarpConstants(shadowEffect, in frame, in settings, in lightViewProjection, "static shadow");
                    AssertWorld("static shadow", shadowItem.World, shadowEffect.Parameters[ShaderParameterNames.World]);

                    // Skinned shadow: the light's view-projection, with the camera of the view.
                    rig.Begin();
                    var skinnedShadowRig = CreateShadowRig(rig, settings.DepthWarpStrength);
                    var skinnedContext = skinnedShadowRig.Context;
                    skinnedContext.Frame = frame;
                    skinnedContext.Environment = settings;
                    ShadowLight light = ShadowPass.CreateDirectionalShadowLight(
                        skinnedShadowRig.Shadows.Settings, 0, frame.CameraPosition, -Vector3.UnitZ, Size);
                    skinnedShadowRig.Shadows.ShadowMapAtlas = atlas;
                    skinnedShadowRig.Shadows.AddVisibleLight(light);
                    scope.Renderer.DrawShadowCasters(in skinnedContext);
                    Matrix skinnedLight = light.LightViewProjection;
                    AssertWarpConstants(skinEffect, in frame, in settings, in skinnedLight, "skinned shadow");
                    AssertWorld("skinned shadow", skinnedWorld, skinEffect.Parameters[ShaderParameterNames.World]);
                }
            }
            finally
            {
                model.Dispose();
            }
        });
    }
}
