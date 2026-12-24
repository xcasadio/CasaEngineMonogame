using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// Several full-view veils at once (ADR-0434): one effect with three <c>screen_veil</c> elements. A blue one holds a night over
/// the scene, an additive one flashes three times over it, both under the interface, then a red one covers the interface too.
/// The flashes and the hold are keys of the opacity tracks, not code.
/// <para/>
/// A director on a clock the game advances plays the effect. <c>CASAENGINE_SCREEN_VEILS_DEMO_TIME</c> (seconds) freezes it at
/// that time, for a capture.
/// </summary>
public sealed class ScreenVeilsDemo : Demo
{
    private const int StepsPerSecond = 60;
    private const double RestartDelaySeconds = 1d;
    private const string TimeVariable = "CASAENGINE_SCREEN_VEILS_DEMO_TIME";

    private readonly StringBuilder _hudText = new(256);
    private CasaEngineGame _game;
    private World _world;
    private CutsceneDirector _director;
    private VisualEffectAsset _effect;
    private int _effectId;
    private long _steps;
    private double _accumulatedSeconds;
    private double _restartSeconds = -1d;
    private double? _frozenSeconds;
    private bool _autoPlayPending;

    public override string Title => "Screen veils";

    public override string Description =>
        "One effect with three screen veils: a night held over the scene, three additive flashes over it, both under the " +
        "interface, then a red veil that covers the interface too.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("restart the effect", "Cutscene.Restart"),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "From 0 to 1 s the night comes, and it is held until 5 s: one opacity track with four keys.",
        "At 2, 2.3 and 2.6 s an additive veil flashes over the night, which does not move: two veils are drawn at once.",
        "The panel keeps its colours during both: these veils are under the interface.",
        "At 3.5 s a red veil is above the interface: the panel turns red with the scene.",
        "At 6 s the effect ends and its veils go away with it: nothing has to be cleared.",
    };

    public override string DocumentationPath => "docs/engine/screen-effects.md";

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        _world = game.GameManager.CurrentWorld;
        _frozenSeconds = ReadFrozenSeconds();
        AddScene(game);

        _director = _world.RuntimeSystems.CreateCutsceneDirector(StepsPerSecond, sampleClipAnchorPoses: false);
        _effect = CreateEffect();
        _autoPlayPending = true;
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        DemoCameraFraming.Frame(camera, new Vector3(0f, 3.2f, 8.5f), new Vector3(0f, 1.1f, 0f));

        // The interface runtime of the view exists at this point of the lifecycle.
        _game.GameManager.ViewManager.GetActiveUIView()?.PushScreen(new ScreenVeilsHudScreen());
    }

    public override void Update(GameTime gameTime)
    {
        if (_director == null)
        {
            return;
        }

        // The world is started after Initialize: until then it has no game, hence no screen effect service for the veils.
        if (_autoPlayPending && _world.Game != null)
        {
            _autoPlayPending = false;
            PlayFromStart();
            if (_frozenSeconds is double frozen)
            {
                long steps = (long)Math.Round(frozen * StepsPerSecond);
                for (long step = 0; step < steps; step++)
                {
                    StepOnce();
                }
            }
        }

        if (DemoInput.WasPressed(_game, "Cutscene.Restart"))
        {
            PlayFromStart();
        }

        if (_autoPlayPending || _frozenSeconds.HasValue)
        {
            return;
        }

        double elapsed = gameTime.ElapsedGameTime.TotalSeconds;
        if (!_director.IsEffectPlaying(_effectId))
        {
            _restartSeconds = _restartSeconds < 0d ? RestartDelaySeconds : _restartSeconds - elapsed;
            if (_restartSeconds <= 0d)
            {
                PlayFromStart();
            }

            return;
        }

        // The game's own clock: whole steps, the remainder kept for the next frame.
        _accumulatedSeconds += elapsed;
        const double stepSeconds = 1d / StepsPerSecond;
        while (_accumulatedSeconds >= stepSeconds)
        {
            _accumulatedSeconds -= stepSeconds;
            StepOnce();
        }
    }

    public override void PostDraw(CasaEngineGame game, GameTime gameTime)
    {
        SpriteBatch spriteBatch = game.Renderer2DComponent?.SpriteBatch;
        if (spriteBatch == null || _director == null)
        {
            return;
        }

        _hudText.Clear();
        _hudText.Append("effect time ").Append((_steps / (double)StepsPerSecond).ToString("0.000", CultureInfo.InvariantCulture)).Append(" s")
            .AppendLine(_frozenSeconds.HasValue ? " (frozen)" : string.Empty);
        foreach (ScreenVeil veil in game.ScreenEffectComponent.Service.Veils)
        {
            _hudText.Append("veil  ").Append(veil.Blend).Append("  opacity ").Append(veil.Opacity.ToString("0.00", CultureInfo.InvariantCulture))
                .AppendLine(veil.Layer == ScreenEffectLayer.AboveUI ? "  above the interface" : "  under the interface");
        }

        var font = game.FontSystem.GetFont(14);
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
        font.DrawText(spriteBatch, _hudText.ToString(), new Vector2(10f, 10f), Color.White);
        spriteBatch.End();
    }

    public override void Clean()
    {
        // The world is cleared before Clean: the director stays registered and is released here.
        if (_director != null)
        {
            _director.StopEffects();
            _world?.RuntimeSystems.ReleaseCutsceneDirector(_director);
        }

        _director = null;
        _effect = null;
        _effectId = 0;
        _steps = 0;
        _accumulatedSeconds = 0d;
        _restartSeconds = -1d;
        _frozenSeconds = null;
        _autoPlayPending = false;
        _world = null;
        _game = null;
    }

    private static VisualEffectAsset CreateEffect()
    {
        var effect = new VisualEffectAsset { Name = "ScreenVeils", DurationSeconds = 6d };

        var night = new VisualEffectScreenVeilElement { Name = "Night" };
        AddTracks(night, new Vector3(0.04f, 0.05f, 0.2f), (0d, 0f), (1d, 0.65f), (5d, 0.65f), (6d, 0f));
        effect.Elements.Add(night);

        // Its order puts it over the night whatever the order of the elements; both are under the interface.
        var flashes = new VisualEffectScreenVeilElement
        {
            Name = "Flashes",
            StartSeconds = 2d,
            EndSeconds = 3d,
            Blend = SpriteBlendMode.Additive,
            SortOrder = ScreenLayerOrder.Veil + 10,
        };
        AddTracks(flashes, new Vector3(0.6f, 0.65f, 0.8f), (2d, 1f), (2.25d, 0f), (2.3d, 1f), (2.55d, 0f), (2.6d, 1f), (3d, 0f));
        effect.Elements.Add(flashes);

        var alarm = new VisualEffectScreenVeilElement { Name = "Alarm", StartSeconds = 3.5d, EndSeconds = 4.5d, Layer = ScreenEffectLayer.AboveUI };
        AddTracks(alarm, new Vector3(0.8f, 0.05f, 0.02f), (3.5d, 0f), (3.8d, 0.55f), (4.1d, 0.55f), (4.5d, 0f));
        effect.Elements.Add(alarm);
        return effect;
    }

    private static void AddTracks(VisualEffectScreenVeilElement veil, Vector3 color, params (double Time, float Opacity)[] keys)
    {
        var colorTrack = new EffectTrack(EffectTrackKind.Color, EffectTrackInterpolation.Step);
        colorTrack.AddVectorKey(keys[0].Time, color);
        var opacityTrack = new EffectTrack(EffectTrackKind.Number, EffectTrackInterpolation.Linear);
        foreach ((double time, float opacity) in keys)
        {
            opacityTrack.AddNumberKey(time, opacity);
        }

        veil.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Color, colorTrack));
        veil.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Opacity, opacityTrack));
    }

    private void PlayFromStart()
    {
        _restartSeconds = -1d;
        _accumulatedSeconds = 0d;
        _steps = 0;
        _director.StopEffects();
        _effectId = _director.PlayEffect(_effect);
        if (_effectId <= 0)
        {
            throw new InvalidOperationException($"Cannot play {_effect.Name}: {_director.LastEffectFailure}");
        }
    }

    private void StepOnce()
    {
        _director.Step();
        _steps++;
    }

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

        Logs.WriteWarning($"[ScreenVeilsDemo] {TimeVariable} '{text}' is not a number of seconds; the effect runs.");
        return null;
    }

    private void AddScene(CasaEngineGame game)
    {
        GraphicsDevice device = game.GraphicsDevice;
        var checks = game.AssetContentManager.LoadFromFile<Texture2D>("checkboard.png");
        _world.AddEntity(CreateBox(device, "Ground", new Vector3(16f, 0.1f, 12f), new Vector3(0f, -0.05f, 0f), new LitDiffuseMaterial { BasColor = checks }));
        _world.AddEntity(CreateBox(device, "Pillar", new Vector3(0.8f, 3f, 0.8f), new Vector3(3f, 1.5f, -1f), new LitDiffuseMaterial { DiffuseColor = new Color(200, 170, 120) }));

        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(game.AssetContentManager.LoadFromFile<RiggedModel>(@"SkinnedMesh\Soldier.glb"));
        _world.AddEntity(new Entity
        {
            Name = "Character",
            RootComponent = new SkinnedMeshComponent { SkinnedMesh = skinnedMesh, Position = new Vector3(0f, 0f, 1.5f), Orientation = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.Pi) },
        });
    }

    private static Entity CreateBox(GraphicsDevice device, string name, Vector3 size, Vector3 position, LitDiffuseMaterial material)
    {
        var component = new StaticModelComponent { StaticModel = StaticModel.CreateFromPrimitive(new BoxPrimitive(size.X, size.Y, size.Z)), Position = position };
        component.StaticModel.Meshes[0].Initialize(device);
        component.StaticModel.Meshes[0].Material = material;
        return new Entity { Name = name, RootComponent = component };
    }
}
