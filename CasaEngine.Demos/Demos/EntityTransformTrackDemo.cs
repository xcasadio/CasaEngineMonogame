using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// The transform of an entity animated by a cutscene from keyed tracks (ADR-0437). One asset with the role <c>actor</c> plays on two
/// characters of different sizes, turned differently, each on its own director: the tracks are relative to the pose each character
/// has when an action starts.
/// <para/>
/// A somersault moves and turns the character, its rise slowing down and its fall speeding up with a curve per key; a squash scales
/// each axis and gives the start pose back; a lunge goes forward and comes back as a cut. <c>CASAENGINE_ENTITY_TRANSFORM_TRACK_DEMO_TIME</c>
/// (seconds) freezes the cutscene at that time, for a capture.
/// </summary>
public sealed class EntityTransformTrackDemo : Demo
{
    private const int StepsPerSecond = 60;
    private const double RestartDelaySeconds = 1d;
    private const string ActorRole = "actor";
    private const string HeightParameter = "height";
    private const string TimeVariable = "CASAENGINE_ENTITY_TRANSFORM_TRACK_DEMO_TIME";

    private readonly StringBuilder _hudText = new(256);
    private readonly List<Lane> _lanes = [];
    private CasaEngineGame _game;
    private World _world;
    private CutsceneAsset _asset;
    private double _accumulatedSeconds;
    private double _restartSeconds = -1d;
    private double? _frozenSeconds;
    private bool _autoPlayPending;

    public override string Title => "Entity transform track";

