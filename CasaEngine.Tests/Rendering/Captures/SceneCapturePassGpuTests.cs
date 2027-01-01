using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Captures;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Framework.Scene.RenderGroups;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Framework.Scripting;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Graphics.PackedVector;
using Xunit;

namespace CasaEngine.Tests.Rendering.Captures;

/// <summary>
/// The capture of chosen entities by a declared orthographic camera (ADR-0568), down to its pixels. The camera looks down from y = 10 on a
/// ground of flat quads: one pixel is one unit unless the test says otherwise, x goes right and -z goes to the top of the image.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class SceneCapturePassGpuTests
{
    private const int Size = 32;
    private static readonly Quaternion LookDown = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathHelper.PiOver2);

    [GpuFact]
    public void TheCameraFramesItsRectangle_WithTheTopTowardsMinusZ()
    {
        Run(rig =>
        {
            Entity ground = rig.Add("Ground", Color.Lime, new Vector3(110f, 0f, 45f), side: 4f);
            var camera = new SceneCaptureCamera(new Vector3(100f, 10f, 50f), LookDown, 40f, 20f, 0.1f, 50f);
            var description = new SceneCaptureDescription("Capture", rig.World, [ground], in camera, 64, 32, Color.Blue);

            Color[] pixels = rig.CaptureColor(description);

            // 10 units right of a 40 unit wide frame, 5 units up in a 20 unit high one: three quarters across, a quarter down.
            Assert.Equal(Color.Lime, pixels[8 * 64 + 48]);
            Assert.Equal(Color.Blue, pixels[8 * 64 + 16]);
            Assert.Equal(Color.Blue, pixels[24 * 64 + 48]);
            int drawn = pixels.Count(pixel => pixel == Color.Lime);
            Assert.InRange(drawn, 36, 49);
        });
    }

    [GpuFact]
    public void WithoutRotation_TheCameraLooksTowardsMinusZ_WithTheTopUp()
    {
        Run(rig =>
        {
            Entity wall = rig.Add("Wall", Color.Lime, new Vector3(8f, 8f, 0f), side: 4f, orientation: Quaternion.Identity);
            var camera = new SceneCaptureCamera(new Vector3(0f, 0f, 10f), Quaternion.Identity, Size, Size, 0.1f, 50f);

            Color[] pixels = rig.CaptureColor(new SceneCaptureDescription("Capture", rig.World, [wall], in camera, Size, Size, Color.Black));

            Assert.Equal(Color.Lime, At(pixels, 8f, -8f));
            Assert.Equal(Color.Black, At(pixels, 8f, 8f));
            Assert.Equal(Color.Black, At(pixels, -8f, -8f));
        });
    }

    [GpuFact]
    public void OnlyTheNamedEntitiesAreDrawn_HiddenOrNot_AndTheirDescendantsKeepTheirVisibility()
    {
        Run(rig =>
        {
            var parent = new Entity { Name = "Set", RootComponent = new StaticModelSubMeshComponent() };
            Entity ground = rig.Create("Ground", Color.Lime, new Vector3(-12f, 0f, 0f));

            // The children lie flat with the ground they are attached to.
            Entity shownChild = rig.Create("Shown child", Color.Red, new Vector3(6f, 0f, 0f), orientation: Quaternion.Identity);
            Entity hiddenChild = rig.Create("Hidden child", Color.Yellow, new Vector3(12f, 0f, 0f), orientation: Quaternion.Identity);
            Entity underHidden = rig.Create("Under hidden", Color.Yellow, new Vector3(6f, 0f, 0f), orientation: Quaternion.Identity);
            parent.AddChild(ground);
            ground.AddChild(shownChild);
            ground.AddChild(hiddenChild);
            hiddenChild.AddChild(underHidden);
            rig.Scene.Harness.AddToWorld(parent);
            Entity other = rig.Add("Other", Color.White, new Vector3(0f, 1f, 12f));
            hiddenChild.IsVisible = false;

            Color[] visible = rig.CaptureColor(rig.TopDown(ground));
            ground.IsVisible = false;
            Color[] hidden = rig.CaptureColor(rig.TopDown(ground));
            ground.IsVisible = true;
            parent.IsVisible = false;
            Color[] underHiddenParent = rig.CaptureColor(rig.TopDown(ground));

            Assert.Equal(Color.Lime, At(visible, -12f, 0f));
            Assert.Contains(Color.Red, visible);
            Assert.DoesNotContain(Color.Yellow, visible);
            Assert.DoesNotContain(Color.White, visible);
            Assert.Equal(visible, hidden);
            Assert.Equal(visible, underHiddenParent);
            Assert.False(parent.IsVisible);
            Assert.True(other.IsVisible);

            // Named itself, the hidden child is drawn with its own descendants, whatever the order of the names.
            Color[] named = rig.CaptureColor(rig.TopDown(ground, hiddenChild));
            Assert.Contains(Color.Yellow, named);
            Assert.Equal(named, rig.CaptureColor(rig.TopDown(hiddenChild, ground)));
        });
    }

    [GpuFact]
    public void AnInactiveEntityIsNotDrawn_AndAnEntityNamedTwiceIsDrawnOnce()
    {
        Run(rig =>
        {
            var half = new UnlitTextureMaterial
            {
                Tint = Color.White, Alpha = 0.5f, Queue = RenderQueue.Transparent, IsTransparent = true,
                BlendState = BlendState.NonPremultiplied, RasterizerState = RasterizerState.CullNone,
            };
            Entity parent = rig.Create("Parent", Color.Lime, new Vector3(-10f, 0f, 0f));
            Entity glass = rig.Create("Glass", half, new Vector3(20f, 0f, 0f), orientation: Quaternion.Identity);
            parent.AddChild(glass);
            rig.Scene.Harness.AddToWorld(parent);

            Color[] once = rig.CaptureColor(rig.TopDown(parent));
            Color blended = At(once, 10f, 0f);
            Assert.InRange(blended.R, 120, 135);

            Assert.Equal(once, rig.CaptureColor(rig.TopDown(parent, parent)));
            Assert.Equal(once, rig.CaptureColor(rig.TopDown(parent, glass)));
            Assert.Equal(once, rig.CaptureColor(rig.TopDown(glass, parent)));

            glass.IsEnabled = false;
            Color[] withoutGlass = rig.CaptureColor(rig.TopDown(parent, glass));
            Assert.Equal(Color.Black, At(withoutGlass, 10f, 0f));
            Assert.Equal(Color.Lime, At(withoutGlass, -10f, 0f));

            parent.IsEnabled = false;
            Assert.All(rig.CaptureColor(rig.TopDown(parent)), pixel => Assert.Equal(Color.Black, pixel));
        });
    }

    [GpuFact]
    public void TheEffectsOfTheView_AreNotInTheImage()
    {
        Run(rig =>
        {
            Entity ground = rig.Add("Ground", rig.Lit(Color.Lime), new Vector3(0f, 0f, 0f), side: 20f);
            Entity roof = rig.Add("Roof", rig.Lit(Color.Red), new Vector3(0f, 4f, 0f));
            rig.AddSun();
            WorldEnvironmentSettings settings = rig.World.EnvironmentSettings;
            settings.AmbientColor = new Vector3(0.4f);
            settings.MarkDirty();
            Color[] plain = rig.CaptureColor(rig.TopDown(ground, roof));

            settings.Fog.Mode = FogMode.Linear;
            settings.Fog.Color = new Vector3(1f, 0f, 1f);
            settings.Fog.Start = 0f;
            settings.Fog.End = 1f;
            settings.DepthWarp.Enabled = true;
            settings.DepthWarp.Strength = 0.05f;
            settings.Shadows.Enabled = true;
            settings.BackgroundMode = EnvironmentBackgroundMode.SolidColor;
            settings.BackgroundColor = Color.Orange;
            settings.MarkDirty();
            ResolvedEnvironmentSettings resolved = EnvironmentResolver.Resolve(rig.View);
            Assert.Equal(FogMode.Linear, resolved.FogMode);
            Assert.True(resolved.DepthWarpEnabled);

            Assert.Equal(Color.Black, At(plain, 14f, 14f));
            Assert.NotEqual(Color.Black, At(plain, 8f, 8f));
            Assert.Equal(plain, rig.CaptureColor(rig.TopDown(ground, roof)));
        });
    }

    [GpuFact]
    public void TheSkyIsNotDrawn_EvenBehindABackgroundMesh()
    {
        Run(rig =>
        {
            using var cube = new TextureCube(rig.Scene.Device, 1, false, SurfaceFormat.Color);
            foreach (CubeMapFace face in Enum.GetValues<CubeMapFace>())
            {
                cube.SetData(face, new[] { Color.Magenta });
            }

            WorldEnvironmentSettings settings = rig.World.EnvironmentSettings;
            settings.BackgroundMode = EnvironmentBackgroundMode.Environment;
            settings.BackgroundCubemap = cube;
            settings.MarkDirty();
            Entity ground = rig.Add("Ground", Color.Lime, new Vector3(-8f, 0f, 0f));
            var probe = new SubmittingComponent
            {
                OnDraw = () => rig.Scene.Static.AddMesh(
                    rig.Scene.Quad(4f, Color.Red), Matrix.CreateFromQuaternion(LookDown) * Matrix.CreateTranslation(8f, 0f, 0f),
                    Matrix.Identity, null, null, null, false, false, null, MeshRenderLayer.Background, 0),
            };
            var backdrop = new Entity { Name = "Backdrop", RootComponent = probe };
            rig.Scene.Harness.AddToWorld(backdrop);

            Color[] pixels = rig.CaptureColor(rig.TopDown(ground));
            Color[] withBackdrop = rig.CaptureColor(rig.TopDown(ground, backdrop));

            Assert.Equal(Color.Black, At(pixels, 8f, 0f));
            Assert.Equal(Color.Red, At(withBackdrop, 8f, 0f));
            Assert.Equal(Color.Black, At(withBackdrop, 0f, 12f));
            Assert.DoesNotContain(Color.Magenta, withBackdrop);
        });
    }

    [GpuFact]
    public void ACameraOccluder_DoesNotGiveWay()
    {
        Run(rig =>
        {
            Entity wall = rig.Create("Wall", Color.Lime, new Vector3(0f, 0f, -6f), side: 16f, orientation: Quaternion.Identity);
            wall.AddComponent(new CameraOccluderComponent());
            rig.World.AddEntityReferenceImmediate(new EntityReference { Entity = wall }, wall);
            var player = new PerspectiveCameraComponent { FarPlane = 100f, NearPlane = 0.5f, FieldOfView = MathHelper.PiOver4 };
            player.SetPositionAndTarget(Vector3.Zero, new Vector3(0f, 0f, -12f));
            player.OnScreenResized(Size, Size);
            var playerView = new RenderView(rig.World, player, null);
            RenderFrame playerFrame = RenderFrameFactory.From(player, new Rectangle(0, 0, Size, Size));
            rig.World.RuntimeSystems.CameraOccluders.BeginFrame(1f / 60f);
            rig.Scene.BindTarget(Color.Black);
            DefaultViewPipeline.Instance.RenderScene(rig.Scene.Device, playerView, in playerFrame, [rig.Scene.Static]);
            Assert.Equal(1, playerView.RenderStats.CameraOccludedItems);
            Assert.Equal(Color.Black, CaptureTestScene.At(rig.Scene.ReadTarget(), 0f, 0f));

            var camera = new SceneCaptureCamera(Vector3.Zero, Quaternion.Identity, Size, Size, 0.1f, 50f);
            Color[] pixels = rig.CaptureColor(new SceneCaptureDescription("Capture", rig.World, [wall], in camera, Size, Size, Color.Black));

            Assert.Equal(Color.Lime, At(pixels, 0f, 0f));
        });
    }

    [GpuFact]
    public void TheImageIsOpaque_WhateverTheAlphaOfItsMaterials()
    {
        Run(rig =>
        {
            rig.World.EnvironmentSettings.AmbientColor = Vector3.One;
            rig.World.EnvironmentSettings.MarkDirty();
            LitDiffuseMaterial opaque = rig.Lit(new Color(200, 100, 50, 255));
            LitDiffuseMaterial halfAlpha = rig.Lit(new Color(200, 100, 50, 128));
            var decal = new UnlitTextureMaterial
            {
                Tint = Color.Blue, Alpha = 0.5f, Queue = RenderQueue.Transparent, IsTransparent = true,
                BlendState = BlendState.NonPremultiplied, RasterizerState = RasterizerState.CullNone,
            };
            Entity solidGround = rig.Add("Solid ground", opaque, Vector3.Zero, side: 20f);
            Entity ground = rig.Add("Ground", halfAlpha, Vector3.Zero, side: 20f);
            Entity mark = rig.Add("Decal", decal, new Vector3(4f, 0.1f, 4f));

            Color[] expected = rig.CaptureColor(rig.TopDown(solidGround, mark));
            Color[] pixels = rig.CaptureColor(rig.TopDown(ground, mark));

            Assert.All(pixels, pixel => Assert.Equal(255, pixel.A));
            Assert.Equal(expected, pixels);
            Color groundPixel = At(pixels, -6f, -6f);
            Assert.True(groundPixel.R > groundPixel.G && groundPixel.G > groundPixel.B && groundPixel.B > 0);
            Assert.True(At(pixels, 4f, 4f).B > groundPixel.B + 60);
        });
    }

    [GpuFact]
    public void TheDebugLinesOfACapturedEntity_AreNeitherInTheImageNorInTheViews()
    {
        Run(rig =>
        {
            Entity ground = rig.Add("Ground", Color.Lime, Vector3.Zero, side: 8f);
            var debug = new SubmittingComponent
            {
                OnDraw = () => rig.Scene.Lines.AddLine(new Vector3(-16f, 1f, 0.5f), new Vector3(16f, 1f, 0.5f), Color.Red),
            };
            var entity = new Entity { Name = "Debug", RootComponent = debug };
            rig.Scene.Harness.AddToWorld(entity);
            rig.Scene.Lines.AddLine(new Vector3(-16f, 4.5f, 0f), new Vector3(16f, 4.5f, 0f), Color.Yellow);

            Color[] pixels = rig.CaptureColor(rig.TopDown(ground, entity));

            Assert.All(pixels, pixel => Assert.True(pixel == Color.Lime || pixel == Color.Black, $"unexpected {pixel}"));
            Assert.Equal(1, rig.Scene.Lines.PendingLineCount);
        });
    }

    [GpuFact]
    public void ALinearCapture_HoldsLinearLight_AboveOneToo()
    {
        Run(rig =>
        {
            WorldEnvironmentSettings settings = rig.World.EnvironmentSettings;
            settings.AmbientColor = Vector3.One;
            settings.AmbientIntensity = 4f;
            settings.MarkDirty();
            var tint = new Color(200, 100, 50);
            var background = new Color(30, 60, 90);
            Entity unlit = rig.Add("Unlit", tint, new Vector3(-8f, 0f, 0f));
            Entity lit = rig.Add("Lit", rig.Lit(Color.White), new Vector3(8f, 0f, 0f));
            SceneCaptureDescription description = rig.TopDown(background, unlit, lit);

            Vector4[] linear = rig.CaptureLinear(description);
            Color[] display = rig.CaptureColor(description);

            AssertClose(ColorSpace.Decode(tint), At(linear, -8f, 0f));
            AssertClose(ColorSpace.Decode(background), At(linear, 0f, 12f));
            Assert.True(At(linear, 8f, 0f).X > 1.5f, $"the light above 1 was cut: {At(linear, 8f, 0f)}");
            Assert.All(linear, pixel => Assert.Equal(1f, pixel.W));
            Assert.Equal(tint, At(display, -8f, 0f));
            Assert.Equal(background, At(display, 0f, 12f));
        });
    }

    [GpuTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheDeviceTheWorldAndThePendingSubmissions_ComeBackAsTheyWere(bool fails)
    {
        Run(rig =>
        {
            GraphicsDevice device = rig.Scene.Device;
            Entity ground = rig.Add("Ground", Color.Lime, Vector3.Zero);
            bool throws = false;
            RenderFrame? seen = null;
            var probe = new SubmittingComponent
            {
                OnDraw = () =>
                {
                    seen = rig.World.CurrentRenderFrame;
                    if (throws)
                    {
                        throw new InvalidOperationException("Broken component");
                    }
                },
            };
            var proxy = new CountingProxy();
            var broken = new Entity { Name = "Probe", RootComponent = probe };
            broken.SetGameplayProxy(proxy);
            rig.Scene.Harness.AddToWorld(broken);
            SceneCaptureDescription description = rig.TopDown(ground, broken);
            RenderFrame viewFrame = CaptureTestScene.Frame();

            rig.Scene.Static.AddMesh(rig.Scene.Quad(4f, Color.Red), Matrix.CreateTranslation(8f, 0f, 0f), Matrix.Identity);
            rig.World.SetCurrentRenderFrame(viewFrame);
            rig.Scene.BindTarget(Color.Black);
            device.Viewport = new Viewport(1, 2, 20, 21);
            device.ScissorRectangle = new Rectangle(3, 4, 5, 6);
            device.BlendState = BlendState.Additive;
            device.DepthStencilState = DepthStencilState.DepthRead;
            device.RasterizerState = RasterizerState.CullClockwise;
            device.SamplerStates[0] = SamplerState.AnisotropicWrap;
            Texture bound = device.GetRenderTargets()[0].RenderTarget;

            throws = fails;
            using (RenderTarget2D target = rig.NewTarget(description, SurfaceFormat.Color))
            {
                if (fails)
                {
                    Assert.Throws<InvalidOperationException>(() => rig.Render(description, target, false));
                }
                else
                {
                    rig.Render(description, target, false);
                }
            }

            Assert.Equal(new Vector3(0f, 10f, 0f), seen!.Value.CameraPosition);
            Assert.Equal(viewFrame.CameraPosition, rig.World.CurrentRenderFrame!.Value.CameraPosition);
            Assert.Equal(0, proxy.Draws);
            Assert.Same(bound, Assert.Single(device.GetRenderTargets()).RenderTarget);
            Assert.Equal(new Rectangle(1, 2, 20, 21), device.Viewport.Bounds);
            Assert.Equal(new Rectangle(3, 4, 5, 6), device.ScissorRectangle);
            Assert.Same(BlendState.Additive, device.BlendState);
            Assert.Same(DepthStencilState.DepthRead, device.DepthStencilState);
            Assert.Same(RasterizerState.CullClockwise, device.RasterizerState);
            Assert.Same(SamplerState.AnisotropicWrap, device.SamplerStates[0]);

            // The mesh the game submitted for the view is still there, and nothing of the capture is.
            rig.World.SetCurrentRenderFrame(null);
            rig.Scene.BindTarget(Color.Black);
            rig.Scene.Static.Flush(in viewFrame);
            Color[] viewPixels = rig.Scene.ReadTarget();
            Assert.Equal(Color.Red, CaptureTestScene.At(viewPixels, 8f, 0f));
            Assert.DoesNotContain(Color.Lime, viewPixels);

            throws = false;
            Assert.Equal(Color.Lime, At(rig.CaptureColor(description), 0f, 0f));
        });
    }

    [GpuFact]
    public void ATintedGroup_KeepsItsColoursForADeclaredCamera_AndItsTintForTheCameraOfTheView()
    {
        Run(rig =>
        {
            Entity ground = rig.Create("Ground", Color.Lime, Vector3.Zero, side: 16f);
            ground.AddComponent(new RenderGroupComponent { Group = "scenery" });
            rig.Scene.Harness.AddToWorld(ground);
            SceneCaptureDescription declared = rig.TopDown(ground);
            Color[] untinted = rig.CaptureColor(declared);
            Assert.Equal(Color.Lime, At(untinted, 0f, 0f));

            RenderGroupSystem groups = rig.World.RuntimeSystems.RenderGroups;
            groups.AddTint("scenery", Vector3.Zero, 0.5f);
            Assert.Equal(untinted, rig.CaptureColor(declared));
            Assert.Equal(0.5f, groups.GetDrawnTint(ground).Amount);

            // The view looks down as the declared camera does, and shows the tint.
            var eye = new Vector3(0f, 10f, 0f);
            var source = new RenderFrame(Matrix.CreateLookAt(eye, Vector3.Zero, Vector3.Forward),
                Matrix.CreateOrthographic(Size, Size, 0.1f, 50f), eye, new Rectangle(0, 0, Size, Size));
            SceneCaptureCamera camera = SceneCaptureCamera.OfView(Vector3.Zero, Size, Size);
            Assert.True(camera.TryCreateShot(in source, out SceneCaptureShot shot));
            var ofView = new SceneCaptureDescription("Capture", rig.World, [ground], in camera, Size, Size, Color.Black);
            using RenderTarget2D target = rig.NewTarget(ofView, SurfaceFormat.Color);
            rig.Pass.Render(ofView, in shot, EnvironmentResolver.Resolve(rig.View), target, false, null);
            Color tinted = At(rig.Scene.Read(target), 0f, 0f);
            Assert.InRange(tinted.G, 100, 200);
            Assert.Equal(0.5f, groups.GetDrawnTint(ground).Amount);
        });
    }

    [GpuFact]
    public void AHiddenGroup_StaysInTheImageOfItsMember_WithoutTheChildrenOfAnotherHiddenGroup()
    {
        Run(rig =>
        {
            Entity ground = rig.Create("Ground", Color.Lime, new Vector3(-12f, 0f, 0f));
            ground.AddComponent(new RenderGroupComponent { Group = "scenery" });
            Entity same = rig.Create("Same group", Color.Red, new Vector3(6f, 0f, 0f), orientation: Quaternion.Identity);
            Entity other = rig.Create("Other group", Color.Yellow, new Vector3(12f, 0f, 0f), orientation: Quaternion.Identity);
            other.AddComponent(new RenderGroupComponent { Group = "actors" });
            Entity underOther = rig.Create("Under the other group", Color.Blue, new Vector3(6f, 0f, 0f), orientation: Quaternion.Identity);
            underOther.AddComponent(new RenderGroupComponent());
            ground.AddChild(same);
            ground.AddChild(other);
            other.AddChild(underOther);
            rig.Scene.Harness.AddToWorld(ground);
            Color[] everything = rig.CaptureColor(rig.TopDown(ground));
            Assert.Contains(Color.Yellow, everything);

            RenderGroupSystem groups = rig.World.RuntimeSystems.RenderGroups;
            groups.Hide("scenery");
            Assert.Equal(everything, rig.CaptureColor(rig.TopDown(ground)));

            groups.Hide("actors");
            Color[] withoutActors = rig.CaptureColor(rig.TopDown(ground));
            Assert.Contains(Color.Lime, withoutActors);
            Assert.Contains(Color.Red, withoutActors);
            Assert.DoesNotContain(Color.Yellow, withoutActors);
            Assert.Contains(Color.Blue, withoutActors);
            Assert.Contains(Color.Yellow, rig.CaptureColor(rig.TopDown(other)));
        });
    }

    [GpuFact]
    public void AGroup_IsDrawnWithItsMembersOnly_HiddenOnesToo()
    {
        Run(rig =>
        {
            // The marker is on a parent without a model; one of its children belongs to another group, and holds a member of its own.
            var party = new Entity { Name = "Party", RootComponent = new StaticModelSubMeshComponent() };
            party.AddComponent(new RenderGroupComponent { Group = "party" });
            Entity first = rig.Create("First", Color.Lime, new Vector3(-12f, 0f, 0f));
            Entity second = rig.Create("Second", Color.Red, new Vector3(-6f, 0f, 0f));
            Entity outsider = rig.Create("Outsider", Color.Yellow, new Vector3(6f, 0f, 0f), orientation: Quaternion.Identity);
            outsider.AddComponent(new RenderGroupComponent { Group = "scenery" });
            Entity guest = rig.Create("Guest", Color.Blue, new Vector3(6f, 0f, 0f), orientation: Quaternion.Identity);
            guest.AddComponent(new RenderGroupComponent { Group = "party" });
            Entity under = rig.Create("Under the outsider", Color.White, new Vector3(0f, 6f, 0f), orientation: Quaternion.Identity);
            party.AddChild(first);
            party.AddChild(second);
            first.AddChild(outsider);
            outsider.AddChild(guest);
            outsider.AddChild(under);
            rig.Scene.Harness.AddToWorld(party);
            Entity alone = rig.Add("Alone", Color.Magenta, new Vector3(12f, 0f, 0f));
            SceneCaptureDescription description = rig.OfGroup("party");

            Color[] members = rig.CaptureColor(description);
            Assert.All([Color.Lime, Color.Red, Color.Blue], color => Assert.Contains(color, members));
            Assert.All([Color.Yellow, Color.White, Color.Magenta], color => Assert.DoesNotContain(color, members));

            party.IsVisible = false;
            rig.World.RuntimeSystems.RenderGroups.Hide("party");
            Assert.Equal(members, rig.CaptureColor(description));

            alone.AddComponent(new RenderGroupComponent { Group = "party" });
            Assert.Contains(Color.Magenta, rig.CaptureColor(description));
            alone.IsEnabled = false;
            Assert.Equal(members, rig.CaptureColor(description));
        });
    }

    [GpuFact]
    public void ADescendant_FollowsItsVisibilityAtTheDrawnStep()
    {
        Run(rig =>
        {
            Entity ground = rig.Create("Ground", Color.Lime, new Vector3(-6f, 0f, 0f));
            Entity child = rig.Create("Child", Color.Red, new Vector3(12f, 0f, 0f), orientation: Quaternion.Identity);
            ground.AddChild(child);
            rig.Scene.Harness.AddToWorld(ground);
            RenderInterpolationClock clock = rig.World.RuntimeSystems.CreateRenderInterpolationClock(1d / 15d);
            clock.AdvancesWithWorld = false;
            clock.Commit();
            child.RootComponent.AttachRenderInterpolation(clock);
            clock.Advance(1d / 15d);
            child.IsVisible = false;
            clock.Commit();

            Assert.Contains(Color.Red, Drawn());
            clock.Advance(1d / 15d);
            Assert.DoesNotContain(Color.Red, Drawn());

            Color[] Drawn()
            {
                clock.OpenRenderScope();
                try
                {
                    return rig.CaptureColor(rig.TopDown(ground));
                }
                finally
                {
                    clock.CloseRenderScope();
                }
            }
        });
    }

    [GpuFact]
    public void TheLightsAreRankedFromTheEyeGivenForThem()
    {
        Run(rig =>
        {
            // More lights than an image holds: the green ones are near the eye of the image, the red ones near the other eye.
            Entity ground = rig.Add("Ground", rig.Lit(Color.White), Vector3.Zero, side: 24f);
            for (int index = 0; index < LightingContext.MaxPointLights; index++)
            {
                AddLight(new Vector3(-6f, 3f, 0f), Color.Lime);
                AddLight(new Vector3(6f, 3f, 0f), Color.Red);
            }

            SceneCaptureDescription description = rig.TopDown(ground);
            Assert.True(description.Camera.TryCreateShot(default, out SceneCaptureShot shot));
            Color[] green = Capture(shot with { LightEye = new Vector3(-40f, 3f, 0f) });
            Color[] red = Capture(shot with { LightEye = new Vector3(40f, 3f, 0f) });

            // Each image holds the lights of its side only.
            Assert.True(At(green, -6f, 0f).G > At(red, -6f, 0f).G + 40, $"left {At(green, -6f, 0f)}, {At(red, -6f, 0f)}");
            Assert.True(At(red, 6f, 0f).R > At(green, 6f, 0f).R + 40, $"right {At(red, 6f, 0f)}, {At(green, 6f, 0f)}");

            Color[] Capture(SceneCaptureShot from)
            {
                using RenderTarget2D target = rig.NewTarget(description, SurfaceFormat.Color);
                rig.Pass.Render(description, in from, EnvironmentResolver.Resolve(rig.View), target, false, null);
                return rig.Scene.Read(target);
            }

            void AddLight(Vector3 position, Color color)
            {
                var light = new LightComponent { Type = LightType.Point, LocalPosition = position, Color = color, Range = 12f, Intensity = 0.2f };
                var entity = new Entity { Name = "Light", RootComponent = light };
                rig.World.AddEntityReferenceImmediate(new EntityReference { Entity = entity }, entity);
            }
        });
    }

    /// <summary>ADR-0608, from the components of a world to the pixels: a part added by hand, and one that follows its model.</summary>
    [GpuFact]
    public void AnImageLightsEachModel_WithTheLightsOfItsLayers()
    {
        Run(rig =>
        {
            Entity left = rig.Add("Left", rig.Lit(Color.White), new Vector3(-6f, 0f, 0f));
            Entity right = rig.Create("Right", rig.Lit(Color.White), new Vector3(6f, 0f, 0f));
            var part = (StaticModelSubMeshComponent)right.RootComponent;
            var model = new StaticModelComponent { LightingLayers = LightingLayers.Layer2 };
            right.RootComponent = model;
            model.AddChildComponent(part);
            rig.Scene.Harness.AddToWorld(right);
            part.IsGeneratedFromModel = true;
            AddSun(Color.Red, LightingLayers.Default);
            AddSun(Color.Lime, LightingLayers.Layer2);

            Color[] pixels = rig.CaptureColor(rig.TopDown(left, right));
            AssertIs(Color.Red, At(pixels, -6f, 0f));
            AssertIs(Color.Lime, At(pixels, 6f, 0f));

            ((PrimitiveComponent)left.RootComponent).LightingLayers = LightingLayers.Layer2;
            model.LightingLayers = LightingLayers.Default;
            part.LightingLayers = LightingLayers.None;
            pixels = rig.CaptureColor(rig.TopDown(left, right));
            AssertIs(Color.Lime, At(pixels, -6f, 0f));
            AssertIs(Color.Red, At(pixels, 6f, 0f));

            void AddSun(Color color, LightingLayers layers)
            {
                var light = new LightComponent { Color = color, LocalOrientation = LookDown, LightingLayers = layers };
                var entity = new Entity { Name = "Sun", RootComponent = light };
                rig.World.AddEntityReferenceImmediate(new EntityReference { Entity = entity }, entity);
            }

            // The ambient of the world is low and grey.
            static void AssertIs(Color expected, Color actual)
                => Assert.True(expected == Color.Red ? actual.R > actual.G + 100 : actual.G > actual.R + 100, $"{actual}, expected {expected}");
        });
    }

    [GpuFact]
    public void ACaptureThatThrows_GivesTheTintsBack()
    {
        Run(rig =>
        {
            Entity ground = rig.Create("Ground", Color.Lime, Vector3.Zero);
            ground.AddComponent(new RenderGroupComponent { Group = "scenery" });
            ground.AddComponent(new SubmittingComponent { OnDraw = () => throw new InvalidOperationException("Broken component") });
            rig.Scene.Harness.AddToWorld(ground);
            RenderGroupSystem groups = rig.World.RuntimeSystems.RenderGroups;
            groups.AddTint("scenery", Vector3.Zero, 0.5f);

            Assert.Throws<InvalidOperationException>(() => rig.CaptureColor(rig.TopDown(ground)));

            Assert.Equal(0.5f, groups.GetDrawnTint(ground).Amount);
        });
    }

    private static void Run(Action<Rig> test) => GpuDeviceHost.Instance.Invoke(() =>
    {
        using var rig = new Rig();
        test(rig);
    });

    /// <summary>The pixel at (<paramref name="x"/>, <paramref name="z"/>) units from the centre of a top-down image of one pixel per unit.</summary>
    private static T At<T>(T[] pixels, float x, float z)
        => pixels[(Size / 2 + (int)MathF.Floor(z)) * Size + Size / 2 + (int)MathF.Floor(x)];

    private static void AssertClose(Vector4 expected, Vector4 actual)
        => Assert.True(Vector4.Distance(expected, actual) < 0.004f, $"expected {expected}, got {actual}");

    private sealed class Rig : IDisposable
    {
        private readonly SpriteBatch _spriteBatch;

        public Rig()
        {
            Scene = new CaptureTestScene();
            _spriteBatch = new SpriteBatch(Scene.Device);
            Pass = new SceneCapturePass(Scene.Device, [Scene.Static, Scene.Skinned, Scene.Sprites, Scene.Particles, Scene.Lines], _spriteBatch, Scene.Texture(Color.White));
            View = new RenderView(World, null, null);
        }

        public CaptureTestScene Scene { get; }

        public World World => Scene.World;

        public SceneCapturePass Pass { get; }

        public RenderView View { get; }

        public Entity Create(string name, MaterialBase material, Vector3 position, float side = 4f, Quaternion? orientation = null)
        {
            var root = new StaticModelSubMeshComponent { ModelMesh = Scene.Quad(side, material) };
            var entity = new Entity { Name = name, RootComponent = root };
            root.LocalPosition = position;
            root.LocalOrientation = orientation ?? LookDown;
            return entity;
        }

        public Entity Create(string name, Color color, Vector3 position, float side = 4f, Quaternion? orientation = null)
            => Create(name, new UnlitTextureMaterial { Tint = color, RasterizerState = RasterizerState.CullNone }, position, side, orientation);

        public Entity Add(string name, MaterialBase material, Vector3 position, float side = 4f)
        {
            Entity entity = Create(name, material, position, side);
            Scene.Harness.AddToWorld(entity);
            return entity;
        }

        public Entity Add(string name, Color color, Vector3 position, float side = 4f, Quaternion? orientation = null)
        {
            Entity entity = Create(name, color, position, side, orientation);
            Scene.Harness.AddToWorld(entity);
            return entity;
        }

        public LitDiffuseMaterial Lit(Color texture)
            => new() { BasColor = Scene.Texture(texture), AmbientColor = Vector3.One, SpecularColor = Vector3.Zero, RasterizerState = RasterizerState.CullNone };

        public void AddSun()
        {
            var light = new LightComponent { CastShadows = true, LocalOrientation = LookDown };
            var sun = new Entity { Name = "Sun", RootComponent = light };
            World.AddEntityReferenceImmediate(new EntityReference { Entity = sun }, sun);
        }

        public SceneCaptureDescription TopDown(params Entity[] targets) => TopDown(Color.Black, targets);

        public SceneCaptureDescription TopDown(Color background, params Entity[] targets)
        {
            var camera = new SceneCaptureCamera(new Vector3(0f, 10f, 0f), LookDown, Size, Size, 0.1f, 50f);
            return new SceneCaptureDescription("Capture", World, targets, in camera, Size, Size, background);
        }

        public SceneCaptureDescription OfGroup(string group)
        {
            var camera = new SceneCaptureCamera(new Vector3(0f, 10f, 0f), LookDown, Size, Size, 0.1f, 50f);
            return new SceneCaptureDescription("Capture", World, null, in camera, Size, Size, Color.Black, group);
        }

        public RenderTarget2D NewTarget(SceneCaptureDescription description, SurfaceFormat format)
            => new(Scene.Device, description.PixelWidth, description.PixelHeight, false, format, DepthFormat.Depth24, 0, RenderTargetUsage.PreserveContents);

        public void Render(SceneCaptureDescription description, RenderTarget2D target, bool linear)
        {
            Assert.True(description.Camera.TryCreateShot(default, out SceneCaptureShot shot));
            Pass.Render(description, in shot, EnvironmentResolver.Resolve(View), target, linear, null);
        }

        public Color[] CaptureColor(SceneCaptureDescription description)
        {
            using RenderTarget2D target = NewTarget(description, SurfaceFormat.Color);
            Render(description, target, false);
            return Scene.Read(target);
        }

        public Vector4[] CaptureLinear(SceneCaptureDescription description)
        {
            using RenderTarget2D target = NewTarget(description, SurfaceFormat.HalfVector4);
            Render(description, target, true);
            Scene.Device.SetRenderTarget(null);
            var pixels = new HalfVector4[target.Width * target.Height];
            target.GetData(pixels);
            return pixels.Select(pixel => pixel.ToVector4()).ToArray();
        }

        public void Dispose()
        {
            World.SetCurrentRenderFrame(null);
            _spriteBatch.Dispose();
            Scene.Dispose();
        }
    }

    private sealed class SubmittingComponent : PrimitiveComponent
    {
        public Action OnDraw { get; init; }

        public override void Draw(float elapsedTime)
        {
            base.Draw(elapsedTime);
            OnDraw();
        }

        public override SubmittingComponent Clone() => throw new NotSupportedException();
    }

    private sealed class CountingProxy : GameplayProxy
    {
        public int Draws { get; private set; }

        public override void InitializeWithWorld(World world)
        {
        }

        public override void Update(float elapsedTime)
        {
        }

        public override void Draw() => Draws++;

        public override void OnHit(Collision collision)
        {
        }

        public override void OnHitEnded(Collision collision)
        {
        }

        public override void OnBeginPlay(World world)
        {
        }

        public override void OnEndPlay(World world)
        {
        }

        public override IGameplayProxy Clone() => throw new NotSupportedException();
    }
}
