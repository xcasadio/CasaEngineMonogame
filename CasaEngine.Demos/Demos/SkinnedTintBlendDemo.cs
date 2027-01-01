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
/// Per-component tint, blend mode and blended layers of a skinned mesh (ADR-0295, ADR-0296, ADR-0316). The model is the one of the mesh blend modes demo: an
/// opaque grey plane (0.5) and two discs that the asset itself blends, one subtractive on the left, one additive on the right. The
/// plane gets, at run time, a 1 x 1 texture of the texel <see cref="Texel"/>, so that the two tints differ on it. The game code
/// changes <see cref="SkinnedMeshComponent.TintColor"/> and <see cref="SkinnedMeshComponent.TintAmount"/> (the tint of the final
/// colour) or <see cref="SkinnedMeshComponent.BaseTintColor"/> and <see cref="SkinnedMeshComponent.BaseTintAmount"/> (the tint of the
/// modulation colour, before the product with the texture), <see cref="SkinnedMeshComponent.BlendModeOverride"/> and
/// <see cref="SkinnedMeshComponent.Opacity"/> of the one component, without touching the shared asset. Only a white ambient light
/// shades the model, so the colour of the plane is its texel times its vertex colour; the centre of the screen is the plane only (the
/// discs stop 0.3 units from the middle).
/// <para/>
/// The states, one after the other: no effect; a red tint of 0.5; a red tint of 1; an additive blend of opacity 1 whose red tint
/// fades from 1 to 0.25 in two seconds and stays there; an alpha blend of opacity 0.5 with a red tint of 1, in front of a second,
/// smaller copy of the model, blended in alpha at opacity 1 with a blue final tint and shown in this state only; the entity hidden.
/// A second action switches the red tint between the final colour tint and the base colour tint. A third action switches
/// <see cref="SkinnedMeshComponent.BlendLayering"/> of the front model between all layers and the nearest layer (ADR-0316): in the
/// additive and alpha states, where a disc lies in front of the plane, all layers blend both, the nearest layer only the disc. The copy
/// behind is drawn before the front model, so it stays visible through it in both cases.
/// </summary>
/// <remarks>
/// <c>CASAENGINE_SKINNED_TINT_STATE=&lt;0 to 5&gt;</c> starts the demo in that state, <c>CASAENGINE_SKINNED_TINT_BASE=1</c> starts
/// it with the base colour tint and <c>CASAENGINE_SKINNED_TINT_LAYERING=1</c> with the nearest layer, for a capture
/// (<c>CASAENGINE_START_DEMO="Skinned tint and blend"</c>, <c>CASAENGINE_CAPTURE_SCREENSHOT_PATH</c>). The expected colour at the
/// centre of the image, on the background (20, 20, 20), with the final colour tint: (64, 128, 64), (159, 64, 32), (255, 0, 0),
/// (132, 116, 68) once the fade has settled, (128, 0, 128), (20, 20, 20); with the base colour tint: (64, 128, 64), (96, 64, 32),
/// (128, 0, 0), (100, 116, 68) once the fade has settled, (64, 0, 128), (20, 20, 20). The centre is the plane only, so the layering
/// does not change it.
/// </remarks>
public class SkinnedTintBlendDemo : Demo
{
    private const string ModelFileName = "SkinnedMesh\\blend_discs.model";
    private const string NextAction = "SkinnedTintBlend.Next";
    private const string ModeAction = "SkinnedTintBlend.Mode";
    private const string LayeringAction = "SkinnedTintBlend.Layering";
    private const string LayeringVariable = "CASAENGINE_SKINNED_TINT_LAYERING";
    private const int AlphaState = 4;
    private const int HiddenState = 5;
    private const float AlphaOpacity = 0.5f;
    private const float BackScale = 0.5f;

    // The copy behind the model: one unit further from the camera, blue by the final tint, opaque by its alpha blend at opacity 1.
    private static readonly Vector3 BackPosition = new(0.0f, 0.0f, -1.0f);
    private static readonly Vector3 BlueTint = new(0.0f, 0.0f, 1.0f);
    private const string StateVariable = "CASAENGINE_SKINNED_TINT_STATE";
    private const string BaseTintVariable = "CASAENGINE_SKINNED_TINT_BASE";
    private const float FadeSeconds = 2.0f;
    private const float FadeFloor = 0.25f;

    private static readonly Vector3 RedTint = new(1.0f, 0.0f, 0.0f);

    /// <summary>The texel of the texture put on the plane: (0.5, 1, 0.5), as bytes. The plane has no texture coordinate, so every pixel reads it.</summary>
    private static readonly Color Texel = new(128, 255, 128, 255);

    private static readonly string[] StateLabels =
    {
        "1/6  no effect",
        "2/6  tint red, amount 0.5",
        "3/6  tint red, amount 1",
        "4/6  additive, opacity 1, tint red fading from 1 to 0.25",
        "5/6  alpha, opacity 0.5, tint red 1, a blue copy behind",
        "6/6  hidden (Entity.IsVisible = false)",
    };

    private CasaEngineGame _game;
    private Entity _entity;
    private SkinnedMeshComponent _component;
    private Entity _backEntity;
    private bool _nearestLayer;
    private RiggedModel.RiggedModelMesh _plane;
    private Texture2D _previousPlaneTexture;
    private Texture2D _texture;
    private int _state;
    private float _stateSeconds;
    private bool _baseTint;
    private string _label;

