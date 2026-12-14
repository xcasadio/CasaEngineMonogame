using System.Collections.Generic;
using System.Text;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// A character made of rigid boxes, with no texture: every box follows one bone, and its colour comes from the colours
/// of its vertices (the glTF attribute <c>COLOR_0</c>), lit by one directional light and an ambient light. The
/// character has two animations. "Sway" is linear and loops. "Poses" is a step animation: each pose is held until the
/// next key, then the animation stops on its last pose and raises <see cref="SkinnedMeshComponent.AnimationFinished"/>,
/// which sends the character back to "Sway".
/// <para/>
/// Types to look at: <see cref="SkinnedMeshComponent"/> (<c>PlayAnimation(name, loop)</c>, <c>CurrentAnimationIndex</c>,
/// <c>AnimationTimeSeconds</c>, <c>AnimationFinished</c>, <c>AnimationLooped</c>) and <see cref="AnimationInterpolationMode"/>.
/// </summary>
public class RigidCharacterDemo : Demo
{
    private const string ModelFileName = "SkinnedMesh\\rigid_character.model";
    private const string LoopAnimationName = "Sway";
    private const string StepAnimationName = "Poses";
    private const string ReplayAction = "RigidCharacter.Replay";
    private const float CharacterScale = 1.5f;

    private CasaEngineGame _game;
    private SkinnedMeshComponent _character;
    private int _loopCount;
    private int _finishedCount;
    private string _lastSignal = "none";
    private readonly StringBuilder _hudBuilder = new();
    private string _hudText = string.Empty;
    private int _hudAnimationIndex = int.MinValue;
    private int _hudTenthsOfSecond = -1;
    private int _hudLoopCount = -1;
    private int _hudFinishedCount = -1;
    private bool _hudWasPlaying;

