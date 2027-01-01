using System;
using System.Collections.Generic;
using System.Text;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// Texture flipbooks and bone attachments of skinned meshes (ADR-0450, ADR-0451 and ADR-0425 to ADR-0427). The model is the rigid-part character with a
/// texture: its head front shows the 16 x 16 texel region at the top left of a 64 x 32 texture, and three faces are stored side by
/// side in that texture (eyes open, half closed, closed). Each character plays a blink flipbook on that region: half closed, closed,
/// half closed, open, then the open face is held for a random time; each component draws its holds from its own seed.
/// <para/>
/// The left character loops the step animation "Poses" (the arms are raised sideways). Its right hand carries a bar through a
/// <see cref="BoneAttachmentComponent"/> that follows the position of the bone only: the bar keeps hanging straight down. Its left
/// hand is an attachment that follows the whole bone, and a child entity, a small copy of the character, names it with
/// <see cref="Entity.ParentAttachmentName"/>: it turns with the arm. The left character also turns on itself; a third attachment on
/// its right hand takes its rotation and scale in world space (ADR-0402), and a child entity under it carries a sprite drawn facing
/// the camera (ADR-0452), placed above the hand along the up axis of the world. The right character, a second instance of the same model, loops "Sway" and starts its flipbook
/// later, so the two blink independently.
/// <para/>
/// A cutscene, played again each time it ends, holds the named image "closed" on the face of the left character with
/// <c>SetTextureFlipbook</c>, then lets its sequence play again (ADR-0648); the right character keeps blinking.
/// </summary>
/// <remarks>
/// For a capture: <c>CASAENGINE_START_DEMO="Texture flipbook and bone attachments"</c> and <c>CASAENGINE_CAPTURE_SCREENSHOT_PATH</c>
/// (with <c>CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS</c>); the text on screen gives the frame of each flipbook at that moment.
/// <c>CASAENGINE_TEXTURE_FLIPBOOK_HOLD_FRAME=&lt;0 to 3&gt;</c> stops each flipbook the first time it shows that frame, so that a
/// capture shows it (1: eyes closed).
/// </remarks>
public class TextureFlipbookBoneAttachmentDemo : Demo
{
    private const string ModelFileName = "SkinnedMesh\\flipbook_character.model";
    private const string ToggleAction = "TextureFlipbook.Toggle";
    private const string TextureName = "Character";
    private const string LeftHandAttachment = "LeftHand";
    private const string RightHandWorldAttachment = "RightHandWorld";
    private const string MarkerSpriteFileName = @"TileSets\player_100.sprite";
    // The marker sprite is 48 pixels high: about 1.2 units, whatever the scale of the character, since the attachment takes its scale in world space.
    private const float MarkerScale = 0.025f;
    // Above the hand, and above the head, along the up axis of the world, whatever the turn of the character and the pose of the arm.
    private static readonly Vector3 MarkerOffset = new(0f, 1.6f, 0f);
    // The left character turns on itself, in radians per second.
    private const float TurnSpeed = 0.6f;
    private const float CharacterScale = 1.5f;
    private const float SecondFlipbookDelaySeconds = 0.8f;
    private const string HoldFrameVariable = "CASAENGINE_TEXTURE_FLIPBOOK_HOLD_FRAME";
    private const string FirstEntityName = "BlinkingCharacter";
    private const string HeldImageName = "closed";
    // The cutscene: sequence alone, then the held image, then the sequence again.
    private const float BeforeHoldSeconds = 0.5f;
    private const float HoldSeconds = 3f;
    private const float AfterHoldSeconds = 3f;
    private const float PuppetScale = 0.3f;
    // The model is 2.45 units high: the puppet hangs with the top of its head at the hand.
    private const float PuppetHeight = 2.45f * PuppetScale;

    private static readonly Vector3 FirstPosition = new(-1.6f, 0f, 0f);
    private static readonly Vector3 SecondPosition = new(1.6f, 0f, 0f);

    // The face region and the three faces, in texels of the 64 x 32 texture of the model.
    private static readonly Rectangle FaceRegion = new(0, 0, 16, 16);
    private static readonly Point OpenEyes = new(0, 0);
    private static readonly Point HalfClosedEyes = new(16, 0);
    private static readonly Point ClosedEyes = new(32, 0);

    private CasaEngineGame _game;
    private CutsceneAsset _holdCutscene;
    private string _heldImage;
    private SkinnedMeshComponent _first;
    private SkinnedMeshComponent _second;
    private BoneAttachmentComponent _rightHand;
    private BoneAttachmentComponent _leftHand;
    private BoneAttachmentComponent _rightHandWorld;
    private float _turn;
    private SkinnedMeshComponent _puppet;
    private int _firstBlink;
    private int _secondBlink;
    private float _secondDelay;
    private bool _stopped;
    private int _holdFrame;
    private readonly StringBuilder _hudBuilder = new();
    private string _hudText = string.Empty;
    private int _hudKey = int.MinValue;

