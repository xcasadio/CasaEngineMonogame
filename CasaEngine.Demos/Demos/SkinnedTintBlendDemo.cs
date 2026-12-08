using System;
using System.Collections.Generic;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// Per-component tint and blend mode of a skinned mesh (ADR-0291). The model is the one of the mesh blend modes demo: an opaque
/// grey plane (0.5) and two discs that the asset itself blends, one subtractive on the left, one additive on the right. The game
/// code changes <see cref="SkinnedMeshComponent.TintColor"/>, <see cref="SkinnedMeshComponent.TintAmount"/>,
/// <see cref="SkinnedMeshComponent.BlendModeOverride"/> and <see cref="SkinnedMeshComponent.Opacity"/> of the one component, without
/// touching the shared asset. Only a white ambient light shades the model, so the colour of the plane is its vertex colour; the
/// centre of the screen is the plane only (the discs stop 0.3 units from the middle).
/// <para/>
/// The states, one after the other: no effect; a red tint of 0.5; a red tint of 1; an additive blend of opacity 1 whose red tint
/// fades from 1 to 0.25 in two seconds and stays there; the entity hidden.
/// </summary>
/// <remarks>
/// <c>CASAENGINE_SKINNED_TINT_STATE=&lt;0 to 4&gt;</c> starts the demo in that state, for a capture
/// (<c>CASAENGINE_START_DEMO="Skinned tint and blend"</c>, <c>CASAENGINE_CAPTURE_SCREENSHOT_PATH</c>). The expected colour at the
/// centre of the image, on the background (20, 20, 20): (128, 128, 128), (191, 64, 64), (255, 0, 0), (179, 116, 116) once the fade
/// has settled, (20, 20, 20).
/// </remarks>
public class SkinnedTintBlendDemo : Demo
{
    private const string ModelFileName = "SkinnedMesh\\blend_discs.model";
    private const string NextAction = "SkinnedTintBlend.Next";
    private const string StateVariable = "CASAENGINE_SKINNED_TINT_STATE";
    private const float FadeSeconds = 2.0f;
    private const float FadeFloor = 0.25f;

    private static readonly Vector3 RedTint = new(1.0f, 0.0f, 0.0f);

    private static readonly string[] StateLabels =
    {
        "1/5  no effect",
        "2/5  tint red, amount 0.5",
        "3/5  tint red, amount 1",
        "4/5  additive, opacity 1, tint red fading from 1 to 0.25",
        "5/5  hidden (Entity.IsVisible = false)",
    };

    private CasaEngineGame _game;
    private Entity _entity;
    private SkinnedMeshComponent _component;
    private int _state;
    private float _stateSeconds;

    public override string Title => "Skinned tint and blend";
    public override string Description =>
        "One skinned model, changed by the game code frame by frame without touching its asset: a tint towards red, then an additive " +
        "blend with a tint that fades, then hidden. The discs keep the blend mode their asset gives them.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new[]
    {
        DemoControl.ForActions("next state", NextAction),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "State 1: the plane is a mid grey (128, 128, 128) on a dark background; the left disc subtracts, the right disc adds.",
        "State 2: TintAmount 0.5 moves every colour half way to red: the plane is (191, 64, 64).",
        "State 3: TintAmount 1 gives the tint colour itself: the plane is (255, 0, 0).",
        "State 4: BlendModeOverride = Additive draws the plane in the transparent queue and adds its colour to the background; the tint fades.",
        "The discs are blended by their asset: they keep their own mode in every state, and only take the tint and the opacity.",
    };

    public override string DocumentationPath => "docs/engine/demos-check-notes.md";

    // A plain background and a white ambient light only, so the colours on screen are the vertex colours of the model.
    public override void ConfigureSceneLighting(CasaEngine.Framework.Scene.World.World world)
    {
        var environmentSettings = world.EnvironmentSettings;
        environmentSettings.Type = EnvironmentType.None;
        environmentSettings.BackgroundMode = EnvironmentBackgroundMode.SolidColor;
        environmentSettings.BackgroundColor = new Color(20, 20, 20);
        environmentSettings.BackgroundCubemap = null;
        environmentSettings.SpecularEnvironmentCubemap = null;
        environmentSettings.AmbientColor = Vector3.One;
        environmentSettings.AmbientIntensity = 1.0f;
        environmentSettings.SpecularIntensity = 0.0f;
        environmentSettings.MarkDirty();
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        DemoCameraFraming.Frame(camera, new Vector3(0f, 0f, 6f), Vector3.Zero);
    }

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;

        var skinnedMesh = game.AssetContentManager.LoadFromFile<SkinnedMesh>(ModelFileName);
        skinnedMesh.Initialize(game.AssetContentManager);

        _component = new SkinnedMeshComponent { SkinnedMesh = skinnedMesh };
        _entity = new Entity { Name = "TintedModel", RootComponent = _component };
        game.GameManager.CurrentWorld.AddEntity(_entity);

        int startState = 0;
        if (int.TryParse(Environment.GetEnvironmentVariable(StateVariable), out int requested))
        {
            startState = Math.Clamp(requested, 0, StateLabels.Length - 1);
        }

        SelectState(startState);
    }

    public override void Update(GameTime gameTime)
    {
        if (DemoInput.WasPressed(_game, NextAction))
        {
            SelectState((_state + 1) % StateLabels.Length);
        }

        if (_state == 3)
        {
            _stateSeconds += (float)gameTime.ElapsedGameTime.TotalSeconds;
            _component.TintAmount = MathHelper.Lerp(1.0f, FadeFloor, MathHelper.Clamp(_stateSeconds / FadeSeconds, 0.0f, 1.0f));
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
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
        font.DrawText(spriteBatch, StateLabels[_state], new Vector2(10f, 10f), Color.White);
        spriteBatch.End();
    }

    public override void Clean()
    {
        // The environment belongs to the world: reset it to the engine defaults so the next demo does not inherit this one's.
        if (_game?.GameManager.CurrentWorld is { } world)
        {
            world.EnvironmentSettings.ResetToDefaults();
            world.EnvironmentSettings.MarkDirty();
        }

        _component = null;
        _entity = null;
        _game = null;
    }

    private void SelectState(int state)
    {
        _state = state;
        _stateSeconds = 0.0f;

        // Every property is set in every state: the component keeps what the previous state left.
        _component.TintColor = RedTint;
        _component.TintAmount = state switch
        {
            1 => 0.5f,
            2 => 1.0f,
            3 => 1.0f,
            _ => 0.0f,
        };
        _component.BlendModeOverride = state == 3 ? RiggedMaterialBlendMode.Additive : null;
        _component.Opacity = 1.0f;
        _entity.IsVisible = state != 4;
    }
}
