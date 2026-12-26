using System;
using System.Collections.Generic;
using System.Globalization;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// The placement cut sample of the manual clock demo (<c>CASAENGINE_PLACEMENT_CUT_SAMPLE=1</c>): six actors on directors at
/// 15 steps per second, drawn on render clocks the demo advances itself. At step 10 each actor is placed by a gesture of no
/// duration and, all but one, plays a clip on the same step:
/// <list type="bullet">
/// <item>"partial" moves its root by 1.2 m and plays the idle clip shifted back by 0.45 of that move: its body would jump
/// by 0.55 of the move if its skeleton were cut with the root;</item>
/// <item>"compensated" moves its root by 1.2 m and plays the idle clip shifted back by 1.2 m on all its keys: its body stays where it was;</item>
/// <item>"uncompensated" makes the same move with the idle clip as it is: its body jumps by 1.2 m;</item>
/// <item>"turned" faces the ground centre at once with the idle clip;</item>
/// <item>"compensated, sync" is the first case on a clock of its own that captures skinned poses synchronously, with its own director;</item>
/// <item>"no change" makes the same move and plays no clip on that step: its idle clip goes on.</item>
/// </list>
/// The screen gives <c>Alpha</c>, the drawn step and, per actor, the mean distance of its drawn joints to where they were drawn
/// in the last frame before the placement, and the share of the jump of the root alone that cutting the skeleton with the
/// root would leave, computed by the demo on the logic pose of the step.
/// </summary>
public sealed partial class CutsceneManualClockDemo
{
    private const string PlacementCutVariable = "CASAENGINE_PLACEMENT_CUT_SAMPLE";
    private const string PlacementCutFreezeAlphaVariable = "CASAENGINE_PLACEMENT_CUT_FREEZE_ALPHA";
    private const string PlacementCutPauseVariable = "CASAENGINE_PLACEMENT_CUT_PAUSE_AT_PLACEMENT";
    private const int PlacementWaitSteps = 10;
    private const int PlacementHoldSteps = 20;
    private const string ShiftedIdleClip = "IdleShiftedBack";
    private const string PartlyShiftedIdleClip = "IdleShiftedPartlyBack";
    private const float PartialShare = 0.45f;
    private const string PlacedEvent = "placed";
    private const string CompensatedRole = "compensated";
    private const string UncompensatedRole = "uncompensated";
    private const string TurnedRole = "turned";
    private const string PartialRole = "partial";
    private const string NoChangeRole = "unchanged";
    private const float DefaultPlacementFreezeAlpha = 0.5f;
    private static readonly Vector3 PlacementOffset = new(0f, 0f, 1.2f);

    private readonly Dictionary<string, Entity> _placementRoles = [];
    private readonly Dictionary<string, Entity> _placementSyncRoles = [];
    private PlacementActor[] _placementActors;
    private CutsceneDirector _placementSyncDirector;
    private RenderInterpolationClock _placementSyncClock;
    private CutsceneAsset _placementAsset;
    private CutsceneAsset _placementSyncAsset;
    private bool _placementCut;
    private bool _placementPauseRequested;
    private bool _placementPauseAtPlacement;
    private bool _placementReferencePending;
    private bool _placementRatioPending;
    private float _placementFreezeAlpha = DefaultPlacementFreezeAlpha;
    private long _placedStep = -1;
    private long _placementCommittedStep;

    private sealed class PlacementActor
    {
        public PlacementActor(string label, Entity entity, SkinnedMeshComponent mesh, RenderInterpolationClock clock, Vector3 home)
        {
            Label = label;
            Entity = entity;
            Mesh = mesh;
            Clock = clock;
            Home = home;
        }

        public string Label { get; }

        public Entity Entity { get; }

        public SkinnedMeshComponent Mesh { get; }

        public RenderInterpolationClock Clock { get; }

        public Vector3 Home { get; }

        public Vector3[] LastDrawn { get; set; } = [];

        public Vector3[] Reference { get; set; } = [];

        public Vector3[] LastDrawnModel { get; set; } = [];

        public float Ratio { get; set; } = float.NaN;

        public bool HasReference { get; set; }