    public override string Title => "Skinned tint and blend";
    public override string Description =>
        "One skinned model, changed by the game code frame by frame without touching its asset: a tint towards red, then an additive " +
        "blend with a tint that fades, an alpha blend in front of a blue copy, then hidden. The red tint is either the tint of the final colour or the tint of the colour " +
        "that multiplies the texture. The discs keep the blend mode their asset gives them.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new[]
    {
        DemoControl.ForActions("next state", NextAction),
        DemoControl.ForActions("red tint: final colour or base colour", ModeAction),
        DemoControl.ForActions("blended layers: all or nearest", LayeringAction),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "State 1: the plane is its texel (0.5, 1, 0.5) times its grey 0.5, (64, 128, 64), on a dark background; the left disc subtracts, the right disc adds.",
        "State 2, final colour tint: TintAmount 0.5 moves every colour half way to red: the plane is (159, 64, 32). Base colour tint: BaseTintAmount 0.5 moves the grey half way to red before the texture multiplies it: (96, 64, 32).",
        "State 3: TintAmount 1 gives the tint colour itself, the texture disappears: (255, 0, 0). BaseTintAmount 1 keeps the texture: the texel times red, (128, 0, 0).",
        "State 4: BlendModeOverride = Additive draws the plane in the transparent queue and adds its colour to the background; the tint fades.",
        "The discs are blended by their asset: they keep their own mode in every state, and only take the tint and the opacity.",
        "State 5: BlendModeOverride = Alpha at opacity 0.5; the blue copy behind shows through. At the centre: (128, 0, 128) with the final colour tint, (64, 0, 128) with the base colour tint.",
        "Blended layers (ADR-0316): in states 4 and 5, all layers blend the plane and the disc in front of it; the nearest layer blends only the disc, so the model has one intensity where it covers itself. The copy behind is drawn first and stays visible.",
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

        // The model is a shared asset: the texture is put on its plane for the time of the demo and given back in Clean.
        _texture = new Texture2D(game.GraphicsDevice, 1, 1);
        _texture.SetData(new[] { Texel });
        _plane = skinnedMesh.RiggedModel.Meshes[0];
        _previousPlaneTexture = _plane.Texture;
        _plane.Texture = _texture;

        _component = new SkinnedMeshComponent { SkinnedMesh = skinnedMesh };
        _entity = new Entity { Name = "TintedModel", RootComponent = _component };
        game.GameManager.CurrentWorld.AddEntity(_entity);

        var backComponent = new SkinnedMeshComponent
        {
            SkinnedMesh = skinnedMesh,
            LocalPosition = BackPosition,
            LocalScale = new Vector3(BackScale),
            TintColor = BlueTint,
            TintAmount = 1.0f,
            BlendModeOverride = RiggedMaterialBlendMode.Alpha,
            Opacity = 1.0f,
        };
        _backEntity = new Entity { Name = "BlueCopyBehind", RootComponent = backComponent };
        game.GameManager.CurrentWorld.AddEntity(_backEntity);

        int startState = 0;
        if (int.TryParse(Environment.GetEnvironmentVariable(StateVariable), out int requested))
        {
            startState = Math.Clamp(requested, 0, StateLabels.Length - 1);
        }

        _baseTint = Environment.GetEnvironmentVariable(BaseTintVariable) is "1" or "true";
        _nearestLayer = Environment.GetEnvironmentVariable(LayeringVariable) is "1" or "true";
        SelectState(startState);
    }

    public override void Update(GameTime gameTime)
    {
        if (DemoInput.WasPressed(_game, NextAction))
        {
            SelectState((_state + 1) % StateLabels.Length);
        }

        if (DemoInput.WasPressed(_game, ModeAction))
        {
            _baseTint = !_baseTint;
            SelectState(_state);
        }

        if (DemoInput.WasPressed(_game, LayeringAction))
        {
            _nearestLayer = !_nearestLayer;
            SelectState(_state);
        }

        if (_state == 3)
        {
            _stateSeconds += (float)gameTime.ElapsedGameTime.TotalSeconds;
            SetRedAmount(MathHelper.Lerp(1.0f, FadeFloor, MathHelper.Clamp(_stateSeconds / FadeSeconds, 0.0f, 1.0f)));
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
        font.DrawText(spriteBatch, _label, new Vector2(10f, 10f), Color.White);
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

        if (_plane is not null)
        {
            _plane.Texture = _previousPlaneTexture;
        }

        _texture?.Dispose();
        _texture = null;
        _plane = null;
        _previousPlaneTexture = null;
        _component = null;
        _entity = null;
        _backEntity = null;
        _game = null;
    }

    private void SelectState(int state)
    {
        _state = state;
        _stateSeconds = 0.0f;

        // Every property is set in every state: the component keeps what the previous state left.
        _component.TintColor = RedTint;
        _component.BaseTintColor = RedTint;
        SetRedAmount(state switch
        {
            1 => 0.5f,
            2 => 1.0f,
            3 => 1.0f,
            AlphaState => 1.0f,
            _ => 0.0f,
        });
        _label = $"{StateLabels[state]}  [{(_baseTint ? "base colour tint" : "final colour tint")}]  [{(_nearestLayer ? "nearest layer" : "all layers")}]";
        _component.BlendModeOverride = state switch
        {
            3 => RiggedMaterialBlendMode.Additive,
            AlphaState => RiggedMaterialBlendMode.Alpha,
            _ => null,
        };
        _component.Opacity = state == AlphaState ? AlphaOpacity : 1.0f;
        _component.BlendLayering = _nearestLayer ? SkinnedBlendLayering.NearestLayer : SkinnedBlendLayering.AllLayers;
        _entity.IsVisible = state != HiddenState;
        _backEntity.IsVisible = state == AlphaState;
    }

    /// <summary>Sets the red tint of the current mode and leaves the other one at 0.</summary>
    private void SetRedAmount(float amount)
    {
        _component.TintAmount = _baseTint ? 0.0f : amount;
        _component.BaseTintAmount = _baseTint ? amount : 0.0f;
    }
}
