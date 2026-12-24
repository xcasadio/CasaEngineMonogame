using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Runtime.Overlays;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.EditorServices.Effects;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Editor.Inspector;
using CasaEngine.Tests.UI;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor;

[Collection(GpuDeviceCollection.Name)]
public sealed class VisualEffectPreviewOpeningGpuTests
{
    [GpuFact]
    public void TheCataloguedStepPoseSamplePreviewsTheLogicalPoseAndExplainsTheCadenceLimit()
    {
        WithSample((viewport, sample, _) =>
        {
            var catalog = JObject.Parse(File.ReadAllText(Path.Combine(sample, "AssetInfos.json")));
            var standIn = Assert.Single(catalog["asset_infos"]!, entry => (string)entry["name"] == "AnchorPoseRig");
            var effectEntry = Assert.Single(catalog["asset_infos"]!, entry => (string)entry["name"] == "AnchorStepPose");
            var effect = new VisualEffectAsset();
            effect.Load(JObject.Parse(File.ReadAllText(Path.Combine(sample, ((string)effectEntry["file_name"]).Replace('\\', Path.DirectorySeparatorChar)))));
            Assert.Equal((Guid)effectEntry["id"], effect.Id);
            viewport.SetStandIn((Guid)standIn["id"]);
            viewport.Playback.StepsPerSecond = 15;
            viewport.Open(effect);
            Assert.True(viewport.Playback.HasEffect, string.Join("\n", viewport.Assessment.Problems));
            Assert.Equal(VisualEffectPreviewState.Degraded, viewport.Assessment.State);
            string notice = Assert.Single(viewport.Assessment.Problems);
            Assert.Contains("current logical pose", notice);
            Assert.Contains("cadence does not produce a clip sample", notice);
            Assert.Same(effect, viewport.Assessment.PlayableAsset);
            int step = viewport.Playback.StepIndex;
            viewport.Playback.StepOnce();
            Assert.Equal(step + 1, viewport.Playback.StepIndex);

            foreach (var element in effect.Elements.Cast<VisualEffectMeshElement>())
            {
                element.Anchor.BonePoseSample = EffectBonePoseSample.CurrentLogicalPose;
            }

            viewport.Open(effect);
            Assert.Equal(VisualEffectPreviewState.Ready, viewport.Assessment.State);
            Assert.Empty(viewport.Assessment.Problems);
            Assert.True(viewport.Playback.HasEffect);
        });
    }

    [GpuFact]
    public void TheCataloguedStepPoseSampleDrivesTheChosenStandInClipBeforeTheEffect()
    {
        WithSample((viewport, sample, _) =>
        {
            var catalog = JObject.Parse(File.ReadAllText(Path.Combine(sample, "AssetInfos.json")));
            var standIn = Assert.Single(catalog["asset_infos"]!, entry => (string)entry["name"] == "AnchorPoseRig");
            var effectEntry = Assert.Single(catalog["asset_infos"]!, entry => (string)entry["name"] == "AnchorStepPose");
            var effect = new VisualEffectAsset();
            effect.Load(JObject.Parse(File.ReadAllText(Path.Combine(sample, ((string)effectEntry["file_name"]).Replace('\\', Path.DirectorySeparatorChar)))));
            viewport.SetStandIn((Guid)standIn["id"]);
            viewport.Playback.StepsPerSecond = 15;
            viewport.Open(effect);
            var clips = new List<string>();
            viewport.CollectStandInClipNames(clips);
            Assert.Contains("Soldier_Walk", clips);
            Vector3 bindGap = FixedMarkerGap();

            // The demo's clip, at the demo's speed: the stand-in is posed before the effect, so the two fixed markers differ.
            viewport.SetPreviewClip("Soldier_Walk", 3f, false);
            Assert.True(viewport.Start(effect));
            Assert.Equal(VisualEffectPreviewState.Ready, viewport.Assessment.State);
            Assert.Empty(viewport.Assessment.Problems);
            Assert.True(viewport.Playback.HasDrivenClip);
            Assert.True(viewport.Playback.IsPaused);
            Assert.Equal(0, viewport.Playback.StepIndex);
            Assert.True(Vector3.Distance(bindGap, FixedMarkerGap()) > 1e-3f, $"{bindGap} {FixedMarkerGap()}");
            viewport.Playback.StepOnce();
            viewport.Update(0f);
            Assert.Equal(1, viewport.Playback.StepIndex);
            Assert.Equal(VisualEffectPreviewState.Ready, viewport.Assessment.State);

            // A clip the stand-in does not have degrades the preview, which still plays.
            viewport.SetPreviewClip("Missing", 1f, false);
            Assert.True(viewport.Start(effect));
            Assert.Equal(VisualEffectPreviewState.Degraded, viewport.Assessment.State);
            Assert.Same(effect, viewport.Assessment.PlayableAsset);
            Assert.Contains(viewport.Assessment.Problems, problem => problem.Contains("'Missing'", StringComparison.Ordinal));
            Assert.True(viewport.Playback.HasEffect);
            Assert.Equal(string.Empty, viewport.Playback.Failure);

            // On the time of the world the clip has no start-of-step sample: the notice stays.
            viewport.SetPreviewClip("Soldier_Walk", 3f, false);
            viewport.Playback.StepsPerSecond = 0;
            Assert.True(viewport.Start(effect));
            Assert.False(viewport.Playback.HasDrivenClip);
            string notice = Assert.Single(viewport.Assessment.Problems);
            Assert.Contains("current logical pose", notice);

            // Fixed / step start minus Fixed / logical: their offsets differ by a constant at the same pose.
            Vector3 FixedMarkerGap()
            {
                var markers = viewport.GetOrCreatePreviewWorld().Entities
                    .Where(entity => entity.Name != null && entity.Name.StartsWith("Effect '", StringComparison.Ordinal)).ToList();
                Assert.Equal(4, markers.Count);
                return markers[0].RootComponent!.Position - markers[1].RootComponent!.Position;
            }
        });
    }