    public override string Title => "Texture flipbook and bone attachments";
    public override string Description =>
        "Two instances of one character blink: a region of their texture shows, in turn, faces stored elsewhere in the same " +
        "texture, with a random wait drawn by each component. The left character carries a bar that follows the position of " +
        "its right hand only and keeps hanging down; a small copy of the character, a child entity attached to its left hand, turns with the arm. " +
        "The left character turns on itself, and a sprite attached to its right hand in world space stays above the hand and faces the camera. " +
        "A cutscene holds its eyes closed for a few seconds, then lets it blink again.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new[]
    {
        DemoControl.ForActions("stop or play the flipbooks", ToggleAction),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "Only the face of the head changes: the rest of the texture, and the other boxes, keep their colours (the texture is never written).",
        "A blink: half closed, closed, half closed, then open for a random time; the two characters blink at different moments.",
        "The text shows the current frame of each flipbook (0 to 3) and the wait drawn for the current cycle.",
        "Left character, right hand (yellow bar): position only, the bar hangs straight down whatever the pose of the arm.",
        "Left character, left hand: a small copy of the character, a child entity attached to the hand, turns with the arm (upside down when the arm is raised).",
        "Left character, right hand (sprite): an attachment with its rotation and scale in world space carries a child entity whose sprite faces the camera; it stays above the hand, upright and of the same size, while the character turns.",
        "Stopping a flipbook keeps its current frame on screen; playing it again resumes from there.",
        "Left character: a cutscene holds the image \"closed\" over the blink, then removes it (the text shows it); the right character does not change.",
    };

    public override string DocumentationPath => "docs/engine/skinned-mesh-animation.md";

    public override void ConfigureSceneLighting(CasaEngine.Framework.Scene.World.World world)
    {
        var environmentSettings = world.EnvironmentSettings;
        environmentSettings.Type = EnvironmentType.None;
        environmentSettings.BackgroundMode = EnvironmentBackgroundMode.SolidColor;
        environmentSettings.BackgroundColor = new Color(28, 34, 42);
        environmentSettings.BackgroundCubemap = null;
        environmentSettings.SpecularEnvironmentCubemap = null;
        environmentSettings.AmbientColor = new Vector3(0.3f, 0.3f, 0.34f);
        environmentSettings.AmbientIntensity = 1.0f;
        environmentSettings.SpecularIntensity = 0.1f;
        environmentSettings.MarkDirty();

        // The light travels towards the back and down: the faces, which look towards the camera, are lit.
        DemoSceneLightRig.AddDirectionalLight(
            world,
            "TextureFlipbookKeyLight",
            new Vector3(-0.3f, -0.5f, -0.8f),
            new Color(255, 246, 228),
            Color.White,
            0.9f);
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        DemoCameraFraming.Frame(camera, new Vector3(0f, 2.6f, 9.5f), new Vector3(0f, 2.1f, 0f));
    }

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        _stopped = false;
        _secondDelay = SecondFlipbookDelaySeconds;
        _holdFrame = int.TryParse(Environment.GetEnvironmentVariable(HoldFrameVariable), out int holdFrame) ? holdFrame : -1;
        _hudText = string.Empty;
        _hudKey = int.MinValue;
        _turn = 0f;

        var skinnedMesh = game.AssetContentManager.LoadFromFile<SkinnedMesh>(ModelFileName);
        skinnedMesh.Initialize(game.AssetContentManager);
        var world = game.GameManager.CurrentWorld;

        // First instance: a blink that starts at once, seeded so that its waits are the same on every run.
        _first = new SkinnedMeshComponent { SkinnedMesh = skinnedMesh, LocalPosition = FirstPosition, LocalScale = new Vector3(CharacterScale) };
        _first.TextureFlipbookSeed = 1;
        _firstBlink = _first.AddTextureFlipbook(CreateBlink(autoStart: true));

        // Right hand: position only, so the bar under it keeps the rotation of the character and hangs down.
        _rightHand = new BoneAttachmentComponent { Name = "RightHand", BoneName = "HandR", FollowRotation = false, FollowScale = false };
        _rightHand.AddChildComponent(CreateBar(game.GraphicsDevice, new Color(240, 200, 40)));
        _first.AddChildComponent(_rightHand);

        // Left hand: the whole bone; a child entity names it.
        _leftHand = new BoneAttachmentComponent { Name = LeftHandAttachment, BoneName = "HandL" };
        _first.AddChildComponent(_leftHand);