        public float Offset { get; set; }
    }

    private bool InitializePlacementCut(CasaEngineGame game)
    {
        if (Environment.GetEnvironmentVariable(PlacementCutVariable) != "1" || _world == null)
        {
            return false;
        }

        _placementCut = true;
        _placementFreezeAlpha = float.TryParse(Environment.GetEnvironmentVariable(PlacementCutFreezeAlphaVariable), NumberStyles.Float, CultureInfo.InvariantCulture, out float freezeAlpha)
            && freezeAlpha >= 0f && freezeAlpha < 1f ? freezeAlpha : DefaultPlacementFreezeAlpha;
        _placementPauseAtPlacement = Environment.GetEnvironmentVariable(PlacementCutPauseVariable) == "1";

        // A model of its own: the shifted clip is added to its clips, not to those of another demo.
        var riggedModel = game.AssetContentManager.LoadFromFile<RiggedModel>(@"SkinnedMesh\Soldier.glb");
        var clips = new List<AnimationClip>(riggedModel.AnimationClips);
        AnimationClip idle = null;
        for (int index = 0; index < clips.Count; index++)
        {
            if (string.Equals(clips[index].Name, IdleClip, StringComparison.Ordinal))
            {
                idle = clips[index];
            }
        }

        if (idle == null)
        {
            throw new InvalidOperationException($"The model has no clip named '{IdleClip}'.");
        }

        clips.Add(CreateShiftedClip(idle, ShiftedIdleClip, -PlacementOffset));
        clips.Add(CreateShiftedClip(idle, PartlyShiftedIdleClip, -PartialShare * PlacementOffset));
        riggedModel.OverrideRuntimeAnimationAssets(riggedModel.SkeletonDefinition, clips);
        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(riggedModel);

        _clock = _world.RuntimeSystems.CreateRenderInterpolationClock(1d / StepsPerSecond);
        _clock.AdvancesWithWorld = false;
        _placementSyncClock = _world.RuntimeSystems.CreateRenderInterpolationClock(1d / StepsPerSecond, captureSkinnedPosesSynchronously: true);
        _placementSyncClock.AdvancesWithWorld = false;

        var ground = CreateGround(game.GraphicsDevice);
        _world.AddEntity(ground);
        _placementActors =
        [
            CreatePlacementActor("compensated", skinnedMesh, _clock, new Vector3(-3.3f, 0f, -0.6f)),
            CreatePlacementActor("uncompensated", skinnedMesh, _clock, new Vector3(-1.1f, 0f, -0.6f)),
            CreatePlacementActor("turned", skinnedMesh, _clock, new Vector3(1.1f, 0f, -0.6f)),
            CreatePlacementActor("compensated, sync", skinnedMesh, _placementSyncClock, new Vector3(3.3f, 0f, -0.6f)),

            // A back row, between the actors of the front row.
            CreatePlacementActor("partial", skinnedMesh, _clock, new Vector3(-2.2f, 0f, -4.2f)),
            CreatePlacementActor("no change", skinnedMesh, _clock, new Vector3(2.2f, 0f, -4.2f)),
        ];

        _placementRoles[CompensatedRole] = _placementActors[0].Entity;
        _placementRoles[UncompensatedRole] = _placementActors[1].Entity;
        _placementRoles[TurnedRole] = _placementActors[2].Entity;
        _placementSyncRoles[CompensatedRole] = _placementActors[3].Entity;
        _placementRoles[PartialRole] = _placementActors[4].Entity;
        _placementRoles[NoChangeRole] = _placementActors[5].Entity;

        _director = _world.RuntimeSystems.CreateCutsceneDirector(StepsPerSecond);
        _director.RenderInterpolationClock = _clock;
        _director.EventRaised += OnPlacementEvent;
        _director.Ended += OnEnded;
        _placementSyncDirector = _world.RuntimeSystems.CreateCutsceneDirector(StepsPerSecond);
        _placementSyncDirector.RenderInterpolationClock = _placementSyncClock;

        string groundName = ground.Name;
        _placementAsset = new CutsceneAsset
        {
            Name = "PlacementCut",
            RootAction = new ParallelCutsceneActionData
            {
                Actions =
                {
                    CreatePlacementSequence(CompensatedRole, new MoveByCutsceneActionData { EntityName = CutsceneRoles.ToReference(CompensatedRole), Offset = PlacementOffset }, ShiftedIdleClip, raisesEvent: true),
                    CreatePlacementSequence(UncompensatedRole, new MoveByCutsceneActionData { EntityName = CutsceneRoles.ToReference(UncompensatedRole), Offset = PlacementOffset }, IdleClip, raisesEvent: false),
                    CreatePlacementSequence(TurnedRole, new FaceEntityCutsceneActionData { EntityName = CutsceneRoles.ToReference(TurnedRole), TowardName = groundName }, IdleClip, raisesEvent: false),
                    CreatePlacementSequence(PartialRole, new MoveByCutsceneActionData { EntityName = CutsceneRoles.ToReference(PartialRole), Offset = PlacementOffset }, PartlyShiftedIdleClip, raisesEvent: false),
                    CreatePlacementSequence(NoChangeRole, new MoveByCutsceneActionData { EntityName = CutsceneRoles.ToReference(NoChangeRole), Offset = PlacementOffset }, clip: null, raisesEvent: false),
                },
            },
        };
        _placementAsset.Roles.Add(CompensatedRole);
        _placementAsset.Roles.Add(UncompensatedRole);
        _placementAsset.Roles.Add(TurnedRole);
        _placementAsset.Roles.Add(PartialRole);
        _placementAsset.Roles.Add(NoChangeRole);
        _placementSyncAsset = new CutsceneAsset
        {
            Name = "PlacementCutSync",
            RootAction = CreatePlacementSequence(CompensatedRole, new MoveByCutsceneActionData { EntityName = CutsceneRoles.ToReference(CompensatedRole), Offset = PlacementOffset }, ShiftedIdleClip, raisesEvent: false),
        };
        _placementSyncAsset.Roles.Add(CompensatedRole);
        _autoPlayPending = true;
        return true;
    }

