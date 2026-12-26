using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.RenderGroups;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// The scenery tinted as a whole (ADR-0436). A root entity carries a <see cref="RenderGroupComponent"/> that names the group
/// "scenery": its children, a textured ground, lit, PBR and unlit shapes and a character of the background, take the tint of
/// the group. A lamp among them has a marker without a name, which takes it out of the group. The character in front is not
/// under the root.
/// <para/>
/// A cutscene darkens the group, changes its colour alone, then gives a new amount in the middle of a ramp: nothing jumps. When
/// it ends the tint leaves the group. <c>CASAENGINE_RENDER_GROUP_TINT_DEMO_TIME</c> (seconds) freezes the cutscene at that
/// time, for a capture.
/// </summary>
public sealed class RenderGroupTintDemo : Demo
{
    private const int StepsPerSecond = 60;
    private const double RestartDelaySeconds = 1d;
    private const string SceneryGroup = "scenery";
    private const string TimeVariable = "CASAENGINE_RENDER_GROUP_TINT_DEMO_TIME";

    private static readonly Vector3 Night = new(0.02f, 0.03f, 0.12f);
    private static readonly Vector3 Ember = new(0.5f, 0.08f, 0.02f);

    private readonly StringBuilder _hudText = new(256);
    private CasaEngineGame _game;
    private World _world;
    private CutsceneDirector _director;
    private CutsceneAsset _asset;
    private Entity _scenery;
    private double _accumulatedSeconds;
    private double _restartSeconds = -1d;
    private double? _frozenSeconds;
    private bool _autoPlayPending;

    public override string Title => "Render group tint";