    public override string Title => "Rigid-part character";
    public override string Description =>
        "A character made of rigid boxes with no texture: each box follows one bone and takes its colour from its " +
        "vertices, lit by a directional light and an ambient light. It loops a linear animation. A key plays a second, " +
        "step animation once: each pose is held until the next key, and when it ends the character goes back to the loop.";

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "The boxes have no texture: their colours come from the vertices, the lower vertices of each box being darker.",
        "The light shades the faces: the side facing the light is brighter, the others are lit by the ambient light.",
        "Sway is a linear animation: the arms and legs swing smoothly, and it loops without a seam.",
        "Poses is a step animation: the arms jump from one pose to the next with nothing in between, and the screen shows when it ends.",
        "The text on screen shows the current animation index, its time, and how many times the loop and the end were signalled.",
    };

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("play the step animation once", ReplayAction),
    };

    public override string DocumentationPath => "docs/engine/skinned-mesh-animation.md";

    // The environment is a plain colour with a fixed ambient, so only the key light and the vertex colours shape the image.
    public override void ConfigureSceneLighting(CasaEngine.Framework.Scene.World.World world)
    {
        var environmentSettings = world.EnvironmentSettings;
        environmentSettings.Type = EnvironmentType.None;
        environmentSettings.BackgroundMode = EnvironmentBackgroundMode.SolidColor;
        environmentSettings.BackgroundColor = new Color(28, 34, 42);
        environmentSettings.BackgroundCubemap = null;
        environmentSettings.SpecularEnvironmentCubemap = null;
        environmentSettings.AmbientColor = new Vector3(0.28f, 0.3f, 0.34f);
        environmentSettings.AmbientIntensity = 1.0f;
        environmentSettings.SpecularIntensity = 0.2f;
        environmentSettings.MarkDirty();

        // The light travels towards the back, down and to the left: it lights the front, the top and the right side of the boxes.
        DemoSceneLightRig.AddDirectionalLight(
            world,
            "RigidCharacterKeyLight",
            new Vector3(-0.45f, -0.7f, -0.55f),
            new Color(255, 242, 214),
            Color.White,
            1.6f);
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        DemoCameraFraming.Frame(camera, new Vector3(0f, 3.2f, 9.5f), new Vector3(0f, 1.9f, 0f));
    }

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        _loopCount = 0;
        _finishedCount = 0;
        _lastSignal = "none";
        _hudText = string.Empty;
        _hudAnimationIndex = int.MinValue;
        _hudTenthsOfSecond = -1;
        _hudLoopCount = -1;
        _hudFinishedCount = -1;
        _hudWasPlaying = false;

        // The model is the asset SkinnedMesh/rigid_character.model, which names its glTF file by id (see AssetInfos.json).
        var skinnedMesh = game.AssetContentManager.LoadFromFile<SkinnedMesh>(ModelFileName);
        skinnedMesh.Initialize(game.AssetContentManager);

        var entity = new Entity { Name = "RigidCharacter" };
        _character = new SkinnedMeshComponent { SkinnedMesh = skinnedMesh };
        entity.RootComponent = _character;
        _character.LocalScale = new Vector3(CharacterScale);
        game.GameManager.CurrentWorld.AddEntity(entity);

        // The signals of the component are raised at the end of its update, so a handler may start another animation.
        _character.AnimationFinished += OnAnimationFinished;
        _character.AnimationLooped += OnAnimationLooped;

        _character.PlayAnimation(LoopAnimationName, loop: true);
    }

    public override void Update(GameTime gameTime)
    {
        if (_character != null && DemoInput.WasPressed(_game, ReplayAction))
        {
            // loop: false: the animation holds its last pose and raises AnimationFinished instead of starting again.
            _character.PlayAnimation(StepAnimationName, loop: false);
        }
    }

    // Drawn after the scene. The text is rebuilt only when what it shows changes (the time is shown in tenths of a second).
    public override void PostDraw(CasaEngineGame game, GameTime gameTime)
    {
        var spriteBatch = game.Renderer2DComponent?.SpriteBatch;
        if (spriteBatch == null || _character == null)
        {
            return;
        }

        int animationIndex = _character.CurrentAnimationIndex;
        int tenthsOfSecond = (int)(_character.AnimationTimeSeconds * 10f);
        bool isPlaying = _character.IsAnimationPlaying;
        if (animationIndex != _hudAnimationIndex
            || tenthsOfSecond != _hudTenthsOfSecond
            || _loopCount != _hudLoopCount
            || _finishedCount != _hudFinishedCount
            || isPlaying != _hudWasPlaying)
        {
            _hudAnimationIndex = animationIndex;
            _hudTenthsOfSecond = tenthsOfSecond;
            _hudLoopCount = _loopCount;
            _hudFinishedCount = _finishedCount;
            _hudWasPlaying = isPlaying;
            _hudText = BuildHudText(animationIndex, tenthsOfSecond, isPlaying);
        }

        var font = game.FontSystem.GetFont(14);
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
        font.DrawText(spriteBatch, _hudText, new Vector2(10f, 10f), Color.White);
        spriteBatch.End();
    }

    public override void Clean()
    {
        if (_character != null)
        {
            _character.AnimationFinished -= OnAnimationFinished;
            _character.AnimationLooped -= OnAnimationLooped;
        }

        // The environment belongs to the world: reset it to the engine defaults so the next demo does not inherit this one's.
        if (_game?.GameManager.CurrentWorld is { } world)
        {
            world.EnvironmentSettings.ResetToDefaults();
            world.EnvironmentSettings.MarkDirty();
        }

        _character = null;
        _game = null;
    }

    private void OnAnimationFinished(AnimationClip clip)
    {
        _finishedCount++;
        _lastSignal = "AnimationFinished";
        // The step animation has ended on its last pose: go back to the loop.
        _character?.PlayAnimation(LoopAnimationName, loop: true);
    }

    private void OnAnimationLooped(AnimationClip clip)
    {
        _loopCount++;
        _lastSignal = "AnimationLooped";
    }

    private string BuildHudText(int animationIndex, int tenthsOfSecond, bool isPlaying)
    {
        string animationName = animationIndex >= 0 ? _character.AnimationClips[animationIndex].Name : "none";

        _hudBuilder.Clear();
        _hudBuilder.AppendLine("=== Rigid-part character ===");
        _hudBuilder.AppendLine($"CurrentAnimationIndex: {animationIndex} ({animationName})");
        _hudBuilder.AppendLine($"AnimationTimeSeconds: {tenthsOfSecond / 10}.{tenthsOfSecond % 10}  {(isPlaying ? "playing" : "stopped")}");
        _hudBuilder.AppendLine($"AnimationLooped: {_loopCount}  AnimationFinished: {_finishedCount}  Last signal: {_lastSignal}");
        _hudBuilder.AppendLine();
        _hudBuilder.AppendLine($"[{DemoBindingText.KeyLabel(DemoInput.Describe(_game, ReplayAction).Key)}] Play the step animation once");
        return _hudBuilder.ToString();
    }
}