    [GpuFact]
    public void TheCataloguedRenderClockSampleOpensWithItsStandInAndTheRunClip()
    {
        WithSample((viewport, sample, _) =>
        {
            var catalog = JObject.Parse(File.ReadAllText(Path.Combine(sample, "AssetInfos.json")));
            var standIn = Assert.Single(catalog["asset_infos"]!, entry => (string)entry["name"] == "RenderClockRig");
            var effectEntry = Assert.Single(catalog["asset_infos"]!, entry => (string)entry["name"] == "RenderClockImpact");
            var effect = new VisualEffectAsset();
            effect.Load(JObject.Parse(File.ReadAllText(Path.Combine(sample, ((string)effectEntry["file_name"]).Replace('\\', Path.DirectorySeparatorChar)))));
            Assert.Equal((Guid)effectEntry["id"], effect.Id);
            Assert.Equal(6, effect.Elements.Count);
            viewport.SetStandIn((Guid)standIn["id"]);
            viewport.Playback.StepsPerSecond = 15;
            viewport.Open(effect);
            var clips = new List<string>();
            viewport.CollectStandInClipNames(clips);
            Assert.Contains("Soldier_Idle", clips);
            Assert.Contains("Soldier_Run", clips);

            // The run the demo starts with the effect: the preview is ready, without notice, and plays the whole effect.
            viewport.SetPreviewClip("Soldier_Run", 1f, false);
            Assert.True(viewport.Start(effect));
            Assert.Equal(VisualEffectPreviewState.Ready, viewport.Assessment.State);
            Assert.Empty(viewport.Assessment.Problems);
            Assert.True(viewport.Playback.HasEffect);
            Assert.True(viewport.Playback.HasDrivenClip);
            for (int step = 0; step < 20; step++)
            {
                viewport.Playback.StepOnce();
                viewport.Update(0f);
            }

            Assert.Equal(string.Empty, viewport.Playback.Failure);
            Assert.Equal(VisualEffectPreviewState.Ready, viewport.Assessment.State);
        });
    }

    [GpuFact]
    public void TheParticleContactSampleResolvesItsStandInModelsAndTexturesAndStopsCleanly()
    {
        WithSample((viewport, sample, standInId) =>
        {
            var effect = new VisualEffectAsset();
            effect.Load(JObject.Parse(File.ReadAllText(Path.Combine(sample, "Effects", "ParticleContacts.vfx"))));
            viewport.SetStandIn(standInId);
            viewport.Open(effect);
            Assert.Equal(VisualEffectPreviewState.Ready, viewport.Assessment.State);
            Assert.True(viewport.Playback.IsPaused);
            var world = viewport.GetOrCreatePreviewWorld();
            viewport.RequestSeek(0.47);
            for (int i = 0; i < 8 && viewport.SeekTargetSeconds.HasValue; i++)
            {
                viewport.Update(1f);
            }
            Assert.Null(viewport.SeekTargetSeconds);
            Assert.InRange(world.Entities.Select(entity => entity.RootComponent).OfType<ParticleSystemComponent>()
                .Count(component => component.RuntimeInstance?.AliveCount > 0), 4, effect.Elements.Count);
            viewport.Playback.Stop();
            Assert.False(viewport.Playback.HasEffect);
            Assert.DoesNotContain(world.Entities, entity => entity.RootComponent is ParticleSystemComponent && !entity.ToBeRemoved);
        });
    }

    [GpuFact]
    public void TheCataloguedEffectFramesVisibleGeometryRatherThanTheStandInOrAZeroScaleMesh()
    {
        WithSample((viewport, sample, standInId) =>
        {
            string path = Path.Combine(sample, "Effects", "HandSparkPreview.vfx");
            string original = File.ReadAllText(path);
            var effect = new VisualEffectAsset();
            effect.Load(JObject.Parse(original));
            var mesh = Assert.IsType<VisualEffectMeshElement>(effect.Elements[0]);
            var origin = new BoundingBox(new Vector3(-1), Vector3.One);

            Assert.True(viewport.Start(effect));
            Assert.Equal(VisualEffectPreviewState.Degraded, viewport.Assessment.State);
            Assert.Equal(origin, viewport.GetFocusBounds());
            viewport.Open(effect);
            Assert.True(viewport.Playback.IsPaused);
            Assert.True(viewport.Playback.StepIndex > 0);
            Assert.NotEqual(origin, viewport.GetFocusBounds());
            Assert.Contains("First visible", viewport.OpeningNote);
            Assert.Equal("$actor", mesh.Anchor.Target);

            viewport.SetStandIn(standInId);
            viewport.Open(effect);
            Assert.Equal(VisualEffectPreviewState.Ready, viewport.Assessment.State);
            Assert.True(viewport.Playback.IsPaused);
            Assert.NotEqual(viewport.StandIn!.GetBoundingBox(), viewport.GetFocusBounds());

            mesh.Anchor.Bone = "missing-bone";
            viewport.Open(effect);
            Assert.Equal(VisualEffectPreviewState.Degraded, viewport.Assessment.State);
            Assert.Contains(viewport.Assessment.Problems, problem => problem.Contains("missing-bone"));
            mesh.Anchor.Bone = "mixamorig:LeftHand";
            effect.DurationSeconds = 5;
            foreach (var element in effect.Elements)
            {
                element.StartSeconds = 4;
            }

            viewport.Open(effect);
            Assert.True(viewport.Playback.HasEffect);
            Assert.True(viewport.Playback.IsPaused);
            Assert.Equal(2, viewport.Playback.ElapsedSeconds);
            Assert.Equal(origin, viewport.GetFocusBounds());
            Assert.Contains("Play continues", viewport.OpeningNote);
            Assert.Equal(original, File.ReadAllText(path));
        });
    }