    private PlacementActor CreatePlacementActor(string label, SkinnedMesh skinnedMesh, RenderInterpolationClock clock, Vector3 home)
    {
        var mesh = new SkinnedMeshComponent { SkinnedMesh = skinnedMesh, CastShadows = true, ReceiveShadows = true };
        var entity = new Entity { Name = "PlacementCut " + label, RootComponent = mesh };
        _world!.AddEntity(entity);
        int jointCount = skinnedMesh.RiggedModel.SkeletonDefinition.Count;
        return new PlacementActor(label, entity, mesh, clock, home)
        {
            LastDrawn = new Vector3[jointCount],
            LastDrawnModel = new Vector3[jointCount],
            Reference = new Vector3[jointCount],
        };
    }

    // The idle clip, then at step 10 the placement of no duration and its clip on the same step (none when clip is null:
    // the idle clip goes on), then a hold.
    private static SequenceCutsceneActionData CreatePlacementSequence(string role, CutsceneActionData placement, string clip, bool raisesEvent)
    {
        string actor = CutsceneRoles.ToReference(role);
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.Add(new PlayClipCutsceneActionData { EntityName = actor, Clip = IdleClip, Loop = true, Wait = PlayClipWait.None });
        var placed = new AtCutsceneActionData { Seconds = PlacementWaitSteps / (float)StepsPerSecond };
        if (raisesEvent)
        {
            placed.Actions.Add(new EventCutsceneActionData { Name = PlacedEvent });
        }

        placed.Actions.Add(placement);
        if (clip != null)
        {
            placed.Actions.Add(new PlayClipCutsceneActionData { EntityName = actor, Clip = clip, Loop = true, Wait = PlayClipWait.None });
        }

        sequence.Actions.Add(placed);
        sequence.Actions.Add(new WaitCutsceneActionData { Seconds = PlacementHoldSteps / (float)StepsPerSecond });
        return sequence;
    }

