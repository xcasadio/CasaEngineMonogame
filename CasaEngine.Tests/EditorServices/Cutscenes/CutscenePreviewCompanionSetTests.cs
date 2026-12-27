using System.Reflection;
using CasaEngine.Core.Time;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.Cutscenes;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.EditorServices.Cutscenes;

/// <summary>
/// The companion cutscenes of the preview (ADR-0383), in a world built in memory and driven as the preview session drives it:
/// the companions are prepared and run up to the start of the edited cutscene, the edited cutscene plays on the director of the
/// world, and before each step the companions whose start is reached start. Every step is a fixed step of
/// <see cref="CutscenePreviewTransport.StepSeconds"/>: nothing here says how a play at the time of the frames behaves. A host that
/// plays the same cutscenes on two directors of its own, as a game does (ADR-0302), is the reference. Runs in
/// <see cref="ProjectEnvironmentCollection"/>: the asset catalogue is global state.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CutscenePreviewCompanionSetTests
{
    private const float Step = CutscenePreviewTransport.StepSeconds;
    private static readonly Guid ActorsId = Guid.Parse("00000000-0000-0000-0000-00000000d356");
    private static readonly Guid SecondId = Guid.Parse("00000000-0000-0000-0000-00000000d357");
    private static readonly Guid ThirdId = Guid.Parse("00000000-0000-0000-0000-00000000d358");
    private static readonly Vector3 ModelStart = new(0f, 0f, -4f);
    private static readonly Vector3 Far = new(0f, 0f, -10f);
    private static readonly Vector3 BoneOffset = new(0f, 1f, 0f);

    /// <summary>The preview of a world: its host, its companions and the stepper the session is.</summary>
    private sealed class Preview : ICutscenePreviewStepper
    {
        private readonly World _world;

        public Preview(World world)
        {
            _world = world;
            Host = new CutscenePreviewEffectHost();
            Companions = new CutscenePreviewCompanionSet(Host);
            Edited.EffectHost = Host;
            Edited.Ended += (_, _) => Companions.Stop();
        }

        public CutscenePreviewEffectHost Host { get; }

        public CutscenePreviewCompanionSet Companions { get; }

        public CutsceneDirector Edited => _world.CutsceneDirector;

        public int RandomSeed { get; set; }

        public bool IsPlaying => Edited.IsPlaying;

        public double PlayElapsedSeconds => Edited.PlayElapsedSeconds;

        public void Launch(CutsceneAsset edited, params CutscenePreviewCompanionBinding[] companions)
            => Launch(edited, _ => null, companions);

        public void Launch(CutsceneAsset edited, Func<Guid, CutsceneAsset> load, params CutscenePreviewCompanionBinding[] companions)
        {
            Companions.Launch(_world, companions, load, RandomSeed);
            Companions.RunUntilEditedStart(this);
            Edited.Play(edited);
            if (!Edited.IsPlaying)
            {
                Companions.Stop();
            }
        }

        public void Step(float seconds)
        {
            if (Edited.IsPlaying)
            {
                Companions.LaunchDue(Edited.PlayElapsedSeconds);
            }

            _world.Update(seconds);
        }

        public void Steps(int count)
        {
            for (int index = 0; index < count; index++)
            {
                Step(CutscenePreviewTransport.StepSeconds);
            }
        }
    }

    private sealed class Actor : SceneComponent
    {
        public override EntityComponent Clone() => new Actor();
    }

    private static Entity AddActor(World world, string name, Vector3 position)
    {
        var entity = new Entity { Name = name, RootComponent = new Actor { LocalPosition = position } };
        world.Entities.Add(entity);
        return entity;
    }

    private static CutsceneAsset Asset(string name, CutsceneActionData root, Guid id = default, params string[] roles)
    {
        var asset = new CutsceneAsset { Name = name, AssetId = id, RootAction = root };
        asset.Roles.AddRange(roles);
        return asset;
    }

    private static SequenceCutsceneActionData Sequence(params CutsceneActionData[] actions)
    {
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.AddRange(actions);
        return sequence;
    }

    private static ParallelCutsceneActionData Parallel(params CutsceneActionData[] actions)
    {
        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.AddRange(actions);
        return parallel;
    }

    private static WaitCutsceneActionData Wait(float seconds) => new() { Seconds = seconds };

    private static CutscenePreviewCompanionBinding Companion(Guid id, float start, CutscenePreviewBinding binding = null, int ignored = 0)
        => new(id, start, binding ?? CutscenePreviewBinding.None, ignored);

    private static CutscenePreviewBinding Bound(string role, Entity entity)
        => new(true, new Dictionary<string, Entity> { [role] = entity }, new Dictionary<string, float>(), "Bindings", 1, string.Empty);

    private static int ExtraDirectorCount(World world)
    {
        var field = typeof(WorldRuntimeSystems).GetField("_extraCutsceneDirectors", BindingFlags.Instance | BindingFlags.NonPublic)!;
        return ((List<CutsceneDirector>)field.GetValue(world.RuntimeSystems)!).Count;
    }

    private static void AssertNear(Vector3 expected, Vector3 actual, string label, float tolerance = 1e-5f)
        => Assert.True(Vector3.Distance(expected, actual) < tolerance, $"{label}: expected {expected}, got {actual}");

    // The need of ADR-0383: the camera of the edited cutscene follows a bone that a companion animates.
    private static CutsceneAsset CameraCutscene()
    {
        var eye = new CameraShotPointData { Target = "Model", Bone = "Hand", Offset = BoneOffset, Follow = true };
        var shot = new CameraShotCutsceneActionData { EntityName = "Camera", Eye = eye, Focus = new CameraShotPointData { Position = Far } };
        return Asset("Camera", Parallel(Wait(1f), shot));
    }

    private static CutsceneAsset ActorsCutscene()
        => Asset("Actors", Sequence(new PlayClipCutsceneActionData { EntityName = "Model", Clip = "Reach", Wait = PlayClipWait.None }, Wait(1f)), ActorsId);

    private static List<(Vector3 Camera, Vector3 Bone)> RecordCamera(bool asAHost, int steps)
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson([0, 1, 2]));
        // The model joins the world as an entity of a loaded world does, so that the world updates it and its clip advances.
        var mesh = new SkinnedMeshComponent { SkinnedMesh = PlaySoundAtEntityCutsceneActionTests.CreateSkinnedMesh(), LocalPosition = ModelStart };
        var model = new Entity { Name = "Model", RootComponent = mesh };
        rig.World.AddEntityReferenceImmediate(new EntityReference { Entity = model }, model);
        var camera = CameraTrackTestRig.Camera(rig.AddCamera(null, "Camera", string.Empty));
        var frames = new List<(Vector3, Vector3)>();
        Preview preview = null;
        if (asAHost)
        {
            CutsceneDirector actors = rig.World.RuntimeSystems.CreateCutsceneDirector();
            actors.Play(ActorsCutscene());
            rig.World.CutsceneDirector.Play(CameraCutscene());
        }
        else
        {
            preview = new Preview(rig.World);
            preview.Launch(CameraCutscene(), _ => ActorsCutscene(), Companion(ActorsId, 0f));
        }

        for (int step = 0; step < steps; step++)
        {
            if (asAHost)
            {
                rig.World.Update(Step);
            }
            else
            {
                preview!.Step(Step);
            }

            Assert.Equal(CutsceneRuntimeState.Playing, rig.World.CutsceneDirector.GetDebugSnapshot().State);
            frames.Add((camera.LocalPosition, Vector3.Transform(mesh.CurrentModelPose!.GetTransform(1).Translation, mesh.WorldMatrixWithScale)));
        }

        return frames;
    }

    /// <summary>ADR-0544: the preview seed gives each companion a seed of its own, the same at each launch with that seed.</summary>
    [Fact]
    public void Companions_PlayWithSeedsDerivedFromThePreviewSeedAndTheirRank()
    {
        var world = new World();
        var preview = new Preview(world);
        int[] Seeds(int previewSeed)
        {
            preview.RandomSeed = previewSeed;
            preview.Launch(Asset("Edited", Wait(1f)), _ => Asset("Any", Wait(1f)), Companion(ActorsId, 0f), Companion(SecondId, 0f));
            return [preview.Companions.GetDirector(0).PlayRandomSeed, preview.Companions.GetDirector(1).PlayRandomSeed];
        }

        int[] first = Seeds(0);
        int[] next = Seeds(1);

        Assert.Equal(first, Seeds(0));
        Assert.Equal(6, first.Concat(next).Concat([0, 1]).Distinct().Count());
    }

    [Fact]
    public void TheCameraOfTheEditedCutscene_FollowsABoneAnimatedByACompanion_AtEachStep_AsInAHost()
    {
        List<(Vector3 Camera, Vector3 Bone)> preview = RecordCamera(asAHost: false, steps: 30);
        List<(Vector3 Camera, Vector3 Bone)> host = RecordCamera(asAHost: true, steps: 30);

        // On the coroutine manager of the world, the branches of a Parallel start at the next update: the shot is posed from the
        // second step on, in the preview as in the host.
        float previous = float.MinValue;
        for (int step = 0; step < preview.Count; step++)
        {
            AssertNear(host[step].Camera, preview[step].Camera, $"host, step {step}");
            AssertNear(host[step].Bone, preview[step].Bone, $"host bone, step {step}");
            if (step == 0)
            {
                continue;
            }

            AssertNear(preview[step].Bone + BoneOffset, preview[step].Camera, $"step {step}");
            Assert.True(preview[step].Bone.X >= previous, $"the bone does not go back, step {step}");
            previous = preview[step].Bone.X;
        }

        Assert.True(preview[^1].Bone.X > preview[0].Bone.X + 0.5f, "the clip of the companion moved the bone");
    }

    // A positive start: the companion starts at its instant, so the pose it records for RestoreTransform is the one of that instant.
    private static (float Final, float AtLaunch, int LaunchStep) PlayRestoreAtHalfSecond(bool asAHost)
    {
        var world = new World();
        Entity box = AddActor(world, "Box", Vector3.Zero);

        // The edited cutscene goes on after its move: the companion ends before it, so it is not stopped by its end.
        var edited = Asset("Mover", Sequence(new MoveByCutsceneActionData { EntityName = "Box", Offset = new Vector3(6f, 0f, 0f), Seconds = 0.6f }, Wait(1f)));
        CutsceneAsset Restorer() => Asset("Restorer", Sequence(Wait(0.25f), new RestoreTransformCutsceneActionData { EntityName = "$actor" }), ActorsId, "actor");

        int launchStep = -1;
        float atLaunch = float.NaN;
        if (asAHost)
        {
            CutsceneDirector companion = world.RuntimeSystems.CreateCutsceneDirector();
            world.CutsceneDirector.Play(edited);
            for (int step = 0; step < 60; step++)
            {
                if (step == 30)
                {
                    companion.Play(Restorer(), new Dictionary<string, Entity> { ["actor"] = box });
                    launchStep = step;
                    atLaunch = box.RootComponent!.LocalPosition.X;
                }

                world.Update(Step);
            }
        }
        else
        {
            var preview = new Preview(world);
            preview.Launch(edited, _ => Restorer(), Companion(ActorsId, 0.5f, Bound("actor", box)));
            for (int step = 0; step < 60; step++)
            {
                bool before = preview.Companions.IsLaunched(0);
                float x = box.RootComponent!.LocalPosition.X;
                preview.Step(Step);
                if (!before && preview.Companions.IsLaunched(0))
                {
                    launchStep = step;
                    atLaunch = x;
                }
            }
        }

        return (box.RootComponent!.LocalPosition.X, atLaunch, launchStep);
    }

    [Fact]
    public void APositiveStart_StartsTheCompanionAtItsStep_AndItsRestoreReturnsToThePoseOfThatInstant_AsInAHost()
    {
        (float previewX, float previewAtLaunch, int previewStep) = PlayRestoreAtHalfSecond(asAHost: false);
        (float hostX, float hostAtLaunch, int hostStep) = PlayRestoreAtHalfSecond(asAHost: true);

        Assert.Equal(30, previewStep);
        Assert.Equal(hostStep, previewStep);
        Assert.Equal(hostAtLaunch, previewAtLaunch, 1e-5f);
        Assert.Equal(hostX, previewX, 1e-5f);

        // The pose of the instant of the start, which the move had left; a play started at 0 would have restored 0.
        Assert.Equal(previewAtLaunch, previewX, 1e-5f);
        Assert.True(previewAtLaunch > 1f, $"the move had moved the entity at the start of the companion: {previewAtLaunch}");
    }

    // A negative start: the companion plays its steps first, then the edited cutscene starts at 0.
    private static List<float> PlayNegativeStart(bool asAHost, out long editedFrames, out int prerollSteps)
    {
        var world = new World();
        Entity box = AddActor(world, "Box", Vector3.Zero);
        var edited = Asset("Waiter", Wait(1f));
        CutsceneAsset Mover() => Asset("Mover", new MoveByCutsceneActionData { EntityName = "Box", Offset = new Vector3(6f, 0f, 0f), Seconds = 1f }, ActorsId);
        var positions = new List<float>();
        prerollSteps = 0;
        if (asAHost)
        {
            world.RuntimeSystems.CreateCutsceneDirector().Play(Mover());
            for (int step = 0; step < 30; step++)
            {
                world.Update(Step);
            }

            world.CutsceneDirector.Play(edited);
            positions.Add(box.RootComponent!.LocalPosition.X);
            for (int step = 0; step < 20; step++)
            {
                world.Update(Step);
                positions.Add(box.RootComponent!.LocalPosition.X);
            }
        }
        else
        {
            var preview = new Preview(world);
            preview.Launch(edited, _ => Mover(), Companion(ActorsId, -0.5f));
            prerollSteps = preview.Companions.PrerollStepCount;
            positions.Add(box.RootComponent!.LocalPosition.X);
            for (int step = 0; step < 20; step++)
            {
                preview.Step(Step);
                positions.Add(box.RootComponent!.LocalPosition.X);
            }
        }

        editedFrames = world.CutsceneDirector.PlayElapsedFrames;
        return positions;
    }

    [Fact]
    public void ANegativeStart_RunsTheCompanionFirst_ThenTheEditedCutsceneFromZero_AsAHostThatStartsItEarlier()
    {
        List<float> preview = PlayNegativeStart(asAHost: false, out long previewFrames, out int prerollSteps);
        List<float> host = PlayNegativeStart(asAHost: true, out long hostFrames, out _);

        Assert.Equal(30, prerollSteps);
        Assert.Equal(20, previewFrames);
        Assert.Equal(hostFrames, previewFrames);
        Assert.True(preview[0] > 0.5f, $"the companion moved the entity before the edited cutscene started: {preview[0]}");
        for (int index = 0; index < preview.Count; index++)
        {
            Assert.Equal(host[index], preview[index], 1e-5f);
        }
    }

    [Fact]
    public void ANegativeStart_IsRoundedToTheNearestStep()
    {
        var world = new World();
        var preview = new Preview(world);

        preview.Companions.Launch(world, [Companion(ActorsId, -0.0249f), Companion(SecondId, -0.1f)], _ => Asset("Any", Wait(1f)), 0);

        Assert.Equal(6, preview.Companions.PrerollStepCount);
    }

    [Fact]
    public void CompanionsOfTheSameStart_StartBeforeTheEditedCutscene_InTheirOrder_AndRunInThatOrderAtEachUpdate()
    {
        var world = new World();
        var preview = new Preview(world);
        var order = new List<string>();
        CutsceneAsset Raiser(string name, Guid id) => Asset(name, Sequence(new EventCutsceneActionData { Name = name }, Wait(1f)), id);
        var load = new Dictionary<Guid, CutsceneAsset> { [ActorsId] = Raiser("first", ActorsId), [SecondId] = Raiser("second", SecondId) };
        world.CutsceneDirector.EventRaised += (in CutsceneEventNotification notification) => order.Add(notification.Name);

        preview.Companions.Launch(world, [Companion(ActorsId, 0f), Companion(SecondId, 0f)], id => load[id], 0);
        for (int index = 0; index < preview.Companions.Count; index++)
        {
            preview.Companions.GetDirector(index)!.EventRaised += (in CutsceneEventNotification notification) => order.Add(notification.Name);
        }

        preview.Companions.RunUntilEditedStart(preview);
        world.CutsceneDirector.Play(Raiser("edited", Guid.Empty));
        preview.Step(Step);

        Assert.Equal(["first", "second", "edited"], order);
    }

    [Fact]
    public void AnExitOnInputOfACompanion_ArmsNothing_AndIsNoted_WhileTheOneOfTheEditedCutsceneArms()
    {
        var world = new World();
        var preview = new Preview(world);
        ExitOnInputCutsceneActionData Exit(string next)
        {
            var exit = new ExitOnInputCutsceneActionData { Mapping = "Pad", NextCutscene = next };
            exit.Inputs.Add("Confirm");
            return exit;
        }

        ExitOnInputCutsceneActionData editedExit = Exit("AfterEdited");
        preview.Launch(Asset("Edited", Sequence(Wait(0.1f), editedExit, Wait(1f))), _ => Asset("Actors", Sequence(Exit("AfterActors"), Wait(1f)), ActorsId), Companion(ActorsId, 0f));
        preview.Steps(2);

        Assert.Null(preview.Host.ArmedInput);
        Assert.Empty(preview.Host.Requests);
        Assert.Equal(CutsceneRuntimeState.Playing, preview.Companions.GetState(0));
        Assert.Contains("its ExitOnInput is not armed by the preview", preview.Companions.Note, StringComparison.Ordinal);

        preview.Steps(10);

        Assert.Same(editedExit, preview.Host.ArmedInput);
    }

    [Fact]
    public void ASeekAndFrameSteps_GiveTheSamePose_AtTheSameInstant()
    {
        float Run(bool seek)
        {
            var world = new World();
            Entity box = AddActor(world, "Box", Vector3.Zero);
            var preview = new Preview(world);
            var transport = new CutscenePreviewTransport();
            preview.Launch(
                Asset("Waiter", Wait(2f)),
                _ => Asset("Mover", new MoveByCutsceneActionData { EntityName = "Box", Offset = new Vector3(6f, 0f, 0f), Seconds = 1f }, ActorsId),
                Companion(ActorsId, 0.25f));
            transport.Start();
            if (seek)
            {
                transport.Seek(0.75, preview.PlayElapsedSeconds);
            }
            else
            {
                transport.StepFrames(45);
            }

            for (int frame = 0; frame < 200 && (transport.Mode != CutscenePreviewTransportMode.Paused || transport.PendingFrameSteps > 0); frame++)
            {
                transport.Advance(preview, Step);
            }

            Assert.Equal(0.75, preview.PlayElapsedSeconds, 1e-4);
            return box.RootComponent!.LocalPosition.X;
        }

        float seeked = Run(seek: true);
        float stepped = Run(seek: false);

        Assert.Equal(stepped, seeked, 1e-5f);
        Assert.True(seeked > 0.5f, $"the companion started at 0.25 s moved the entity: {seeked}");
    }

    [Fact]
    public void TheEndOfTheEditedCutscene_StopsTheCompanions_AndStartsNoOther()
    {
        var world = new World();
        Entity box = AddActor(world, "Box", Vector3.Zero);
        var preview = new Preview(world);
        preview.Launch(
            Asset("Short", Wait(0.5f)),
            id => id == ActorsId
                ? Asset("Mover", new MoveByCutsceneActionData { EntityName = "Box", Offset = new Vector3(6f, 0f, 0f), Seconds = 2f }, ActorsId)
                : Asset("Late", Wait(1f), SecondId),
            Companion(ActorsId, 0f),
            Companion(SecondId, 1f));

        preview.Steps(40);
        float atEnd = box.RootComponent!.LocalPosition.X;
        preview.Steps(40);

        Assert.Equal(CutsceneRuntimeState.Completed, preview.Edited.GetDebugSnapshot().State);
        Assert.Equal(CutsceneRuntimeState.Stopped, preview.Companions.GetState(0));
        Assert.False(preview.Companions.GetDirector(0)!.IsPlaying);
        Assert.False(preview.Companions.IsLaunched(1));
        Assert.Equal(atEnd, box.RootComponent!.LocalPosition.X);
        Assert.True(atEnd > 0f && atEnd < 6f, $"the entity keeps the pose of the stop, before the end of the move: {atEnd}");
        Assert.Contains("'" + SecondId + "' from 1 s, not started", preview.Companions.Note, StringComparison.Ordinal);
    }

    [Fact]
    public void TheEndOfTheEditedCutscene_NotesALateCompanionAsNotStarted_WhenNoCompanionPlays()
    {
        var world = new World();
        var preview = new Preview(world);
        preview.Launch(
            Asset("Short", Wait(0.5f)),
            id => Asset("Late", Wait(1f), SecondId),
            Companion(SecondId, 1f));

        Assert.Contains("from 1 s, waiting", preview.Companions.Note, StringComparison.Ordinal);

        preview.Steps(60);

        Assert.False(preview.Companions.IsLaunched(0));
        Assert.Contains("from 1 s, not started", preview.Companions.Note, StringComparison.Ordinal);
    }

    [Fact]
    public void Release_ReleasesTheDirectorsOfTheCompanions_AndALaunchCreatesNewOnes()
    {
        var world = new World();
        var preview = new Preview(world);
        preview.Launch(Asset("Edited", Wait(1f)), _ => Asset("Actors", Wait(1f), ActorsId), Companion(ActorsId, 0f), Companion(SecondId, 0f));
        CutsceneDirector first = preview.Companions.GetDirector(0)!;
        Assert.False(first.DrawsEffectSeeds);
        Assert.Equal(2, ExtraDirectorCount(world));

        preview.Companions.Release();

        Assert.True(first.IsReleased);
        Assert.Equal(0, ExtraDirectorCount(world));
        Assert.Equal(0, preview.Companions.Count);
        Assert.Equal(string.Empty, preview.Companions.Note);

        preview.Launch(Asset("Edited", Wait(1f)), _ => Asset("Actors", Wait(1f), ActorsId), Companion(ActorsId, 0f));
        Assert.Equal(1, ExtraDirectorCount(world));
        Assert.NotSame(first, preview.Companions.GetDirector(0));
    }

    [Fact]
    public void WithoutCompanions_NoDirectorIsCreated_AndThereIsNoNote()
    {
        var world = new World();
        var preview = new Preview(world);

        preview.Launch(Asset("Edited", Wait(1f)));
        preview.Steps(3);

        Assert.Equal(0, ExtraDirectorCount(world));
        Assert.Equal(0, preview.Companions.Count);
        Assert.Equal(0, preview.Companions.PrerollStepCount);
        Assert.Equal(string.Empty, preview.Companions.Note);
        Assert.Equal(3, preview.Edited.PlayElapsedFrames);
    }

    [Fact]
    public void ACompanionThatCannotPlay_LetsTheEditedCutscenePlay_AndIsNamedInTheNote()
    {
        AssetCatalog.ClearInternal();
        try
        {
            AssetCatalog.AddInternal(new AssetInfo(ActorsId) { Name = "Actors", FileName = "actors.cutscene", AssetType = "cutscene" });
            var world = new World();
            var preview = new Preview(world);
            var unbound = new CutscenePreviewBinding(
                true, new Dictionary<string, Entity>(), new Dictionary<string, float>(), "Bindings", 1,
                "Cutscene Binding on 'Bindings': the role 'self' is bound to 'Nobody', which is not an entity of the world.");
            var fourthId = Guid.NewGuid();

            preview.Launch(
                Asset("Edited", Wait(1f)),
                id => id == SecondId ? throw new InvalidOperationException("broken file")
                    : id == fourthId ? Asset("NeedsARole", Wait(1f), fourthId, "self")
                    : null,
                Companion(ActorsId, 0f, unbound),
                Companion(SecondId, 0f),
                Companion(ThirdId, 0f),
                Companion(fourthId, 0f));

            Assert.True(preview.Edited.IsPlaying);
            string note = preview.Companions.Note;
            Assert.Contains("'Actors' from 0 s, not played: Cutscene Binding on 'Bindings': the role 'self' is bound to 'Nobody'", note, StringComparison.Ordinal);
            Assert.Contains("cannot be loaded: broken file", note, StringComparison.Ordinal);
            Assert.Contains("'" + ThirdId + "' from 0 s, not played: its cutscene asset is not found", note, StringComparison.Ordinal);
            Assert.Contains("Invalid", note, StringComparison.Ordinal);
            Assert.Contains("'self'", note[note.IndexOf(fourthId.ToString(), StringComparison.Ordinal)..], StringComparison.Ordinal);
            Assert.Null(preview.Companions.GetDirector(0));
            Assert.Null(preview.Companions.GetDirector(1));
            Assert.Null(preview.Companions.GetDirector(2));
            Assert.Equal(CutsceneRuntimeState.Invalid, preview.Companions.GetState(3));
        }
        finally
        {
            AssetCatalog.ClearInternal();
        }
    }

    [Fact]
    public void TheCompanionsOfACompanion_AreNoted()
    {
        var world = new World();
        var preview = new Preview(world);

        preview.Launch(Asset("Edited", Wait(1f)), _ => Asset("Actors", Wait(1f), ActorsId), Companion(ActorsId, 0f, ignored: 2));

        Assert.Contains("its own 2 companion(s) are not played", preview.Companions.Note, StringComparison.Ordinal);
    }

    [Fact]
    public void LaunchDue_AllocatesNothing_WhenNoCompanionStarts()
    {
        var world = new World();
        var preview = new Preview(world);
        preview.Launch(Asset("Edited", Wait(10f)), _ => Asset("Late", Wait(1f), ActorsId), Companion(ActorsId, 5f), Companion(SecondId, 6f));
        preview.Companions.LaunchDue(0.1);

        long before = AllocationWindow.Start();
        for (int index = 0; index < 100; index++)
        {
            preview.Companions.LaunchDue(index * 0.01);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.False(preview.Companions.IsLaunched(0));
    }
}