    public override string Description =>
        "A cutscene animates the position, the rotation and the scale of two characters of different sizes from the same keyed tracks.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("restart the cutscene", "Cutscene.Restart"),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "One asset drives both characters: its values are relative to the pose each one has when an action starts.",
        "The somersault is three keys: the first segment slows down, the second one speeds up. The big character jumps higher, by a play parameter.",
        "The squash scales each axis and ends on the exact size of the start.",
        "The lunge goes in the direction each character faces, holds, then the start pose comes back at once.",
    };

    public override string DocumentationPath => "docs/engine/cutscene_commandes_sequentielles_async_coroutine.md";

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        _world = game.GameManager.CurrentWorld;
        _frozenSeconds = ReadFrozenSeconds();

        var checks = game.AssetContentManager.LoadFromFile<Texture2D>("checkboard.png");
        var ground = new StaticModelComponent { StaticModel = StaticModel.CreateFromPrimitive(new BoxPrimitive(14f, 0.1f, 8f)), Position = new Vector3(0f, -0.05f, 0f) };
        ground.StaticModel.Meshes[0].Initialize(game.GraphicsDevice);
        ground.StaticModel.Meshes[0].Material = new LitDiffuseMaterial { BasColor = checks };
        _world.AddEntity(new Entity { Name = "Ground", RootComponent = ground });

        // The model faces -Z: the small character looks at the camera, the big one to the right.
        AddLane(game, "Small", new Vector3(-2.2f, 0f, 0f), MathHelper.Pi, 1f, 2.2f);
        AddLane(game, "Big", new Vector3(1.4f, 0f, -0.5f), -MathHelper.PiOver2, 1.4f, 3f);

        _asset = CreateAsset();
        _autoPlayPending = true;
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        DemoCameraFraming.Frame(camera, new Vector3(0f, 2.8f, 9.5f), new Vector3(0f, 1.7f, 0f));
    }

    public override void Update(GameTime gameTime)
    {
        if (_lanes.Count == 0)
        {
            return;
        }

        if (_autoPlayPending && _lanes[0].Actor.World != null)
        {
            _autoPlayPending = false;
            PlayFromStart();
            if (_frozenSeconds is double frozen)
            {
                Step((long)Math.Round(frozen * StepsPerSecond));
            }
        }

        if (DemoInput.WasPressed(_game, "Cutscene.Restart"))
        {
            PlayFromStart();
        }

        if (_frozenSeconds.HasValue)
        {
            return;
        }

        double elapsed = gameTime.ElapsedGameTime.TotalSeconds;
        if (_restartSeconds >= 0d)
        {
            _restartSeconds -= elapsed;
            if (_restartSeconds < 0d)
            {
                PlayFromStart();
            }

            return;
        }

        // The game's own clock: whole steps, the remainder kept for the next frame.
        _accumulatedSeconds += elapsed;
        long steps = (long)(_accumulatedSeconds * StepsPerSecond);
        _accumulatedSeconds -= steps / (double)StepsPerSecond;
        Step(steps);
    }

    public override void PostDraw(CasaEngineGame game, GameTime gameTime)
    {
        SpriteBatch spriteBatch = game.Renderer2DComponent?.SpriteBatch;
        if (spriteBatch == null || _lanes.Count == 0)
        {
            return;
        }

        _hudText.Clear();
        _hudText.Append("cutscene time ").Append(_lanes[0].Director.PlayElapsedSeconds.ToString("0.000", CultureInfo.InvariantCulture)).Append(" s")
            .AppendLine(_frozenSeconds.HasValue ? " (frozen)" : string.Empty);
        foreach (Lane lane in _lanes)
        {
            SceneComponent root = lane.Actor.RootComponent;
            _hudText.Append(lane.Actor.Name).Append("  position ").Append(Format(root.LocalPosition)).Append("  scale ").AppendLine(Format(root.LocalScale));
        }

        var font = game.FontSystem.GetFont(14);
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
        font.DrawText(spriteBatch, _hudText.ToString(), new Vector2(10f, 10f), Color.White);
        spriteBatch.End();
    }

    public override void Clean()
    {
        // The world is cleared before Clean: the directors stay registered and are released here.
        foreach (Lane lane in _lanes)
        {
            lane.Director.Stop();
            _world?.RuntimeSystems.ReleaseCutsceneDirector(lane.Director);
        }

        _lanes.Clear();
        _asset = null;
        _world = null;
        _game = null;
        _accumulatedSeconds = 0d;
        _restartSeconds = -1d;
        _frozenSeconds = null;
        _autoPlayPending = false;
    }

    private static CutsceneAsset CreateAsset()
    {
        // Up while slowing down, then down while speeding up: the curve of a key is that of the segment it opens. The height is one
        // metre, multiplied by a play parameter.
        AnimateTransformCutsceneActionData somersault = Animate(AnimateTransformEnd.Keep);
        EffectTrack jump = AddTrack(somersault, VisualEffectProperty.Position);
        jump.ScaleByParameter = HeightParameter;
        jump.AddKey(0d, Vector4.Zero, EffectTrackInterpolation.Decelerate);
        jump.AddKey(0.5d, new Vector4(0f, 1f, 0f, 0f), EffectTrackInterpolation.Accelerate);
        jump.AddKey(1d, Vector4.Zero);
        EffectTrack turn = AddTrack(somersault, VisualEffectProperty.Rotation);
        turn.AddVectorKey(0d, Vector3.Zero);
        turn.AddVectorKey(1d, new Vector3(-360f, 0f, 0f));

        AnimateTransformCutsceneActionData squash = Animate(AnimateTransformEnd.Keep);
        EffectTrack size = AddTrack(squash, VisualEffectProperty.Scale, EffectTrackInterpolation.Ease);
        size.AddVectorKey(0d, Vector3.One);
        size.AddVectorKey(0.2d, new Vector3(1.4f, 0.6f, 1.4f));
        size.AddVectorKey(0.5d, new Vector3(0.8f, 1.25f, 0.8f));
        size.AddVectorKey(0.8d, Vector3.One);

        // Forward is -Z in the axes of the character. The last key holds the lunge, then the start pose comes back as a cut.
        AnimateTransformCutsceneActionData lunge = Animate(AnimateTransformEnd.Restore);
        EffectTrack forward = AddTrack(lunge, VisualEffectProperty.Position);
        forward.AddKey(0d, Vector4.Zero, EffectTrackInterpolation.Decelerate);
        forward.AddKey(0.4d, new Vector4(0f, 0f, -1.5f, 0f));
        forward.AddKey(1d, new Vector4(0f, 0f, -1.5f, 0f));

        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.AddRange(
        [
            new AtCutsceneActionData
            {
                Seconds = 0.5f,
                Actions =
                {
                    somersault,
                    squash,
                },
            },
            new AtCutsceneActionData
            {
                Seconds = 0.4f,
                Actions =
                {
                    lunge,
                },
            },
            new WaitCutsceneActionData { Seconds = 0.8f },
        ]);
        var asset = new CutsceneAsset { Name = "EntityTransformTrack", RootAction = sequence };
        asset.Roles.Add(ActorRole);
        return asset;
    }

    private static AnimateTransformCutsceneActionData Animate(AnimateTransformEnd atEnd)
        => new() { EntityName = CutsceneRoles.ToReference(ActorRole), AtEnd = atEnd };

    private static EffectTrack AddTrack(AnimateTransformCutsceneActionData action, VisualEffectProperty property, EffectTrackInterpolation interpolation = EffectTrackInterpolation.Linear)
    {
        var track = new EffectTrack(EffectTrackKind.Vector3, interpolation);
        action.Tracks.Add(new VisualEffectPropertyTrack(property, track));
        return track;
    }

    private void AddLane(CasaEngineGame game, string name, Vector3 position, float yaw, float scale, float height)
    {
        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(game.AssetContentManager.LoadFromFile<RiggedModel>(@"SkinnedMesh\Soldier.glb"));
        var root = new SkinnedMeshComponent
        {
            SkinnedMesh = skinnedMesh,
            Position = position,
            Orientation = Quaternion.CreateFromAxisAngle(Vector3.Up, yaw),
            LocalScale = new Vector3(scale),
        };
        var actor = new Entity { Name = name, RootComponent = root };
        _world.AddEntity(actor);

        CutsceneDirector director = _world.RuntimeSystems.CreateCutsceneDirector(StepsPerSecond, sampleClipAnchorPoses: false);
        _lanes.Add(new Lane(
            actor,
            director,
            new Dictionary<string, Entity> { [ActorRole] = actor },
            new Dictionary<string, float> { [HeightParameter] = height }));
    }

    private void PlayFromStart()
    {
        _restartSeconds = -1d;
        _accumulatedSeconds = 0d;
        foreach (Lane lane in _lanes)
        {
            lane.Director.Stop();
            lane.Director.Play(_asset, lane.Roles, lane.Parameters);
        }
    }

    // Both directors play the same asset at the same rate, so they end on the same step.
    private void Step(long steps)
    {
        for (long step = 0; step < steps && _lanes[0].Director.IsPlaying; step++)
        {
            foreach (Lane lane in _lanes)
            {
                lane.Director.Step();
            }

            if (!_lanes[0].Director.IsPlaying)
            {
                _restartSeconds = RestartDelaySeconds;
            }
        }
    }

    private static string Format(Vector3 value)
        => string.Create(CultureInfo.InvariantCulture, $"({value.X:0.00}, {value.Y:0.00}, {value.Z:0.00})");

    private static double? ReadFrozenSeconds()
    {
        string text = Environment.GetEnvironmentVariable(TimeVariable);
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds) && double.IsFinite(seconds) && seconds >= 0d)
        {
            return seconds;
        }

        Logs.WriteWarning($"[EntityTransformTrackDemo] {TimeVariable} '{text}' is not a number of seconds; the cutscene runs.");
        return null;
    }

    private sealed record Lane(Entity Actor, CutsceneDirector Director, Dictionary<string, Entity> Roles, Dictionary<string, float> Parameters);
}