        // Right hand again: the position of the bone, with the rotation and the scale of the world (ADR-0402); a child entity names it.
        _rightHandWorld = new BoneAttachmentComponent
        {
            Name = RightHandWorldAttachment, BoneName = "HandR", FollowRotation = false, FollowScale = false, AbsoluteRotation = true, AbsoluteScale = true,
        };
        _first.AddChildComponent(_rightHandWorld);

        var firstEntity = new Entity { Name = FirstEntityName, RootComponent = _first };
        // The child entity is a small copy of the character, held by its head under the left hand.
        _puppet = new SkinnedMeshComponent { SkinnedMesh = skinnedMesh, LocalPosition = new Vector3(0f, -PuppetHeight, 0f), LocalScale = new Vector3(PuppetScale) };
        var puppetEntity = new Entity { Name = "HeldPuppet", RootComponent = _puppet, ParentAttachmentName = LeftHandAttachment };
        firstEntity.AddChild(puppetEntity);
        AddHandMarker(firstEntity);
        world.AddEntity(firstEntity);

        // Second instance of the same model: its own flipbook state and seed, started later by Update.
        _second = new SkinnedMeshComponent { SkinnedMesh = skinnedMesh, LocalPosition = SecondPosition, LocalScale = new Vector3(CharacterScale) };
        _second.TextureFlipbookSeed = 2;
        _secondBlink = _second.AddTextureFlipbook(CreateBlink(autoStart: false));
        world.AddEntity(new Entity { Name = "SecondBlinkingCharacter", RootComponent = _second });

        _first.PlayAnimation("Poses", loop: true);
        _second.PlayAnimation("Sway", loop: true);
        _puppet.PlayAnimation("Sway", loop: true);

