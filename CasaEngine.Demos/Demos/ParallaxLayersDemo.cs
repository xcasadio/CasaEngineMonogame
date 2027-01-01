using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using EngineTexture = CasaEngine.Framework.Assets.Textures.Texture;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// Parallax layers (ADR-0612): four static sprites that carry a <see cref="ParallaxLayerComponent"/>, and one that does not. The sky
/// stays in front of the view and scrolls alone, the hills keep 0.3 of the movement of the camera, a mist added to the picture
/// does not move at all, and the bushes of the foreground move faster than the world. The ground and the turning boxes are ordinary:
/// the boxes stand between the hills and the bushes.
/// <para/>
/// The camera travels from left to right and back, first in 2D, then in perspective with a shifted picture
/// (<see cref="PerspectiveCameraComponent.PictureOffset"/>): the layers fill the view in both. A cutscene slows the sky down to a
/// stop, shakes the perspective camera, then starts the sky again: the shake moves the layers as it moves the boxes.
/// <para/>
/// <c>CASAENGINE_PARALLAX_LAYERS_DEMO_CAMERA</c> (<c>2D</c> or <c>Perspective</c>) keeps one camera, for a capture.
/// </summary>
public sealed class ParallaxLayersDemo : Demo
{
    private const string CameraVariable = "CASAENGINE_PARALLAX_LAYERS_DEMO_CAMERA";
    private const string SkyName = "ParallaxSky";
    private const string PerspectiveCameraName = "ParallaxPerspectiveCamera";

    // The world is in pixels of the pictures. The cameras show 240 of them in height, at any window size.
    private const int ViewHeight = 240;
    private const int PictureWidth = 256;
    private const float TravelHalfWidth = 420f;
    private const float BoxSpacing = 300f;
    private const float TravelSeconds = 14f;
    private const float SkySpeed = -24f;

    // The cutscene, in seconds: the sky slows down, stays still while the camera shakes, and starts again.
    private const float SkyStopsAt = 3f;
    private const float SkyChangeSeconds = 1.5f;
    private const float ShakeSeconds = 1.5f;
    private const float CutsceneSeconds = 9f;

    // The eye of the perspective camera sees the same height of the plane z = 0 as the 2D camera.
    private const float FieldOfView = MathHelper.PiOver4;
    private static readonly float EyeDistance = ViewHeight * 0.5f / MathF.Tan(FieldOfView * 0.5f);

    private readonly StringBuilder _hudText = new(256);
    private readonly List<IDisposable> _pictures = new();
    private CasaEngineGame _game;
    private World _world;
    private CutsceneDirector _director;
    private CutsceneAsset _cutscene;
    private Camera2dComponent _camera2d;
    private PerspectiveCameraComponent _perspective;
    private ParallaxLayerComponent _sky;
    private readonly List<StaticModelComponent> _boxes = new();
    private double _seconds;
    private bool _usesPerspective;
    private bool _keepsCamera;
    private bool _startPending;

    public override string Title => "Parallax layers";