    // The clip with the translation of its root joint moved by shift on all its keys, in the space of the model: played after
    // a placement of -shift, the body stays where it was. A root without a translation track gets one at its bind.
    private static AnimationClip CreateShiftedClip(AnimationClip source, string name, Vector3 shift)
    {
        SkeletonDefinition skeleton = source.Skeleton;
        int rootIndex = skeleton.RootIndex;
        var tracks = new List<JointAnimationTrack>();
        bool rootShifted = false;
        for (int jointIndex = 0; jointIndex < skeleton.Count; jointIndex++)
        {
            if (!source.TryGetJointTrack(jointIndex, out JointAnimationTrack track) || track == null)
            {
                continue;
            }

            if (jointIndex == rootIndex)
            {
                tracks.Add(new JointAnimationTrack(jointIndex, ShiftTranslation(track.TranslationTrack, skeleton.GetJoint(jointIndex), source.DurationSeconds, shift), track.RotationTrack, track.ScaleTrack));
                rootShifted = true;
            }
            else
            {
                tracks.Add(track);
            }
        }

        if (!rootShifted)
        {
            tracks.Add(new JointAnimationTrack(rootIndex, ShiftTranslation(null, skeleton.GetJoint(rootIndex), source.DurationSeconds, shift), null, null));
        }

        return new AnimationClip(name, skeleton, tracks, source.DurationSeconds, source.EventTrack, source.LoopPeriodSeconds);
    }

    private static Vector3AnimationTrack ShiftTranslation(Vector3AnimationTrack translation, SkeletonJointDefinition joint, float duration, Vector3 shift)
    {
        if (translation == null)
        {
            Vector3 bind = joint.LocalBindTransform.Translation + shift;
            return new Vector3AnimationTrack([new AnimationKeyframe<Vector3>(0f, bind), new AnimationKeyframe<Vector3>(duration, bind)]);
        }

        var keys = new AnimationKeyframe<Vector3>[translation.Keyframes.Count];
        for (int index = 0; index < keys.Length; index++)
        {
            AnimationKeyframe<Vector3> key = translation.Keyframes[index];
            keys[index] = new AnimationKeyframe<Vector3>(key.TimeSeconds, key.Value + shift);
        }

        return new Vector3AnimationTrack(keys, translation.InterpolationMode);
    }

    // The host's loop: both clocks advance by the time of the frame, the directors step, then each clock is committed after
    // the steps of its director, dated by the remainder of the accumulator.
    private void UpdatePlacementCut(GameTime gameTime)
    {
        if (_director == null || _clock == null || _placementSyncClock == null)
        {
            return;
        }

        if (_autoPlayPending && _placementActors?[0].Entity.World != null)
        {
            _autoPlayPending = false;
            PlayPlacementFromStart();
        }

        if (DemoInput.WasPressed(_game, "Cutscene.Restart"))
        {
            PlayPlacementFromStart();
        }

        if (DemoInput.WasPressed(_game, "Cutscene.Stop"))
        {
            _paused = !_paused;
            _accumulatedSeconds = 0d;
        }

        if (_paused)
        {
            if (DemoInput.WasPressed(_game, "Cutscene.Reset"))
            {
                // The drawing reaches the last step, then one step is committed on time.
                AdvancePlacementClocks((1f - _clock.Alpha) * _clock.IntervalSeconds);
                StepPlacementOnce();
                _placementPauseRequested = false;
                CommitPlacementClocks(0d);
            }

            HoldPlacementClocks();
            return;
        }

        AdvancePlacementClocks(gameTime.ElapsedGameTime.TotalSeconds);
        _accumulatedSeconds += gameTime.ElapsedGameTime.TotalSeconds;
        double stepSeconds = 1d / StepsPerSecond;
        bool stepped = false;
        while (_accumulatedSeconds >= stepSeconds)
        {
            _accumulatedSeconds -= stepSeconds;
            StepPlacementOnce();
            stepped = true;
            if (_placementPauseRequested)
            {
                // Held just after the commit of the placement, from alpha 0.
                _placementPauseRequested = false;
                _paused = true;
                _accumulatedSeconds = 0d;
                CommitPlacementClocks(0d);
                HoldPlacementClocks();
                return;
            }
        }

        if (stepped)
        {
            CommitPlacementClocks(_accumulatedSeconds);
        }
    }

