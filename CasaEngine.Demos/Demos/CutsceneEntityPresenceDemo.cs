using System;
using System.Collections.Generic;
using System.Text;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// A cutscene that makes two skinned entities appear, fade out and come back (ADR-0346). The asset is built in code and holds
/// the actions <c>SetVisible</c> (the entities start hidden and appear at once) and <c>FadeEntity</c> (an opacity reached over
/// a duration). The left entity fades with the defaults, <c>Alpha</c> and <c>NearestLayer</c>: it keeps the same look where
/// its limbs cover its body. The right one fades in <c>Additive</c> with <c>AllLayers</c>: it glows where it overlaps itself.
/// When a fade ends at 1 the component gets back what it had before the fade: no blending remains, so the shadow of the
/// entity is back.
/// <para/>
/// Types to look at: <see cref="CutsceneAsset"/>, <see cref="SetVisibleCutsceneActionData"/> and
/// <see cref="FadeEntityCutsceneActionData"/>.
/// </summary>
public sealed class CutsceneEntityPresenceDemo : Demo
{
    private const string IdleClip = "Idle";
    private const string LeftName = "PresenceLeft";
    private const string RightName = "PresenceRight";
    private const float RestartDelaySeconds = 1.5f;
    private const int TraceLineCount = 9;

    private readonly List<string> _trace = [];
    private readonly StringBuilder _traceText = new(512);
    private CasaEngineGame _game;
    private World _world;
    private CutsceneAsset _cutsceneAsset;
    private SkinnedMeshComponent _left;
    private SkinnedMeshComponent _right;
    private bool _autoPlayPending;
    private float _restartTimer = -1f;

    public override string Title => "Cutscene entity presence demo";