        _heldImage = null;
        _holdCutscene = CreateHoldCutscene();
    }

    public override void Update(GameTime gameTime)
    {
        if (_first == null)
        {
            return;
        }

        _turn += TurnSpeed * (float)gameTime.ElapsedGameTime.TotalSeconds;
        _first.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, _turn);

        if (_secondDelay > 0f)
        {
            _secondDelay -= (float)gameTime.ElapsedGameTime.TotalSeconds;
            if (_secondDelay <= 0f && !_stopped)
            {
                _second.PlayTextureFlipbook(_secondBlink);
            }
        }

        if (_game.GameManager.CurrentWorld is { } world && !world.CutsceneDirector.IsPlaying)
        {
            world.CutsceneDirector.Play(_holdCutscene);
        }

        if (_holdFrame >= 0)
        {
            HoldAtFrame(_first, _firstBlink);
            HoldAtFrame(_second, _secondBlink);
        }

        if (DemoInput.WasPressed(_game, ToggleAction))
        {
            _stopped = !_stopped;
            if (_stopped)
            {
                _first.StopTextureFlipbook(_firstBlink);
                _second.StopTextureFlipbook(_secondBlink);
            }
            else
            {
                _first.PlayTextureFlipbook(_firstBlink);
                if (_secondDelay <= 0f)
                {
                    _second.PlayTextureFlipbook(_secondBlink);
                }
            }
        }
    }

    // The text is rebuilt only when a frame, a wait or a state it shows changes.
    public override void PostDraw(CasaEngineGame game, GameTime gameTime)
    {
        var spriteBatch = game.Renderer2DComponent?.SpriteBatch;
        if (spriteBatch == null || _first == null)
        {
            return;
        }

        int firstFrame = _first.GetTextureFlipbookFrame(_firstBlink);
        int secondFrame = _second.GetTextureFlipbookFrame(_secondBlink);
        int firstHold = (int)(_first.GetTextureFlipbookHoldSeconds(_firstBlink) * 100.0);
        int secondHold = (int)(_second.GetTextureFlipbookHoldSeconds(_secondBlink) * 100.0);
        string heldImage = _first.GetTextureFlipbookImage(_firstBlink);
        int key = HashCode.Combine(firstFrame, secondFrame, firstHold, secondHold, _stopped, HashCode.Combine(_rightHand.Status, _leftHand.Status, _rightHandWorld.Status),
            _second.IsTextureFlipbookPlaying(_secondBlink), heldImage);
        if (key != _hudKey || !ReferenceEquals(heldImage, _heldImage))
        {
            _heldImage = heldImage;
            _hudKey = key;
            _hudBuilder.Clear();
            _hudBuilder.Append("left : frame ").Append(firstFrame).Append(", wait ").Append(firstHold / 100f).Append(" s");
            if (heldImage != null)
            {
                _hudBuilder.Append(", holds \"").Append(heldImage).Append('"').AppendLine();
            }
            else
            {
                _hudBuilder.Append(_first.IsTextureFlipbookPlaying(_firstBlink) ? "" : " (stopped)").AppendLine();
            }
            _hudBuilder.Append("right: frame ").Append(secondFrame).Append(", wait ").Append(secondHold / 100f).Append(" s");
            _hudBuilder.Append(_second.IsTextureFlipbookPlaying(_secondBlink) ? "" : " (stopped)").AppendLine();
            _hudBuilder.Append("right hand: ").Append(_rightHand.Status).Append(", position only").AppendLine();
            _hudBuilder.Append("left hand: ").Append(_leftHand.Status).Append(", whole bone, child entity \"HeldPuppet\"").AppendLine();
            _hudBuilder.Append("right hand, world: ").Append(_rightHandWorld.Status).Append(", rotation and scale of the world, facing sprite");
            _hudText = _hudBuilder.ToString();
        }

        var font = game.FontSystem.GetFont(14);
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
        font.DrawText(spriteBatch, _hudText, new Vector2(10f, 10f), Color.White);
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

        _game?.GameManager.CurrentWorld?.CutsceneDirector.Stop();
        _holdCutscene = null;
        _first = null;
        _second = null;
        _rightHand = null;
        _leftHand = null;
        _rightHandWorld = null;
        _puppet = null;
        _game = null;
    }

    // A child entity under the world-space attachment of the right hand: a sprite that faces the camera, offset in the axes of the world.
    private static void AddHandMarker(Entity parent)
    {
        var assetInfo = AssetCatalog.GetByFileName(MarkerSpriteFileName);
        if (assetInfo == null)
        {
            Logs.WriteWarning($"[TextureFlipbookBoneAttachmentDemo] Sprite asset '{MarkerSpriteFileName}' was not found.");
            return;
        }

        var marker = new StaticSpriteComponent
        {
            SpriteAssetId = assetInfo.Id, Billboard = SpriteBillboardMode.FaceCamera, LocalPosition = MarkerOffset, LocalScale = new Vector3(MarkerScale),
        };
        parent.AddChild(new Entity { Name = "HandMarker", RootComponent = marker, ParentAttachmentName = RightHandWorldAttachment });
    }

    private void HoldAtFrame(SkinnedMeshComponent mesh, int flipbook)
    {
        if (mesh.IsTextureFlipbookPlaying(flipbook) && mesh.GetTextureFlipbookFrame(flipbook) == _holdFrame)
        {
            mesh.StopTextureFlipbook(flipbook);
        }
    }

    private static SkinnedMeshTextureFlipbook CreateBlink(bool autoStart)
    {
        return new SkinnedMeshTextureFlipbook(
            TextureName,
            FaceRegion,
            new[]
            {
                new TextureFlipbookFrame(HalfClosedEyes, 0.06f),
                new TextureFlipbookFrame(ClosedEyes, 0.12f),
                new TextureFlipbookFrame(HalfClosedEyes, 0.06f),
                new TextureFlipbookFrame(OpenEyes, 0.5f),
            },
            TextureFlipbookMode.Loop,
            holdMinSeconds: 0.8f,
            holdMaxSeconds: 2.5f,
            autoStart: autoStart,
            images: new[] { new TextureFlipbookImage(HeldImageName, ClosedEyes) });
    }

    // Built in code so that the demo does not depend on a file: a .cutscene file holds the same data.
    private static CutsceneAsset CreateHoldCutscene()
    {
        return new CutsceneAsset
        {
            Name = "TextureFlipbookHold",
            RootAction = new SequenceCutsceneActionData
            {
                Actions =
                {
                    new WaitCutsceneActionData { Seconds = BeforeHoldSeconds },
                    new SetTextureFlipbookCutsceneActionData { EntityName = FirstEntityName, Texture = TextureName, Image = HeldImageName },
                    new WaitCutsceneActionData { Seconds = HoldSeconds },
                    new SetTextureFlipbookCutsceneActionData { EntityName = FirstEntityName, Texture = TextureName, Play = true },
                    new WaitCutsceneActionData { Seconds = AfterHoldSeconds },
                },
            },
        };
    }

    // A bar 0.6 long that hangs from its origin.
    private static StaticModelComponent CreateBar(GraphicsDevice graphicsDevice, Color color)
    {
        var bar = new StaticModelComponent();
        bar.StaticModel = StaticModel.CreateFromPrimitive(new BoxPrimitive(0.12f, 0.6f, 0.12f));
        bar.StaticModel.Meshes[0].Initialize(graphicsDevice);
        bar.StaticModel.Meshes[0].Material = new LitDiffuseMaterial { DiffuseColor = color };
        bar.LocalPosition = new Vector3(0f, -0.3f, 0f);
        return bar;
    }
}