    private void AdvancePlacementClocks(double seconds)
    {
        _clock?.Advance(seconds);
        _placementSyncClock?.Advance(seconds);
    }

    private void CommitPlacementClocks(double lateSeconds)
    {
        _clock?.Commit(lateSeconds);
        _placementSyncClock?.Commit(lateSeconds);
        _placementCommittedStep = _director?.PlayElapsedFrames ?? 0;
    }

    // Paused, the drawing stops between two steps, at the freeze alpha when it is not past it already.
    private void HoldPlacementClocks()
    {
        if (_clock == null)
        {
            return;
        }

        float alpha = _clock.Alpha;
        if (alpha < _placementFreezeAlpha)
        {
            AdvancePlacementClocks((_placementFreezeAlpha - alpha) * _clock.IntervalSeconds);
        }
    }

    private void StepPlacementOnce()
    {
        if (_restartCountdown >= 0 && --_restartCountdown < 0)
        {
            PlayPlacementFromStart();
            return;
        }

        _director?.Step();
        _placementSyncDirector?.Step();
        if (_placementRatioPending)
        {
            _placementRatioPending = false;
            for (int index = 0; index < _placementActors.Length; index++)
            {
                MeasurePlacementRatio(_placementActors[index]);
            }
        }
    }

    // After the logic of the step of the placement, before its drawing: the mean jump of the joints drawn in the last frame
    // when the root alone is placed, and when the skeleton is cut with it at the logic pose of the step; the ratio of the two.
    private static void MeasurePlacementRatio(PlacementActor actor)
    {
        SkeletonPoseModel pose = actor.Mesh.CurrentModelPose;
        if (pose == null)
        {
            actor.Ratio = float.NaN;
            return;
        }

        Matrix placed = actor.Mesh.WorldMatrixWithScale;
        float rootJump = 0f;
        float cutJump = 0f;
        int count = Math.Min(actor.LastDrawnModel.Length, pose.Count);
        for (int joint = 0; joint < count; joint++)
        {
            rootJump += Vector3.Distance(Vector3.Transform(actor.LastDrawnModel[joint], placed), actor.LastDrawn[joint]);
            cutJump += Vector3.Distance(Vector3.Transform(pose.GetTransform(joint).Translation, placed), actor.LastDrawn[joint]);
        }

        actor.Ratio = rootJump > 0f ? cutJump / rootJump : float.NaN;
    }

    private void PlayPlacementFromStart()
    {
        if (_director == null || _placementSyncDirector == null || _placementActors == null || _placementAsset == null || _placementSyncAsset == null)
        {
            return;
        }

        _restartCountdown = -1;
        _placedStep = -1;
        _director.Stop();
        _placementSyncDirector.Stop();
        for (int index = 0; index < _placementActors.Length; index++)
        {
            PlacementActor actor = _placementActors[index];
            actor.Mesh.LocalPosition = actor.Home;
            actor.Mesh.LocalOrientation = Quaternion.Identity;
            actor.HasReference = false;
            actor.Offset = 0f;
            actor.Ratio = float.NaN;
            actor.Mesh.ResetInterpolation();
        }

        _director.Play(_placementAsset, _placementRoles);
        _placementSyncDirector.Play(_placementSyncAsset, _placementSyncRoles);
    }

    private void OnPlacementEvent(in CutsceneEventNotification notification)
    {
        if (!string.Equals(notification.Name, PlacedEvent, StringComparison.Ordinal))
        {
            return;
        }

        // The step of the placement: what was drawn in the last frame is the reference of the body.
        _placedStep = notification.ElapsedFrames;
        _placementReferencePending = true;
        _placementRatioPending = true;
        if (_placementPauseAtPlacement)
        {
            _placementPauseAtPlacement = false;
            _placementPauseRequested = true;
        }

        Logs.WriteInfo($"[PlacementCut] placement at step {_placedStep}");
    }