    public override string Description =>
        "Two animated entities, hidden at the start, appear at once with SetVisible, fade out to nothing over two seconds with " +
        "FadeEntity, then fade back in. The left one fades in alpha with one layer, the right one in additive with every layer. " +
        "When a fade ends at full opacity the entity is drawn normally again.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("restart the cutscene from the start", "Cutscene.Restart"),
        DemoControl.ForActions("stop the cutscene where it is", "Cutscene.Stop"),
        DemoControl.ForActions("put the entities back to their normal look and restart", "Cutscene.Reset"),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "Both entities start hidden and appear in the same frame; they animate while hidden, so the clip is already running.",
        "The left entity fades with the defaults (alpha, nearest layer): its body keeps one intensity where an arm crosses it.",
        "The right entity fades in additive with every layer: it glows more where it covers itself.",
        "At full opacity both entities are drawn normally again, with their shadow.",
        "The play starts again by itself after it has ended.",
    };

    public override string DocumentationPath => "docs/engine/cutscene_commandes_sequentielles_async_coroutine.md";

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        _world = game.GameManager.CurrentWorld;

        var riggedModel = game.AssetContentManager.LoadFromFile<RiggedModel>(@"SkinnedMesh\Soldier.glb");
        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(riggedModel);

        _left = AddActor(skinnedMesh, LeftName, new Vector3(-1.4f, 0f, 0f));
        _right = AddActor(skinnedMesh, RightName, new Vector3(1.4f, 0f, 0f));
        _world.AddEntity(CreateGround(game.GraphicsDevice));

        _world.RuntimeSystems.CutsceneDirector.EventRaised += OnEvent;
        _world.RuntimeSystems.CutsceneDirector.Ended += OnEnded;
        _cutsceneAsset = CreateAsset();
        _autoPlayPending = true;
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        camera.SetPositionAndTarget(new Vector3(0f, 2.2f, 6.5f), new Vector3(0f, 0.9f, 0f));
    }

    public override void Update(GameTime gameTime)
    {
        if (_autoPlayPending && _left?.Owner?.World != null)
        {
            _autoPlayPending = false;
            PlayFromStart();
        }

        if (_restartTimer >= 0f)
        {
            _restartTimer -= (float)gameTime.ElapsedGameTime.TotalSeconds;

            // The restart is made here, never inside the Ended handler.
            if (_restartTimer < 0f)
            {
                PlayFromStart();
            }
        }

        if (DemoInput.WasPressed(_game, "Cutscene.Restart") || DemoInput.WasPressed(_game, "Cutscene.Reset"))
        {
            PlayFromStart();
        }

        if (DemoInput.WasPressed(_game, "Cutscene.Stop"))
        {
            _world?.RuntimeSystems.CutsceneDirector.Stop();
        }
    }

    public override void PostDraw(CasaEngineGame game, GameTime gameTime)
    {
        var spriteBatch = game.Renderer2DComponent?.SpriteBatch;
        if (spriteBatch == null)
        {
            return;
        }

        var font = game.FontSystem.GetFont(14);
        _traceText.Clear();
        _traceText.AppendLine("=== Cutscene entity presence: events, with the clock of their play ===");
        for (int index = 0; index < _trace.Count; index++)
        {
            _traceText.AppendLine(_trace[index]);
        }

        if (_left != null && _right != null)
        {
            _traceText.AppendLine($"left opacity {_left.Opacity:0.00} ({(_left.BlendModeOverride?.ToString() ?? "no blend")}), right opacity {_right.Opacity:0.00} ({(_right.BlendModeOverride?.ToString() ?? "no blend")})");
        }

        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
        font.DrawText(spriteBatch, _traceText.ToString(), new Vector2(10f, 10f), Color.White);
        spriteBatch.End();
    }

    public override void Clean()
    {
        // The world is cleared before Clean and its director stays registered: only the handlers are removed, and the play stopped.
        if (_world != null)
        {
            _world.RuntimeSystems.CutsceneDirector.EventRaised -= OnEvent;
            _world.RuntimeSystems.CutsceneDirector.Ended -= OnEnded;
            _world.RuntimeSystems.CutsceneDirector.Stop();
        }

        _trace.Clear();
        _cutsceneAsset = null;
        _left = null;
        _right = null;
        _world = null;
        _game = null;
        _autoPlayPending = false;
        _restartTimer = -1f;
    }

    // The asset, built in code so that the demo does not depend on a file: the same data is what a .cutscene file holds, and the
    // editor edits these actions. Both entities are driven by one Parallel at each step, so they show side by side.
    private static CutsceneAsset CreateAsset()
    {
        return new CutsceneAsset
        {
            Name = "EntityPresenceDemo",
            RootAction = new SequenceCutsceneActionData
            {
                Actions =
                {
                    // 1. Hidden: they keep animating, nothing is drawn.
                    new SetVisibleCutsceneActionData { EntityName = LeftName, Visible = false },
                    new SetVisibleCutsceneActionData { EntityName = RightName, Visible = false },
                    new AtCutsceneActionData
                    {
                        Seconds = 0.8f,
                        Actions =
                        {
                            // 2. They appear at once.
                            new SetVisibleCutsceneActionData { EntityName = LeftName, Visible = true },
                            new SetVisibleCutsceneActionData { EntityName = RightName, Visible = true },
                            new EventCutsceneActionData { Name = "appeared" },
                        },
                    },
                    new AtCutsceneActionData
                    {
                        Seconds = 1f,
                        Actions =
                        {
                            // 3. They fade out over two seconds, in two ways.
                            new ParallelCutsceneActionData
                            {
                                Actions =
                                {
                                    new FadeEntityCutsceneActionData { EntityName = LeftName, Opacity = 0f, Seconds = 2f },
                                    new FadeEntityCutsceneActionData
                                    {
                                        EntityName = RightName,
                                        Opacity = 0f,
                                        Seconds = 2f,
                                        Blend = RiggedMaterialBlendMode.Additive,
                                        Layering = SkinnedBlendLayering.AllLayers,
                                    },
                                },
                            },
                            new EventCutsceneActionData { Name = "faded out" },
                        },
                    },
                    new AtCutsceneActionData
                    {
                        Seconds = 0.5f,
                        Actions =
                        {
                            // 4. They come back, and the fade that ends at 1 gives back their normal drawing.
                            new ParallelCutsceneActionData
                            {
                                Actions =
                                {
                                    new FadeEntityCutsceneActionData { EntityName = LeftName, Opacity = 1f, Seconds = 2f },
                                    new FadeEntityCutsceneActionData
                                    {
                                        EntityName = RightName,
                                        Opacity = 1f,
                                        Seconds = 2f,
                                        Blend = RiggedMaterialBlendMode.Additive,
                                        Layering = SkinnedBlendLayering.AllLayers,
                                    },
                                },
                            },
                            new EventCutsceneActionData { Name = "faded in" },
                        },
                    },
                },
            },
        };
    }

    private SkinnedMeshComponent AddActor(SkinnedMesh skinnedMesh, string name, Vector3 position)
    {
        var mesh = new SkinnedMeshComponent { SkinnedMesh = skinnedMesh, CastShadows = true, ReceiveShadows = true };
        mesh.LocalPosition = position;
        _world!.AddEntity(new Entity { Name = name, RootComponent = mesh });
        mesh.PlayAnimation(IdleClip, true);
        return mesh;
    }

    // The normal look of both entities, as the play finds them: shown, opaque, no blend. A stopped play leaves them as they were.
    private void ResetLook()
    {
        foreach (SkinnedMeshComponent mesh in new[] { _left, _right })
        {
            if (mesh?.Owner == null)
            {
                continue;
            }

            mesh.Owner.IsVisible = true;
            mesh.Opacity = 1f;
            mesh.BlendModeOverride = null;
            mesh.BlendLayering = SkinnedBlendLayering.AllLayers;
        }
    }

    private void PlayFromStart()
    {
        if (_cutsceneAsset == null || _world == null)
        {
            return;
        }

        _restartTimer = -1f;
        CutsceneDirector director = _world.RuntimeSystems.CutsceneDirector;
        director.Stop();
        ResetLook();
        director.Play(_cutsceneAsset);
    }

    private void OnEvent(in CutsceneEventNotification notification)
    {
        string line = $"'{notification.Name}' at {notification.ElapsedSeconds:0.00} s";
        Logs.WriteInfo($"[CutsceneEntityPresenceDemo] {line}");
        _trace.Add(line);
        while (_trace.Count > TraceLineCount)
        {
            _trace.RemoveAt(0);
        }
    }

    private void OnEnded(object sender, CutsceneEndedEventArgs args)
    {
        if (args.State == CutsceneRuntimeState.Completed)
        {
            _restartTimer = RestartDelaySeconds;
        }
        else if (args.State != CutsceneRuntimeState.Stopped)
        {
            Logs.WriteWarning($"[CutsceneEntityPresenceDemo] the play ended as {args.State}.");
        }
    }

    private static Entity CreateGround(GraphicsDevice graphicsDevice)
    {
        var entity = new Entity { Name = "PresenceGround" };
        var ground = new StaticModelComponent();
        ground.StaticModel = StaticModel.CreateFromPrimitive(new BoxPrimitive(10f, 0.08f, 6f));
        ground.StaticModel.Meshes[0].Initialize(graphicsDevice);
        ground.StaticModel.Meshes[0].Material = new LitDiffuseMaterial { DiffuseColor = new Color(86, 114, 96) };
        ground.Position = new Vector3(0f, -0.04f, 0f);
        entity.RootComponent = ground;
        return entity;
    }
}
