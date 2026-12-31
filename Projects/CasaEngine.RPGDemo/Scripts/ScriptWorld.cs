using System.IO;
using System.Linq;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Environment;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scripting;
using CasaEngine.Framework.Scene.World;
using CasaEngine.RPGDemo.Controllers;
using CasaEngine.RPGDemo.Scripts.Screens;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.RPGDemo.Scripts;

public class ScriptWorld : GameplayProxy
{
    private Character _playerCharacter;
    private World     _world;
    private MainHUDScreen?  _mainHudScreen;
    private GameOverScreen? _gameOverScreen;
    private bool      _gameOverShown;
    private Camera2dComponent _camera;
    private Follow2dCameraComponent _cameraFollow;
    private BoundingBox _mapBounds;
    private Point       _viewSize;

    public override void InitializeWithWorld(World world)
    {
        _world = world;
    }

    public override void Update(float elapsedTime)
    {
        BoundCameraToMap();

        if (_playerCharacter.IsDead && !_gameOverShown)
        {
            _gameOverShown = true;
            _gameOverScreen = new GameOverScreen(_world.Game.AssetContentManager, () =>
            {
                _world.Game.GameManager.SetWorldToLoad("TitleScreenWorld.world");
            });
            _world.Game.GameManager.ScreenManager.PushScreenToActiveView(_gameOverScreen);
        }
    }

    public override void Draw()
    {
    }

    public override void OnHit(Collision collision)
    {
    }

    public override void OnHitEnded(Collision collision)
    {
    }

    public override void OnBeginPlay(World world)
    {
        var camera = world.Entities.First(x => x.Name == "camera");
        _camera = camera.GetComponent<Camera2dComponent>();
        // A camera between two pixels draws seams between the tiles.
        _camera.PixelSnap = true;
        _mapBounds = world.Entities.First(x => x.Name == "tileMap").GetComponent<TileMapComponent>().GetBoundingBox();

        // Get player character reference
        var entity       = world.Game.GameManager.CurrentWorld.Entities.First(x => x.Name == "character_link");
        var scriptPlayer = entity.GameplayProxy as ScriptPlayer;
        _playerCharacter = scriptPlayer.Character;

        _cameraFollow = new Follow2dCameraComponent { Target = entity };
        camera.AddComponent(_cameraFollow);
        _viewSize = Point.Zero;
        BoundCameraToMap();

        // Get UI view for this render view.
        if (world.Game.GameManager.ViewManager.GetActiveUIView() == null) return;

        // Load portrait texture (falls back gracefully if missing)
        Texture2D? portrait = null;
        try
        {
            var portraitPath = Path.Combine(EngineEnvironment.ProjectPath,
                "Screens", "MainHUD", "MainHUD.png");
            if (File.Exists(portraitPath))
                portrait = Texture2D.FromFile(world.Game.GraphicsDevice, portraitPath);
        }
        catch { /* portrait is optional */ }

        float GetHPPercent() => _playerCharacter.HPMax > 0
            ? ((float)_playerCharacter.HP / _playerCharacter.HPMax) * 100f
            : 0f;

        _mainHudScreen = new MainHUDScreen(world.Game.AssetContentManager, portrait, GetHPPercent);
        world.Game.GameManager.ScreenManager.PushScreenToActiveView(_mainHudScreen);
    }

    public override void OnEndPlay(World world)
    {
        if (_gameOverScreen != null)
        {
            world.Game.GameManager.ScreenManager.RemoveScreenFromActiveView(_gameOverScreen);
            _gameOverScreen.Dispose();
        }

        if (_mainHudScreen != null)
        {
            world.Game.GameManager.ScreenManager.RemoveScreenFromActiveView(_mainHudScreen);
            _mainHudScreen.Dispose();
        }

        _cameraFollow?.Owner?.RemoveComponent(_cameraFollow);

        _gameOverScreen = null;
        _mainHudScreen = null;
        _cameraFollow = null;
        _camera = null;
    }

    // The limits depend on the size of the view the camera draws into, which follows the window.
    private void BoundCameraToMap()
    {
        if (_cameraFollow == null)
        {
            return;
        }

        var viewport = _camera.Viewport;
        if (viewport.Width == _viewSize.X && viewport.Height == _viewSize.Y)
        {
            return;
        }

        _viewSize = new Point(viewport.Width, viewport.Height);
        _cameraFollow.Limits = MapCameraLimits.Compute(_mapBounds, viewport.Width / _camera.Zoom, viewport.Height / _camera.Zoom);
    }

    public override IGameplayProxy Clone()
    {
        return new ScriptWorld();
    }
}