    public override string Description =>
        "Static sprites that follow the camera by a share of its movement, scroll alone and repeat over the whole view, in 2D and in " +
        "perspective, around ordinary models.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("2D or perspective camera", "CameraOccluder.Mode"),
        DemoControl.ForActions("restart the cutscene", "Cutscene.Restart"),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "The sky keeps nothing of the movement of the camera (share 0) and scrolls alone.",
        "The hills keep 0.3 of it: they look far. The bushes keep 1.5: they look near. The ground and the boxes are ordinary.",
        "The mist is added to the picture and does not move at all on the screen.",
        "Resize the window: each repeated layer still covers the whole width.",
        "The cutscene stops the sky softly, then shakes the perspective camera: the layers shake with the scene, and the sky starts again.",
    };

    public override string DocumentationPath => "docs/engine/parallax-layers.md";

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        _world = game.GameManager.CurrentWorld;
        ReadCameraVariable();

        // From the back to the front. The pictures are drawn in code, so that the demo needs no file.
        AddLayer(SkyName, CreateSky(), new Vector3(0f, 0f, -60f), SpriteBlendMode.Opaque, _sky = new ParallaxLayerComponent
        {
            ViewShare = Vector2.Zero,
            ScrollSpeed = new Vector2(SkySpeed, 0f),
            RepeatSize = new Vector2(PictureWidth, 0f),
        }, scale: 1.5f);
        AddLayer("ParallaxHills", CreateHills(), new Vector3(0f, -24f, -40f), SpriteBlendMode.AlphaBlend, new ParallaxLayerComponent
        {
            ViewShare = new Vector2(0.3f, 1f),
            RepeatSize = new Vector2(PictureWidth, 0f),
        });
        AddLayer("Ground", CreateGround(), new Vector3(0f, -124f, 0f), SpriteBlendMode.Opaque, new ParallaxLayerComponent
        {
            // A share of 1 is the movement of the world: this layer is only repeated.
            RepeatSize = new Vector2(PictureWidth, 0f),
        });
        AddLayer("ParallaxMist", CreateMist(), new Vector3(0f, -30f, 30f), SpriteBlendMode.Additive, new ParallaxLayerComponent
        {
            ViewShare = Vector2.Zero,
            RepeatSize = new Vector2(PictureWidth, 0f),
        });
        AddLayer("ParallaxBushes", CreateBushes(), new Vector3(0f, -128f, 40f), SpriteBlendMode.AlphaBlend, new ParallaxLayerComponent
        {
            ViewShare = new Vector2(1.5f, 1f),
            RepeatSize = new Vector2(PictureWidth, 0f),
        });

        // One box at least is in the view all along the travel.
        for (int index = -1; index <= 1; index++)
        {
            var box = new StaticModelComponent { StaticModel = StaticModel.CreateFromPrimitive(new BoxPrimitive(44f, 44f, 44f)) };
            box.StaticModel.Meshes[0].Initialize(game.GraphicsDevice);
            box.StaticModel.Meshes[0].Material = new LitDiffuseMaterial { DiffuseColor = new Color(230, 120, 60) };
            box.LocalPosition = new Vector3(index * BoxSpacing, -46f, 0f);
            _boxes.Add(box);
            _world.AddEntity(new Entity { Name = "Box", RootComponent = box });
        }

        // On the clock of the world: a speed that changes over a duration follows it, and a director the game advances refuses it.
        _director = _world.RuntimeSystems.CreateCutsceneDirector();
        _cutscene = CreateCutscene();
        _startPending = true;
    }

    // Both cameras are in the world; the view shows one of them. The shake of the cutscene is asked of the perspective one.
    public override CameraComponent CreateCamera(CasaEngineGame game)
    {
        _camera2d = new Camera2dComponent();
        _perspective = new PerspectiveCameraComponent
        {
            FieldOfView = FieldOfView,
            FarPlane = 2000f,
            NearPlane = 10f,

            // The axis of the camera is drawn above and to the left of the middle: the layers are placed from the middle.
            PictureOffset = new Vector2(-0.12f, -0.08f),
        };
        AddCamera("Parallax2dCamera", _camera2d);
        AddCamera(PerspectiveCameraName, _perspective);
        PlaceCameras();
        return _usesPerspective ? _perspective : _camera2d;

        void AddCamera(string name, CameraComponent camera)
        {
            var entity = new Entity { Name = name, RootComponent = camera };
            entity.Initialize();
            game.GameManager.CurrentWorld.AddEntity(entity);
        }
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        // The demo places both cameras at each update. The view starts on the first camera of the world.
        ShowCamera(_usesPerspective);
    }

    public override void OnScreenResized(CasaEngineGame game, int width, int height)
    {
        _camera2d?.OnScreenResized(width, height);
        _perspective?.OnScreenResized(width, height);
    }

    public override void Update(GameTime gameTime)
    {
        if (_director == null || _perspective?.Owner?.World == null)
        {
            return;
        }

        if (_startPending)
        {
            _startPending = false;
            _director.Play(_cutscene);
        }

        if (DemoInput.WasPressed(_game, "CameraOccluder.Mode"))
        {
            _keepsCamera = true;
            ShowCamera(!_usesPerspective);
        }

        if (DemoInput.WasPressed(_game, "Cutscene.Restart"))
        {
            Restart();
        }

        Advance(gameTime.ElapsedGameTime.TotalSeconds);
    }

    public override void PostDraw(CasaEngineGame game, GameTime gameTime)
    {
        SpriteBatch spriteBatch = game.Renderer2DComponent?.SpriteBatch;
        if (spriteBatch == null || _sky == null)
        {
            return;
        }

        _hudText.Clear();
        _hudText.Append(_usesPerspective ? "perspective camera, shifted picture" : "2D camera").Append(", x ")
            .AppendLine(CameraX().ToString("0", CultureInfo.InvariantCulture));
        _hudText.Append("sky: share 0, speed ").AppendLine(_sky.ScrollSpeed.X.ToString("0.0", CultureInfo.InvariantCulture));
        _hudText.Append("hills: share 0.3   boxes and ground: 1   mist: 0   bushes: 1.5");

        var font = game.FontSystem.GetFont(14);
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
        font.DrawText(spriteBatch, _hudText.ToString(), new Vector2(10f, 10f), Color.Black);
        spriteBatch.End();
    }

    public override void Clean()
    {
        // The world is cleared before Clean: the director stays registered and is released here.
        if (_director != null)
        {
            _director.Stop();
            _world?.RuntimeSystems.ReleaseCutsceneDirector(_director);
        }

        for (int index = 0; index < _pictures.Count; index++)
        {
            _pictures[index].Dispose();
        }

        _pictures.Clear();
        _director = null;
        _cutscene = null;
        _camera2d = null;
        _perspective = null;
        _sky = null;
        _boxes.Clear();
        _world = null;
        _game = null;
        _seconds = 0d;
        _usesPerspective = false;
        _keepsCamera = false;
        _startPending = false;
    }

    private float CameraX() => MathF.Sin((float)(_seconds % TravelSeconds) / TravelSeconds * MathHelper.TwoPi) * TravelHalfWidth;

    private void PlaceCameras()
    {
        float x = CameraX();
        _camera2d.CentreOn(new Vector3(x, 0f, 0f));
        _camera2d.Zoom = Math.Max(1, _game.GraphicsDevice.PresentationParameters.BackBufferHeight) / (float)ViewHeight;
        _perspective.SetPositionAndTarget(new Vector3(x, 0f, EyeDistance), new Vector3(x, 0f, 0f));
    }

    private void Advance(double elapsed)
    {
        _seconds += elapsed;
        if (!_director.IsPlaying)
        {
            // One cutscene in 2D, the next one in perspective, unless a camera was chosen.
            if (!_keepsCamera)
            {
                ShowCamera(!_usesPerspective);
            }

            _director.Play(_cutscene);
        }

        Quaternion orientation = Quaternion.CreateFromYawPitchRoll((float)_seconds * 0.8f, 0.4f, 0f);
        for (int index = 0; index < _boxes.Count; index++)
        {
            _boxes[index].LocalOrientation = orientation;
        }

        PlaceCameras();
    }

    private void Restart()
    {
        _director.Stop();
        _sky.ScrollSpeed = new Vector2(SkySpeed, 0f);
        _director.Play(_cutscene);
    }

    private void ShowCamera(bool perspective)
    {
        _usesPerspective = perspective;
        var view = _game.GameManager.ViewManager.ActiveView;
        if (view != null)
        {
            view.Camera = perspective ? _perspective : _camera2d;
        }
    }

    private static CutsceneAsset CreateCutscene()
    {
        var stop = new ScrollLayerCutsceneActionData { EntityName = SkyName, Speed = Vector2.Zero, Duration = SkyChangeSeconds };
        var start = new ScrollLayerCutsceneActionData { EntityName = SkyName, Speed = new Vector2(SkySpeed, 0f), Duration = SkyChangeSeconds };
        var shake = new CameraShakeCutsceneActionData
        {
            EntityName = PerspectiveCameraName,
            Seconds = ShakeSeconds,
            PositionAmplitude = new Vector3(5f, 7f, 0f),
            RotationAmplitudeDegrees = new Vector3(0f, 0f, 1.5f),
            Frequency = 9f,
            Seed = 3,
            FadeOutSeconds = 0.5f,
        };

        return new CutsceneAsset
        {
            Name = "ParallaxLayers",
            RootAction = new SequenceCutsceneActionData
            {
                Actions =
                {
                    new WaitCutsceneActionData { Seconds = SkyStopsAt },
                    // The change of speed does not hold the sequence: the shake waits for the sky to be still.
                    stop,
                    new WaitCutsceneActionData { Seconds = SkyChangeSeconds },
                    shake,
                    start,
                    new WaitCutsceneActionData { Seconds = CutsceneSeconds - SkyStopsAt - SkyChangeSeconds - ShakeSeconds },
                },
            },
        };
    }

    private void AddLayer(string name, Texture2D picture, Vector3 position, SpriteBlendMode blendMode, ParallaxLayerComponent layer, float scale = 1f)
    {
        // A sprite names its data by asset id, and the data its sheet: the three are given to the asset manager by hand.
        var assets = _game.AssetContentManager;
        Guid pictureId = Guid.NewGuid();
        Guid sheetId = Guid.NewGuid();
        Guid spriteId = Guid.NewGuid();
        _pictures.Add(assets.Register(pictureId, picture));
        _pictures.Add(assets.Register(sheetId, new EngineTexture(pictureId, _game.GraphicsDevice)));
        _pictures.Add(assets.Register(spriteId, new SpriteData
        {
            SpriteSheetAssetId = sheetId,
            PositionInTexture = picture.Bounds,
            Origin = new Point(picture.Width / 2, picture.Height / 2),
        }));

        // The repeat distance is in world units: it follows the scale that the demo gives to the picture.
        layer.RepeatSize *= scale;
        var sprite = new StaticSpriteComponent
        {
            SpriteAssetId = spriteId,
            BlendMode = blendMode,
            LocalPosition = position,
            LocalScale = new Vector3(scale, scale, 1f),
        };
        var entity = new Entity { Name = name, RootComponent = sprite };
        entity.AddComponent(layer);
        _world.AddEntity(entity);
    }

    // ---- The pictures: each one closes on itself from one side to the other ----

    private Texture2D CreateSky() => CreatePicture(ViewHeight, (x, y) =>
    {
        Color sky = Color.Lerp(new Color(70, 130, 210), new Color(200, 225, 245), y / (float)ViewHeight);
        bool cloud = IsInEllipse(x, y, 60, 70, 34, 9) || IsInEllipse(x, y, 84, 63, 22, 9) || IsInEllipse(x, y, 190, 105, 40, 10)
            || IsInEllipse(x, y, 168, 98, 20, 9);
        return cloud ? Color.Lerp(sky, Color.White, 0.8f) : sky;
    });

    private Texture2D CreateHills() => CreatePicture(150, (x, y) =>
    {
        float angle = x / (float)PictureWidth * MathHelper.TwoPi;
        float ridge = 46f - MathF.Sin(angle * 2f) * 22f - MathF.Sin(angle * 5f) * 9f;
        return y < ridge ? Color.Transparent : Color.Lerp(new Color(95, 130, 165), new Color(120, 160, 150), y / 150f);
    });

    private Texture2D CreateGround() => CreatePicture(112, (x, y) =>
        y < 4 ? new Color(70, 120, 60) : (x / 32 + y / 14) % 2 == 0 ? new Color(150, 115, 80) : new Color(135, 100, 70));

    private Texture2D CreateMist() => CreatePicture(80, (x, y) =>
    {
        float height = 1f - MathF.Abs(y - 40f) / 40f;
        float wave = 0.75f + 0.25f * MathF.Sin(x / (float)PictureWidth * MathHelper.TwoPi * 3f);
        int value = (int)(70f * height * wave);
        return new Color(value, value, value, 255);
    });

    // Under their widest row, the bushes go straight down, below the view.
    private Texture2D CreateBushes() => CreatePicture(96, (x, y) =>
    {
        int row = Math.Min(y, 44);
        return IsInEllipse(x, row, 40, 44, 38, 30) || IsInEllipse(x, row, 84, 44, 26, 18) || IsInEllipse(x, row, 190, 44, 22, 14)
            ? Color.Lerp(new Color(40, 95, 45), new Color(20, 55, 30), row / 44f)
            : Color.Transparent;
    });

    private static bool IsInEllipse(int x, int y, int centreX, int centreY, int radiusX, int radiusY)
    {
        float dx = (x - centreX) / (float)radiusX;
        float dy = (y - centreY) / (float)radiusY;
        return dx * dx + dy * dy < 1f;
    }

    private Texture2D CreatePicture(int height, Func<int, int, Color> texel)
    {
        var pixels = new Color[PictureWidth * height];
        for (int index = 0; index < pixels.Length; index++)
        {
            pixels[index] = texel(index % PictureWidth, index / PictureWidth);
        }

        var picture = new Texture2D(_game.GraphicsDevice, PictureWidth, height, false, SurfaceFormat.Color);
        picture.SetData(pixels);
        return picture;
    }

    private void ReadCameraVariable()
    {
        string camera = Environment.GetEnvironmentVariable(CameraVariable);
        if (string.IsNullOrWhiteSpace(camera))
        {
            return;
        }

        _usesPerspective = string.Equals(camera, "Perspective", StringComparison.OrdinalIgnoreCase);
        _keepsCamera = _usesPerspective || string.Equals(camera, "2D", StringComparison.OrdinalIgnoreCase);
        if (!_keepsCamera)
        {
            Logs.WriteWarning($"[ParallaxLayersDemo] {CameraVariable} '{camera}' is not 2D or Perspective; the camera changes.");
        }
    }
}