    [GpuFact]
    public void SeekingTheCataloguedEffectReproducesSequentialPlaybackAndNeverPublishesASupersededTarget()
    {
        WithSample((viewport, sample, standInId) =>
        {
            string path = Path.Combine(sample, "Effects", "HandSparkPreview.vfx");
            string original = File.ReadAllText(path);
            var effect = new VisualEffectAsset();
            effect.Load(JObject.Parse(original));
            viewport.SetStandIn(standInId);
            Assert.True(viewport.Start(effect));
            Assert.Equal(VisualEffectPreviewState.Ready, viewport.Assessment.State);

            viewport.Update(0.201f);
            Assert.Equal(3, viewport.Playback.StepIndex);
            var early = ReadFrame();
            for (int i = 0; i < 5; i++)
            {
                viewport.Update(0.201f);
            }

            Assert.Equal(18, viewport.Playback.StepIndex);
            var late = ReadFrame();
            Assert.NotEqual(early.MeshScale, late.MeshScale);

            viewport.RequestSeek(0.21);
            viewport.Update(10f);
            Assert.Equal(0.2, viewport.PublishedSeconds);
            AssertFrame(early);

            viewport.RequestSeek(2);
            viewport.Update(1f);
            Assert.InRange(viewport.Playback.StepIndex, 4, 17);
            Assert.Equal(0.2, viewport.PublishedSeconds);
            viewport.RequestSeek(0.21);
            viewport.Update(1f);
            Assert.Equal(0.2, viewport.PublishedSeconds);
            AssertFrame(early);

            viewport.RequestSeek(2);
            viewport.Update(1f);
            viewport.RequestSeek(0.21);
            viewport.RequestSeek(1.21);
            FinishSeek();
            Assert.Equal(1.2, viewport.PublishedSeconds);
            AssertFrame(late);

            viewport.RequestSeek(2);
            viewport.Update(0f);
            int reachedStep = viewport.Playback.StepIndex;
            viewport.CancelSeek();
            viewport.Update(5f);
            Assert.Null(viewport.SeekTargetSeconds);
            Assert.Equal(reachedStep / 15d, viewport.PublishedSeconds);
            Assert.Equal(reachedStep, viewport.Playback.StepIndex);

            viewport.RequestSeek(1.21);
            viewport.Update(0f);
            viewport.InvalidateAssessment();
            viewport.Update(1f);
            Assert.NotNull(viewport.SeekTargetSeconds);
            Assert.Equal(reachedStep / 15d, viewport.PublishedSeconds);
            var editedScale = new EffectTrack(EffectTrackKind.Number, EffectTrackInterpolation.Linear);
            editedScale.AddNumberKey(0, 0.1f);
            effect.Elements[0].Tracks.Clear();
            effect.Elements[0].Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Scale, editedScale));
            viewport.RestartAt(effect, viewport.SeekTargetSeconds!.Value);
            FinishSeek();
            Assert.Equal(1.2, viewport.PublishedSeconds);
            Assert.True(viewport.Playback.IsPaused);
            Assert.Equal(new Vector3(0.1f), ReadFrame().MeshScale);

            viewport.RequestSeek(2);
            FinishSeek();
            Assert.True(viewport.Playback.HasEnded);
            Assert.Equal(30, viewport.Playback.StepIndex);
            Assert.Equal(2, viewport.PublishedSeconds);
            Assert.Equal(original, File.ReadAllText(path));

            viewport.RequestSeek(1.9);
            viewport.Update(0f);
            Assert.NotNull(viewport.SeekTargetSeconds);
            var world = viewport.GetOrCreatePreviewWorld();
            viewport.Dispose();
            Assert.Null(viewport.SeekTargetSeconds);
            Assert.Empty(world.Entities);

            void FinishSeek()
            {
                for (int i = 0; i < 8 && viewport.SeekTargetSeconds.HasValue; i++)
                {
                    viewport.Update(1f);
                }

                Assert.Null(viewport.SeekTargetSeconds);
            }

            (Vector3 MeshPosition, Vector3 MeshScale, float Opacity, Particle[] Particles) ReadFrame()
            {
                var world = viewport.GetOrCreatePreviewWorld();
                var mesh = Assert.Single(world.Entities.Select(entity => entity.RootComponent).OfType<StaticModelComponent>());
                var particles = Assert.Single(world.Entities.Select(entity => entity.RootComponent).OfType<ParticleSystemComponent>());
                var snapshot = new List<Particle>();
                foreach (var emitter in particles.RuntimeInstance!.Emitters)
                {
                    foreach (int index in emitter.AliveParticleIndices)
                    {
                        snapshot.Add(emitter.GetParticle(index));
                    }
                }

                Assert.NotEmpty(snapshot);
                return (mesh.Position, mesh.LocalScale, mesh.EffectDraw.Opacity, snapshot.ToArray());
            }

            void AssertFrame((Vector3 MeshPosition, Vector3 MeshScale, float Opacity, Particle[] Particles) expected)
            {
                var reached = ReadFrame();
                Assert.Equal(expected.MeshPosition, reached.MeshPosition);
                Assert.Equal(expected.MeshScale, reached.MeshScale);
                Assert.Equal(expected.Opacity, reached.Opacity);
                Assert.Equal(expected.Particles, reached.Particles);
            }
        });
    }

    [GpuFact]
    public void TheCataloguedSoldierFadeBlendsTheOpaqueSoldierWithoutAnExplicitBlendTrack()
    {
        WithSample((viewport, sample, standInId) =>
        {
            var effect = new VisualEffectAsset();
            effect.Load(JObject.Parse(File.ReadAllText(Path.Combine(sample, "Effects", "SoldierFade.vfx"))));
            Assert.DoesNotContain(Assert.Single(effect.Elements).Tracks, track => track.Property == VisualEffectProperty.Blend);
            viewport.Open(effect);
            Assert.Equal(VisualEffectPreviewState.Blocked, viewport.Assessment.State);

            viewport.SetStandIn(standInId);
            viewport.Open(effect);
            Assert.Equal(VisualEffectPreviewState.Ready, viewport.Assessment.State);
            Assert.True(viewport.Playback.IsPaused);
            var soldier = Assert.Single(Assert.Single(viewport.StandIn!.Children).Children);
            var mesh = Assert.IsType<SkinnedMeshComponent>(soldier.RootComponent);
            var opaquePrimitives = mesh.SkinnedMesh.RiggedModel.Meshes
                .Where(primitive => !SkinnedMaterialCoverage.Resolve(primitive, mesh.Material, mesh.PbrMaterial).IsBlend)
                .ToArray();
            Assert.NotEmpty(opaquePrimitives);
            Assert.All(opaquePrimitives, primitive =>
                Assert.True(SkinnedMaterialCoverage.Resolve(primitive, mesh.Material, mesh.PbrMaterial, mesh.BlendModeOverride, mesh.Opacity).IsComponentBlend));

            float openingOpacity = mesh.Opacity;
            viewport.Playback.StepOnce();
            Assert.InRange(mesh.Opacity, 0.01f, openingOpacity - 0.001f);
            viewport.Playback.Stop();
            Assert.Equal(1f, mesh.Opacity);
            Assert.Null(mesh.BlendModeOverride);
        });
    }

    [GpuFact]
    public void TheCataloguedSoldierDissolveDissolvesTheSoldierStepByStepInThePreview()
    {
        WithSample((viewport, sample, standInId) =>
        {
            var effect = new VisualEffectAsset();
            effect.Load(JObject.Parse(File.ReadAllText(Path.Combine(sample, "Effects", "SoldierDissolve.vfx"))));
            Assert.True(effect.Validate().IsValid, string.Join("; ", effect.Validate().Errors));
            viewport.SetStandIn(standInId);
            viewport.Open(effect);
            Assert.Equal(VisualEffectPreviewState.Ready, viewport.Assessment.State);
            var soldier = Assert.Single(Assert.Single(viewport.StandIn!.Children).Children);
            var mesh = Assert.IsType<SkinnedMeshComponent>(soldier.RootComponent);

            // Opened paused on a frame with visible bounds; from the start, 14 steps of 15 per second take the amount from 0 to 1.
            viewport.Playback.Pause();
            Assert.True(viewport.Playback.Start(effect), viewport.Playback.Failure);
            Assert.Equal(0, viewport.Playback.StepIndex);
            Assert.Equal(0f, mesh.DissolveAmount);
            for (int step = 0; step < 7; step++)
            {
                viewport.Playback.StepOnce();
            }

            Assert.Equal(0.5f, mesh.DissolveAmount, 4);
            Assert.Equal(new Vector3(1f, 0.45f, 0.15f), mesh.DissolveEdgeColor);
            Assert.Equal(0.08f, mesh.DissolveEdgeWidth, 4);
            Assert.Null(mesh.BlendModeOverride);
        });
    }

    [GpuFact]
    public void TheSoldierFadeBlendsTheSameVisibleSurfaceAsExplicitNearestLayer()
    {
        WithSample((viewport, sample, standInId) =>
        {
            var effect = new VisualEffectAsset();
            effect.Load(JObject.Parse(File.ReadAllText(Path.Combine(sample, "Effects", "SoldierFade.vfx"))));
            viewport.SetStandIn(standInId);
            viewport.Open(effect);
            Assert.Equal(VisualEffectPreviewState.Ready, viewport.Assessment.State);
            var soldier = Assert.Single(Assert.Single(viewport.StandIn!.Children).Children);
            var mesh = Assert.IsType<SkinnedMeshComponent>(soldier.RootComponent);
            var host = GpuDeviceHost.Instance;
            var device = host.GraphicsDevice;
            using var renderer = new SkinnedMeshRendererComponent(host.Game);
            using var target = new RenderTarget2D(device, 128, 128, false, SurfaceFormat.Color, DepthFormat.Depth24, 0, RenderTargetUsage.PreserveContents);
            var rendererField = typeof(SkinnedMeshComponent).GetField("_skinnedMeshRendererComponent", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var previousRenderer = rendererField.GetValue(mesh);
            try
            {
                renderer.Initialize();
                renderer.MountShaders(new AssetContentManager());
                rendererField.SetValue(mesh, renderer);
                var bounds = mesh.GetBoundingBox();
                var center = (bounds.Min + bounds.Max) * 0.5f;
                float radius = Vector3.Distance(center, bounds.Max);
                Assert.True(radius > 0f);
                var eye = center + Vector3.Normalize(new Vector3(1f, 0.25f, 2f)) * radius * 2.8f;
                var frame = new RenderFrame(Matrix.CreateLookAt(eye, center, Vector3.Up),
                    Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, 1f, radius * 0.1f, radius * 8f),
                    eye, new Rectangle(0, 0, target.Width, target.Height))
                {
                    Lighting = new LightingContext { AmbientColor = Vector3.One },
                };

                Color[] implicitFade = Draw();
                mesh.BlendModeOverride = RiggedMaterialBlendMode.Alpha;
                mesh.BlendLayering = SkinnedBlendLayering.AllLayers;
                Color[] allLayers = Draw();
                mesh.BlendLayering = SkinnedBlendLayering.NearestLayer;
                Color[] nearest = Draw();

                Assert.True(allLayers.Where((pixel, index) => pixel != nearest[index]).Count() > 25,
                    "The catalogued model must actually overlap itself in this view.");
                Assert.Equal(nearest, implicitFade);

                Color[] Draw()
                {
                    device.SetRenderTarget(target);
                    device.Clear(Color.CornflowerBlue);
                    mesh.Draw(0f);
                    renderer.Flush(in frame, new RenderStats());
                    device.SetRenderTarget(null);
                    var pixels = new Color[target.Width * target.Height];
                    target.GetData(pixels);
                    return pixels;
                }
            }
            finally
            {
                device.SetRenderTarget(null);
                rendererField.SetValue(mesh, previousRenderer);
                host.Game.Components.Remove(renderer);
            }
        });
    }

    [GpuFact]
    public void TheHighlightedJointFollowsTheStandInThePreviewSpawnsAgainOnAReplay()
    {
        WithSample((viewport, sample, _) =>
        {
            var catalog = JObject.Parse(File.ReadAllText(Path.Combine(sample, "AssetInfos.json")));
            var standInEntry = Assert.Single(catalog["asset_infos"]!, entry => (string)entry["name"] == "AttachPointRig"
                && ((string)entry["file_name"]!).EndsWith(".entity", StringComparison.Ordinal));
            var effectEntry = Assert.Single(catalog["asset_infos"]!, entry => (string)entry["name"] == "AttachPointSpark");
            string effectPath = Path.Combine(sample, ((string)effectEntry["file_name"]).Replace('\\', Path.DirectorySeparatorChar));
            var effect = new VisualEffectAsset();
            effect.Load(JObject.Parse(File.ReadAllText(effectPath)));
            Assert.Equal("tip_socket", ((VisualEffectMeshElement)effect.Elements[0]).Anchor!.Bone);
            viewport.SetStandIn((Guid)standInEntry["id"]);
            viewport.Playback.StepsPerSecond = 15;
            viewport.Open(effect);
            Assert.True(viewport.Playback.HasEffect, string.Join("\n", viewport.Assessment.Problems));

            var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
            var window = new MGWindow(desktop, 0, 0, 640, 900);
            desktop.Windows.Add(window);
            const string historyId = "visual-effect-joint-replay-gpu-test";
            var context = new EditorHistoryContext(EditorHistoryContextKind.VisualEffect, historyId);
            try
            {
                using var panel = new VisualEffectAssetInspectorPanel(window, null, null);
                panel.SetHistoryContextId(historyId);
                panel.CreateInspectorContent();
                panel.LoadAsset(effect, effectPath);
                // The preview of the editor, without its view: the panel reads the stand-in the preview spawns.
                typeof(VisualEffectAssetInspectorPanel).GetField("_viewport", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .SetValue(panel, viewport);
                Assert.True(panel.Selection.Select(panel.Selection.GetId("elements/element0")));
                var frame = new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(1.0 / 60.0));
                panel.Update(frame);

                var first = viewport.StandIn;
                Assert.NotNull(first);
                Assert.Equal([Socket(first)], panel.HighlightedJoints);

                // A seek back replays from the start: the preview spawns its stand-in again inside its update, and the joint
                // is resolved on the new one in that same frame, before it is drawn.
                viewport.RequestSeek(0.5);
                panel.Update(frame);
                viewport.RequestSeek(0.0);
                panel.Update(frame);

                var second = viewport.StandIn;
                Assert.NotNull(second);
                Assert.NotSame(first, second);
                Assert.Equal([Socket(second)], panel.HighlightedJoints);
                Assert.DoesNotContain(panel.HighlightedJoints, joint => ReferenceEquals(joint.Mesh.Owner, first));
            }
            finally
            {
                EditorHistoryService.Current.Remove(context);
                EditorDirtyStateService.Current.Remove(context);
            }
        });

        static EditorJointHighlight Socket(CasaEngine.Framework.Scene.Entities.Entity standIn)
        {
            Assert.True(PreviewJointLookup.TryFind(standIn, null, "tip_socket", out SkinnedMeshComponent? mesh, out int index));
            return new EditorJointHighlight(mesh!, index);
        }
    }

    /// <summary>
    /// The catalogued bone walk sample (ADR-0385) on its stand-in: each spark draws its bone when it starts, and the Drawn bone row
    /// of the inspector shows it at the step the preview is on, read again as the preview steps.
    /// </summary>
    [GpuFact]
    public void TheCataloguedBoneWalkSampleShowsTheBoneEachSparkDrewAtThePreviewedStep()
    {
        WithSample((viewport, sample, _) =>
        {
            var catalog = JObject.Parse(File.ReadAllText(Path.Combine(sample, "AssetInfos.json")));
            var standInEntry = Assert.Single(catalog["asset_infos"]!, entry => (string)entry["name"] == "AnchorPoseRig");
            var effectEntry = Assert.Single(catalog["asset_infos"]!, entry => (string)entry["name"] == "AnchorDraws");
            string effectPath = Path.Combine(sample, ((string)effectEntry["file_name"]).Replace('\\', Path.DirectorySeparatorChar));
            var effect = new VisualEffectAsset();
            effect.Load(JObject.Parse(File.ReadAllText(effectPath)));
            viewport.SetStandIn((Guid)standInEntry["id"]);
            viewport.Playback.StepsPerSecond = 15;
            viewport.Open(effect);
            Assert.True(viewport.Playback.HasEffect, string.Join("\n", viewport.Assessment.Problems));
            Assert.Equal(VisualEffectPreviewState.Ready, viewport.Assessment.State);

            var (desktop, runtime) = HeadlessUiTestHarness.NewDesktop(640, 900);
            var window = new MGWindow(desktop, 0, 0, 640, 900);
            desktop.Windows.Add(window);
            const string historyId = "visual-effect-bone-walk-gpu-test";
            var context = new EditorHistoryContext(EditorHistoryContextKind.VisualEffect, historyId);
            try
            {
                using var panel = new VisualEffectAssetInspectorPanel(window, null, null);
                panel.SetHistoryContextId(historyId);
                window.SetContent(panel.CreateInspectorContent());
                panel.LoadAsset(effect, effectPath);
                typeof(VisualEffectAssetInspectorPanel).GetField("_viewport", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .SetValue(panel, viewport);
                var frame = new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(1.0 / 60.0));
                int elapsed = 0;

                Assert.Equal("mixamorig:LeftHand", Shown(1));
                Assert.Equal("(not drawn yet)", Shown(2));

                // Spark 2 starts at 0.4 s, step 6 at 15 steps/s.
                for (int step = 0; step < 6; step++)
                {
                    viewport.Playback.StepOnce();
                }

                Assert.Equal("mixamorig:RightForeArm", Shown(2));
                Assert.Equal("(not drawn yet)", Shown(3));

                string Shown(int element)
                {
                    string id = $"elements/element{element}/anchor/drawn_bone";
                    Assert.True(panel.Selection.Select(panel.Selection.GetId($"elements/element{element}/anchor")));
                    panel.Update(frame);
                    HeadlessUiTestHarness.AdvanceFrame(runtime, desktop, elapsed += 16);
                    panel.Update(frame);
                    Assert.True(panel.Inspector!.Tree.TryFind(id, out var node), id);
                    Assert.True(panel.Inspector.TryGetRow(node, out var row), $"The row of '{id}' is not built.");
                    string text = CasaEngine.Tests.Editor.Inspector.InspectorAdoptionAssert.TextBoxOf(row.Editor!).Text;
                    Assert.Equal(CasaEngine.Tests.Editor.Inspector.InspectorAdoptionAssert.Property<string>(panel.Inspector, id).GetValue(), text);
                    return text;
                }
            }
            finally
            {
                EditorHistoryService.Current.Remove(context);
                EditorDirtyStateService.Current.Remove(context);
            }
        });
    }

    /// <summary>
    /// The catalogued anchor axes and HDR colour sample (ADR-0396, ADR-0397) on its stand-in with the run clip: the preview is
    /// ready and plays its 30 steps with every element, the bars on the hand, the box on its pivot and the HDR sprays and boxes.
    /// </summary>
    [GpuFact]
    public void TheCataloguedAnchorAxesHdrSampleIsReadyAndPlaysOnItsStandIn()
    {
        WithSample((viewport, sample, _) =>
        {
            var catalog = JObject.Parse(File.ReadAllText(Path.Combine(sample, "AssetInfos.json")));
            var standInEntry = Assert.Single(catalog["asset_infos"]!, entry => (string)entry["name"] == "AnchorPoseRig");
            var effectEntry = Assert.Single(catalog["asset_infos"]!, entry => (string)entry["name"] == "AnchorAxesHdr");
            string effectPath = Path.Combine(sample, ((string)effectEntry["file_name"]).Replace('\\', Path.DirectorySeparatorChar));
            var effect = new VisualEffectAsset();
            JObject effectNode = JObject.Parse(File.ReadAllText(effectPath));
            Assert.Equal(VisualEffectAsset.ParticleColorVersion, (int)effectNode["version"]!);
            effect.Load(effectNode);
            Assert.Equal(VisualEffectAsset.CurrentVersion, effect.Version);
            viewport.SetStandIn((Guid)standInEntry["id"]);
            viewport.Playback.StepsPerSecond = 15;
            viewport.SetPreviewClip("Soldier_Run", 1f, true);
            Assert.True(viewport.Start(effect), string.Join("\n", viewport.Assessment.Problems));
            Assert.Equal(VisualEffectPreviewState.Ready, viewport.Assessment.State);
            Assert.Empty(viewport.Assessment.Problems);
            Assert.True(viewport.Playback.HasDrivenClip, viewport.Playback.ClipFailure);

            var handOrientations = new List<Quaternion>();
            for (int step = 1; step < 30; step++)
            {
                viewport.Playback.StepOnce();
                Assert.Equal(step, viewport.Playback.StepIndex);
                var root = Element(0);

                // The bar in the axes of the root keeps the orientation of the stand-in, whatever the hand does.
                Assert.True(MathF.Abs(Quaternion.Dot(Quaternion.Identity, root.Orientation)) > 0.9999f, $"step {step}: {root.Orientation}");
                handOrientations.Add(Element(1).Orientation);

                // The box: size k / 15 about a pivot k / 30 above the anchor, at (-2, 0, 0) from the stand-in.
                var box = Element(2);
                Assert.Equal(step / 15f, box.Scale.X, 4);
                Assert.Equal(step / 30f, box.Position.Y, 4);
                Assert.Equal(-2f, box.Position.X, 4);
            }

            // The bar in the axes of the hand turns with the swinging hand.
            Assert.Contains(handOrientations, orientation => MathF.Abs(Quaternion.Dot(handOrientations[0], orientation)) < 0.999f);
            Assert.True(viewport.Playback.HasEffect, viewport.Playback.Failure);

            CasaEngine.Framework.Scene.Entities.Components.SceneComponent Element(int index)
                => Assert.Single(viewport.GetOrCreatePreviewWorld().Entities,
                    entity => entity.Name != null && entity.Name.StartsWith("Effect '", StringComparison.Ordinal)
                              && entity.Name.EndsWith($" element {index}", StringComparison.Ordinal)).RootComponent!;
        });
    }

    [GpuFact]
    public void TheCataloguedMeshUvTracksSample_ShowsTheCellsItsReadmeGives()
    {
        WithSample((viewport, sample, _) =>
        {
            var catalog = JObject.Parse(File.ReadAllText(Path.Combine(sample, "AssetInfos.json")));
            var entry = Assert.Single(catalog["asset_infos"]!, info => (string)info["name"] == "MeshUvTracks");
            var effect = new VisualEffectAsset();
            effect.Load(JObject.Parse(File.ReadAllText(Path.Combine(sample, ((string)entry["file_name"]).Replace('\\', Path.DirectorySeparatorChar)))));
            viewport.Playback.StepsPerSecond = 15;
            Assert.True(viewport.Start(effect), string.Join("\n", viewport.Assessment.Problems));
            Assert.Equal(VisualEffectPreviewState.Ready, viewport.Assessment.State);

            for (int step = 0; step < 30; step++)
            {
                double time = step / 15.0;
                Near(step < 15 ? new Vector4(0.25f, 0.5f, (float)(0.75 * time / 0.9999), 0f) : new Vector4(0.25f, 0.5f, (float)(0.75 * (time - 1.0)), 0.5f), Uv(0), step);
                Vector2 cell = step < 3 ? Vector2.Zero : step < 12 ? new Vector2(0.25f, 0f) : step < 15 ? new Vector2(0f, 0.5f)
                    : step < 24 ? new Vector2(0.75f, 0.5f) : new Vector2(0.5f, 0f);
                Near(new Vector4(0.25f, 0.5f, cell.X, cell.Y), Uv(1), step);
                viewport.Playback.StepOnce();
            }

            Vector4 Uv(int index)
                => Assert.IsType<CasaEngine.Framework.Scene.Entities.Components.StaticModelComponent>(
                    Assert.Single(viewport.GetOrCreatePreviewWorld().Entities,
                        entity => entity.Name != null && entity.Name.StartsWith("Effect '", StringComparison.Ordinal)
                                  && entity.Name.EndsWith($" element {index}", StringComparison.Ordinal)).RootComponent).EffectDraw!.UvTransform;

            static void Near(Vector4 expected, Vector4 actual, int step)
                => Assert.True(Vector4.Distance(expected, actual) < 1e-4f, $"step {step}: expected {expected}, got {actual}");
        });
    }

    /// <summary>
    /// The arrival of a path in the preview (ADR-0411): an empty entity in front of the stand-in, at the distance of the preview, or
    /// the chosen entity turned towards it; the path of the selected element is drawn and nothing of it is saved.
    /// </summary>
    [GpuFact]
    public void ThePathOfTheSelectedElement_IsDrawnUpToTheEndEntityOfThePreview()
    {
        WithSample((viewport, _, soldier) =>
        {
            var effect = new VisualEffectAsset { Name = "path", DurationSeconds = 2.0 };
            var box = new VisualEffectMeshElement
            {
                ModelAssetId = Guid.Parse("f2ad5a59-11e7-5141-8c75-f0500dc9d0d3"),
                Anchor = new EffectAnchorData { Position = Vector3.Zero },
                EndAnchor = new EffectAnchorData { Target = "$foe" },
                Path = new EffectPathData { Arc = new EffectPathArcData { Up = 1f } },
            };
            effect.Elements.Add(box);
            viewport.Playback.StepsPerSecond = 15;
            viewport.Open(effect);
            Assert.True(viewport.Playback.HasEffect, string.Join("\n", viewport.Assessment.Problems));
            Assert.Null(viewport.StandIn);
            Near(new Vector3(0f, 0f, -3f), viewport.EndStandIn!.RootComponent!.LocalPosition);

            var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
            var window = new MGWindow(desktop, 0, 0, 640, 900);
            desktop.Windows.Add(window);
            const string historyId = "visual-effect-path-gpu-test";
            var context = new EditorHistoryContext(EditorHistoryContextKind.VisualEffect, historyId);
            try
            {
                using var panel = new VisualEffectAssetInspectorPanel(window, null, null);
                panel.SetHistoryContextId(historyId);
                panel.CreateInspectorContent();
                panel.LoadAsset(effect, Path.Combine(Path.GetTempPath(), "path.vfx"));
                typeof(VisualEffectAssetInspectorPanel).GetField("_viewport", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .SetValue(panel, viewport);
                var frame = new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(1.0 / 60.0));
                panel.Update(frame);
                Assert.Empty(panel.HighlightedPath);

                Assert.True(panel.Selection.Select(panel.Selection.GetId("elements/element0")));
                panel.Update(frame);
                Assert.Equal(33, panel.HighlightedPath.Count);
                Near(Vector3.Zero, panel.HighlightedPath[0]);
                Near(new Vector3(0f, 1f, -1.5f), panel.HighlightedPath[16]);
                Near(new Vector3(0f, 0f, -3f), panel.HighlightedPath[^1]);

                Assert.True(InspectorAdoptionAssert.Property<float>(panel.Inspector!, "preview/end_distance").TrySetValue(5f));
                Assert.False(InspectorAdoptionAssert.Property<float>(panel.Inspector!, "preview/end_distance").TrySetValue(-1f));
                Assert.True(InspectorAdoptionAssert.Property<Guid>(panel.Inspector!, "preview/end_entity").TrySetValue(soldier));
                panel.Update(frame);
                Assert.Empty(viewport.Assessment.Problems);
                Near(new Vector3(0f, 0f, -5f), panel.HighlightedPath[^1]);
                Assert.NotEqual("Preview end", viewport.EndStandIn!.Name);
                Near(Vector3.UnitZ, Vector3.Transform(Vector3.Forward, viewport.EndStandIn.RootComponent!.LocalOrientation));
                Assert.False(panel.IsModified);
            }
            finally
            {
                EditorHistoryService.Current.Remove(context);
                EditorDirtyStateService.Current.Remove(context);
            }

            static void Near(Vector3 expected, Vector3 actual)
                => Assert.True(Vector3.Distance(expected, actual) < 1e-4f, $"expected {expected}, was {actual}");
        });
    }

    /// <summary>
    /// The catalogued samples of the elements of version 12, on their stand-in with the run clip: the preview is ready, plays each
    /// effect to its end, and every element is shown at one step at least.
    /// </summary>
    [GpuTheory]
    [InlineData("BackgroundSky")]
    [InlineData("TextureFlow")]
    [InlineData("MorphShapes")]
    [InlineData("CameraFrame")]
    [InlineData("AnchorPath")]
    public void ACataloguedElementSample_IsReadyAndShowsEveryElement(string name)
    {
        WithSample((viewport, sample, _) =>
        {
            var catalog = JObject.Parse(File.ReadAllText(Path.Combine(sample, "AssetInfos.json")));
            var standInEntry = Assert.Single(catalog["asset_infos"]!, entry => (string)entry["name"] == "AnchorPoseRig");
            var effectEntry = Assert.Single(catalog["asset_infos"]!, entry => (string)entry["name"] == name);
            string effectPath = Path.Combine(sample, ((string)effectEntry["file_name"]).Replace('\\', Path.DirectorySeparatorChar));
            var effect = new VisualEffectAsset();
            effect.Load(JObject.Parse(File.ReadAllText(effectPath)));
            viewport.SetStandIn((Guid)standInEntry["id"]);
            viewport.Playback.StepsPerSecond = 15;
            viewport.SetPreviewClip("Soldier_Run", 1f, true);
            Assert.True(viewport.Start(effect), string.Join("\n", viewport.Assessment.Problems));
            Assert.Equal(VisualEffectPreviewState.Ready, viewport.Assessment.State);
            Assert.Empty(viewport.Assessment.Problems);

            var shown = new HashSet<string>(StringComparer.Ordinal);
            for (int step = 0; step < (int)Math.Round(effect.DurationSeconds * 15) - 1; step++)
            {
                foreach (var entity in viewport.GetOrCreatePreviewWorld().Entities)
                {
                    if (entity.IsVisible && entity.IsEnabled && entity.Name?.StartsWith($"Effect '{name}' element ", StringComparison.Ordinal) == true)
                    {
                        shown.Add(entity.Name);
                    }
                }

                viewport.Playback.StepOnce();
            }

            Assert.Equal(effect.Elements.Count, shown.Count);
        });
    }

    [GpuFact]
    public void AGroupTint_IsSeenOnAFloorOfItsGroup_AndNeverOnTheStandIn()
    {
        WithSample((viewport, _, standIn) =>
        {
            var effect = new VisualEffectAsset { Name = "night", DurationSeconds = 1.0 };
            var tint = (VisualEffectGroupTintElement)VisualEffectAssetEditing.AddElement(effect, VisualEffectElementType.GroupTint);
            tint.Group = "walls";
            tint.Tracks[1].Track.AddNumberKey(0.5, 1f);
            viewport.SetStandIn(standIn);
            viewport.Playback.StepsPerSecond = 15;
            viewport.Open(effect);

            Assert.Equal(VisualEffectPreviewState.Ready, viewport.Assessment.State);
            Assert.StartsWith("First visible effect", viewport.OpeningNote);
            var groups = viewport.GetOrCreatePreviewWorld().RuntimeSystems.RenderGroups;
            Assert.Equal("walls", groups.GetGroup(viewport.GroupFloor!));
            Assert.True(groups.GetDrawnTint(viewport.GroupFloor!).Amount > 0f);
            Assert.Equal(0f, groups.GetDrawnTint(viewport.StandIn!).Amount);
            Assert.True(viewport.GetFocusBounds().Max.X - viewport.GetFocusBounds().Min.X > 7f);

            // Another start keeps one floor; hiding it, or an effect without a tint, removes it.
            Assert.True(viewport.Start(effect));
            Assert.Single(viewport.GetOrCreatePreviewWorld().Entities, entity => entity.Name == "Group floor");
            viewport.ShowGroupFloor = false;
            Assert.True(viewport.Start(effect));
            Assert.Null(viewport.GroupFloor);
            viewport.ShowGroupFloor = true;
            Assert.True(viewport.Start(effect));
            Assert.NotNull(viewport.GroupFloor);
            viewport.Start(new VisualEffectAsset { Name = "none", DurationSeconds = 1.0 });
            Assert.Null(viewport.GroupFloor);
        });
    }

    [GpuFact]
    public void AScreenVeil_IsHeldByTheServiceOfThePreview_AndOpensAtItsFirstVisibleStep()
    {
        WithSample((viewport, _, _) =>
        {
            var effect = new VisualEffectAsset { Name = "flash", DurationSeconds = 1.0 };
            VisualEffectElement veil = VisualEffectAssetEditing.AddElement(effect, VisualEffectElementType.ScreenVeil);
            veil.StartSeconds = 0.4;
            viewport.Playback.StepsPerSecond = 10;
            viewport.Open(effect);

            Assert.Equal(VisualEffectPreviewState.Ready, viewport.Assessment.State);
            Assert.StartsWith("First visible effect at 0.400 s", viewport.OpeningNote);
            var service = viewport.Playback.ScreenEffects;
            var held = Assert.Single(service.Veils);
            Assert.Same(viewport.GetOrCreatePreviewWorld(), held.World);
            Assert.Equal(0.5f, held.Opacity);

            // The same service on the clock of the world, and nothing left once the preview stops.
            viewport.Playback.StepsPerSecond = 0;
            Assert.True(viewport.Start(effect));
            Assert.Single(service.Veils);
            viewport.Playback.Stop();
            Assert.Empty(service.Veils);
        });
    }

    private static void WithSample(Action<VisualEffectPreviewViewport, string, Guid> test)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var root = new DirectoryInfo(AppContext.BaseDirectory);
            while (root != null && !File.Exists(Path.Combine(root.FullName, "CasaEngine.MonoGame.sln")))
            {
                root = root.Parent;
            }

            Assert.NotNull(root);
            string sample = Path.Combine(root.FullName, "Projects", "SkinnedAnimationSample");
            var entries = Assert.IsType<JArray>(JObject.Parse(File.ReadAllText(Path.Combine(sample, "AssetInfos.json")))["asset_infos"]);
            var infos = entries.Cast<JObject>().Select(data =>
            {
                var info = new AssetInfo();
                info.Load(data);
                return info;
            }).ToDictionary(info => info.Id);
            var content = new AssetContentManager
            {
                RuntimeContext = new EngineRuntimeContext(null, sample, id => infos.GetValueOrDefault(id)),
            };
            content.Initialize(GpuDeviceHost.Instance.GraphicsDevice);
            AssetLoaderRegistry.RegisterLoaders(content);

            var runtime = (HostedEditorGameAdapter)RuntimeHelpers.GetUninitializedObject(typeof(HostedEditorGameAdapter));
            runtime.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;
            typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(runtime, new GameComponentCollection());
            SetGameField(nameof(CasaEngineGame.PhysicsSystemComponent), new PhysicsSystemComponent(runtime));
            SetGameField(nameof(CasaEngineGame.AssetContentManager), content);
            SetGameField(nameof(CasaEngineGame.GameManager), new GameManager(null));

            using var viewport = new VisualEffectPreviewViewport(runtime);
            test(viewport, sample, infos.Values.Single(info => info.Name == "SoldierHierarchy").Id);

            void SetGameField(string property, object value)
                => typeof(CasaEngineGame).GetField($"<{property}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .SetValue(runtime, value);
        });
    }
}