    private void DrawPlacementCut(CasaEngineGame game)
    {
        var spriteBatch = game.Renderer2DComponent?.SpriteBatch;
        if (spriteBatch == null || _placementActors == null || _clock == null)
        {
            return;
        }

        if (_placementReferencePending)
        {
            _placementReferencePending = false;
            for (int index = 0; index < _placementActors.Length; index++)
            {
                PlacementActor actor = _placementActors[index];
                Array.Copy(actor.LastDrawn, actor.Reference, actor.LastDrawn.Length);
                actor.HasReference = true;
            }
        }

        for (int index = 0; index < _placementActors.Length; index++)
        {
            MeasurePlacementActor(_placementActors[index]);
        }

        float alpha = _clock.Alpha;
        float drawnStep = _clock.CommitCount == 0 || alpha >= 1f ? _placementCommittedStep : _placementCommittedStep - 1 + alpha;
        _traceText.Clear();
        _traceText.Append("=== Placement cut, ").Append(StepsPerSecond).Append(" steps per second | Alpha ")
            .Append(alpha.ToString("0.000", CultureInfo.InvariantCulture)).Append(_paused ? " (held)" : string.Empty)
            .Append(" | drawn step ").Append(drawnStep.ToString("0.00", CultureInfo.InvariantCulture))
            .Append(" | placement at step ").Append(_placedStep >= 0 ? _placedStep.ToString(CultureInfo.InvariantCulture) : "-").AppendLine(" ===");
        _traceText.AppendLine("Mean distance of the drawn joints to the last frame before the placement, front row then back row, left to right, and the");
        _traceText.AppendLine("share of the jump of the root alone that a cut of the skeleton would leave (logic pose of the step):");
        for (int index = 0; index < _placementActors.Length; index++)
        {
            PlacementActor actor = _placementActors[index];
            _traceText.Append("  ").Append(actor.Label).Append(": ")
                .Append(actor.HasReference ? actor.Offset.ToString("0.000", CultureInfo.InvariantCulture) + " m" : "-")
                .Append(" | ratio ").Append(float.IsNaN(actor.Ratio) ? "-" : actor.Ratio.ToString("0.00", CultureInfo.InvariantCulture)).AppendLine();
        }

        _traceText.AppendLine("S hold or resume | R one step while held | Space replay");
        var font = game.FontSystem.GetFont(14);
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
        font.DrawText(spriteBatch, _traceText.ToString(), new Vector2(10f, 10f), Color.White);
        spriteBatch.End();
    }

    // The drawn joints of the actor in the world, read inside the render scope of its clock.
    private static void MeasurePlacementActor(PlacementActor actor)
    {
        actor.Clock.OpenRenderScope();
        try
        {
            Matrix world = actor.Mesh.WorldMatrixWithScale;
            float sum = 0f;
            int count = 0;
            for (int joint = 0; joint < actor.LastDrawn.Length; joint++)
            {
                if (!actor.Mesh.TryGetDrawnJoint(joint, out Matrix transform))
                {
                    continue;
                }

                actor.LastDrawnModel[joint] = transform.Translation;
                actor.LastDrawn[joint] = Vector3.Transform(transform.Translation, world);
                sum += Vector3.Distance(actor.LastDrawn[joint], actor.Reference[joint]);
                count++;
            }

            actor.Offset = count > 0 ? sum / count : 0f;
        }
        finally
        {
            actor.Clock.CloseRenderScope();
        }
    }

    private void CleanPlacementCut()
    {
        if (!_placementCut)
        {
            return;
        }

        if (_director != null)
        {
            _director.EventRaised -= OnPlacementEvent;
        }

        if (_placementSyncDirector != null)
        {
            _world?.RuntimeSystems.ReleaseCutsceneDirector(_placementSyncDirector);
        }

        if (_placementSyncClock != null)
        {
            _world?.RuntimeSystems.ReleaseRenderInterpolationClock(_placementSyncClock);
        }

        _placementSyncDirector = null;
        _placementSyncClock = null;
        _placementActors = null;
        _placementAsset = null;
        _placementSyncAsset = null;
        _placementRoles.Clear();
        _placementSyncRoles.Clear();
        _placementCut = false;
        _placementPauseRequested = false;
        _placementReferencePending = false;
        _placementRatioPending = false;
        _placedStep = -1;
    }
}