    public override string Description =>
        "A cutscene tints the whole scenery, one render group named on its root entity, while the character in front and a lamp " +
        "taken out of the group keep their colours.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("restart the cutscene", "Cutscene.Restart"),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "One Render Group component, on the root of the scenery, is enough: the entities under it are in the group.",
        "The ground, the lit, PBR and unlit shapes and the character behind darken together; the texture stays visible until the amount is 1.",
        "The lamp has a marker without a name: it stays out of the group.",
        "Added light (specular highlights, emission, reflections) is not tinted: the sphere keeps a highlight, coloured as far as it is metallic.",
        "From 4.5 s a first ramp darkens the group, and a second one takes over in the middle of it without a jump.",
    };

    public override string DocumentationPath => "docs/engine/render-groups.md";

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        _world = game.GameManager.CurrentWorld;
        _frozenSeconds = ReadFrozenSeconds();

        AddScenery(game);
        _world.AddEntity(CreateCharacter(game, "Hero", new Vector3(0f, 0f, 2f)));

        _director = _world.RuntimeSystems.CreateCutsceneDirector(StepsPerSecond, sampleClipAnchorPoses: false);
        _director.Ended += OnEnded;
        _asset = CreateAsset();
        _autoPlayPending = true;
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        DemoCameraFraming.Frame(camera, new Vector3(0f, 3.2f, 8.5f), new Vector3(0f, 1.1f, 0f));
    }

    public override void Update(GameTime gameTime)
    {
        if (_director == null)
        {
            return;
        }

        if (_autoPlayPending && _scenery?.World != null)
        {
            _autoPlayPending = false;
            PlayFromStart();
            if (_frozenSeconds is double frozen)
            {
                long steps = (long)Math.Round(frozen * StepsPerSecond);
                for (long step = 0; step < steps && _director.IsPlaying; step++)
                {
                    _director.Step();
                }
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
        const double stepSeconds = 1d / StepsPerSecond;
        while (_accumulatedSeconds >= stepSeconds)
        {
            _accumulatedSeconds -= stepSeconds;
            _director.Step();
        }
    }

    public override void PostDraw(CasaEngineGame game, GameTime gameTime)
    {
        SpriteBatch spriteBatch = game.Renderer2DComponent?.SpriteBatch;
        if (spriteBatch == null || _director == null)
        {
            return;
        }

        RenderGroupTint tint = _world.RuntimeSystems.RenderGroups.GetTint(SceneryGroup);
        _hudText.Clear();
        _hudText.Append("cutscene time ").Append(_director.PlayElapsedSeconds.ToString("0.000", CultureInfo.InvariantCulture)).Append(" s")
            .AppendLine(_frozenSeconds.HasValue ? " (frozen)" : string.Empty);
        _hudText.Append("group \"").Append(SceneryGroup).Append("\"  amount ").Append(tint.Amount.ToString("0.000", CultureInfo.InvariantCulture))
            .Append("  colour (").Append(tint.Color.X.ToString("0.00", CultureInfo.InvariantCulture)).Append(", ")
            .Append(tint.Color.Y.ToString("0.00", CultureInfo.InvariantCulture)).Append(", ")
            .Append(tint.Color.Z.ToString("0.00", CultureInfo.InvariantCulture)).Append(')');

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
            _director.Ended -= OnEnded;
            _director.Stop();
            _world?.RuntimeSystems.ReleaseCutsceneDirector(_director);
        }

        _director = null;
        _asset = null;
        _scenery = null;
        _world = null;
        _game = null;
        _accumulatedSeconds = 0d;
        _restartSeconds = -1d;
        _frozenSeconds = null;
        _autoPlayPending = false;
    }

    private static CutsceneAsset CreateAsset()
        => new()
        {
            Name = "RenderGroupTint",
            RootAction = Sequence(
                new AtCutsceneActionData
                {
                    Seconds = 1f,
                    Actions =
                    {
                        Tint(Night, 0.85f, 1f),
                    },
                },
                new AtCutsceneActionData
                {
                    Seconds = 1f,
                    Actions =
                    {
                        Tint(Ember, null, 1f),
                    },
                },
                new AtCutsceneActionData
                {
                    Seconds = 0.5f,
                    Actions =
                    {
                        new ParallelCutsceneActionData
                        {
                            Actions =
                            {
                                Tint(null, 1f, 1f),
                                // A new target in the middle of the ramp of the other branch: it starts from the amount reached.
                                Sequence(new AtCutsceneActionData { Seconds = 0.5f, Actions = { Tint(null, 0f, 1f) } }),
                            },
                        },
                    },
                },
                new WaitCutsceneActionData { Seconds = 1f }),
        };

    private static SequenceCutsceneActionData Sequence(params CutsceneActionData[] actions)
    {
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.AddRange(actions);
        return sequence;
    }

    private static TintGroupCutsceneActionData Tint(Vector3? color, float? amount, float seconds)
        => new() { Group = SceneryGroup, Color = color, Amount = amount, Seconds = seconds, Interpolation = CutsceneRampInterpolation.Ease };

    private void PlayFromStart()
    {
        if (_director == null || _asset == null)
        {
            return;
        }

        _restartSeconds = -1d;
        _accumulatedSeconds = 0d;
        _director.Stop();
        _director.Play(_asset);
    }

    private void OnEnded(object sender, CutsceneEndedEventArgs args)
    {
        if (args.State == CutsceneRuntimeState.Completed)
        {
            _restartSeconds = RestartDelaySeconds;
        }
        else if (args.State != CutsceneRuntimeState.Stopped)
        {
            Logs.WriteWarning($"[RenderGroupTintDemo] the cutscene ended as {args.State}.");
        }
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

        Logs.WriteWarning($"[RenderGroupTintDemo] {TimeVariable} '{text}' is not a number of seconds; the cutscene runs.");
        return null;
    }

    private void AddScenery(CasaEngineGame game)
    {
        GraphicsDevice device = game.GraphicsDevice;
        var checks = game.AssetContentManager.LoadFromFile<Texture2D>("checkboard.png");
        _scenery = new Entity { Name = "Scenery", RootComponent = new TransformComponent() };
        _scenery.AddComponent(new RenderGroupComponent { Group = SceneryGroup });

        _scenery.AddChild(CreateShape(device, "Ground", new BoxPrimitive(16f, 0.1f, 12f), new Vector3(0f, -0.05f, 0f), new LitDiffuseMaterial { BasColor = checks }));
        _scenery.AddChild(CreateShape(device, "LitPillar", new BoxPrimitive(0.8f, 3f, 0.8f), new Vector3(-3.6f, 1.5f, -1f), new LitDiffuseMaterial { DiffuseColor = new Color(200, 170, 120) }));
        _scenery.AddChild(CreateShape(device, "PbrSphere", new SpherePrimitive(1.6f), new Vector3(-1.8f, 0.8f, -1f), new LitPbrMaterial { BaseColor = new Color(210, 160, 70), Metallic = 0.6f, Roughness = 0.3f }));
        _scenery.AddChild(CreateShape(device, "UnlitBox", new BoxPrimitive(1.2f, 1.2f, 1.2f), new Vector3(3.6f, 0.6f, -1f), new UnlitTextureMaterial { BasColor = checks, Tint = new Color(120, 200, 140) }));
        _scenery.AddChild(CreateCharacter(game, "Bystander", new Vector3(1.6f, 0f, -1.4f)));

        Entity lamp = CreateShape(device, "Lamp", new SpherePrimitive(0.5f), new Vector3(-3.6f, 3.25f, -1f), new UnlitTextureMaterial { BasColor = checks, Tint = new Color(255, 220, 90) });
        lamp.AddComponent(new RenderGroupComponent());
        _scenery.AddChild(lamp);
        _world.AddEntity(_scenery);
    }

    private static Entity CreateCharacter(CasaEngineGame game, string name, Vector3 position)
    {
        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(game.AssetContentManager.LoadFromFile<RiggedModel>(@"SkinnedMesh\Soldier.glb"));
        return new Entity { Name = name, RootComponent = new SkinnedMeshComponent { SkinnedMesh = skinnedMesh, Position = position, Orientation = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.Pi) } };
    }

    private static Entity CreateShape(GraphicsDevice device, string name, GeometricPrimitive primitive, Vector3 position, MaterialBase material)
    {
        var component = new StaticModelComponent { StaticModel = StaticModel.CreateFromPrimitive(primitive), Position = position };
        component.StaticModel.Meshes[0].Initialize(device);
        component.StaticModel.Meshes[0].Material = material;
        return new Entity { Name = name, RootComponent = component };
    }
}
