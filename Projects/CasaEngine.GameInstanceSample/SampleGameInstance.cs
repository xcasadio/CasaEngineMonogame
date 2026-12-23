using System;
using System.Collections.Generic;
using CasaEngine.Core.Logging;
using CasaEngine.Core.Time;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Gameplay;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.GameInstanceSample;

/// <summary>
/// The game of the sample: the project names this class with <c>GameInstanceClass</c>. The engine creates one object per session,
/// with the launcher as in the play mode of the editor, and it lives across the two worlds: the count of the worlds, the name of
/// the player and the sky are fields of it, never static fields.
/// </summary>
public sealed class SampleGameInstance : GameInstance
{
    public const string RedWorld = "RedWorld";
    public const string BlueWorld = "BlueWorld";
    public const string WorldArgument = "--world";
    public const string PlayerName = "player";

    private const string MenuState = "Menu";
    private const string OptionsState = "Options";
    private const float Speed = 4f;

    private SkyBackgroundViewPipeline _sky;
    private PlayerController _controller;
    private StatusScreen _status;
    private bool _opensMenu;

    /// <summary>The number of worlds entered since the game started: kept when the world changes.</summary>
    public int EnteredWorlds { get; private set; }

    /// <summary>The name typed in the options.</summary>
    public string PlayerDisplayName { get; private set; } = "Player";

    protected override void OnStart(GameInstanceContext context)
    {
        // The world open in the editor is played alone, without the menu.
        _opensMenu = context.StartMode == GameStartMode.FullGame;

        var screens = Game.GameManager.ScreenManager;
        screens.RegisterFactory(MenuState, () => new MenuScreen(
            onPlay: screens.ClearState,
            onOptions: () => screens.TransitionTo(OptionsState),
            onQuit: Game.RequestExit));
        screens.RegisterFactory(OptionsState, () => new OptionsScreen(
            PlayerDisplayName,
            Game.GetDisplaySettings(),
            onNameChanged: Rename,
            onDisplayChanged: settings => Game.ApplyDisplaySettings(settings, persistToProjectSettings: false),
            onBack: () => screens.TransitionTo(MenuState)));

        if (_opensMenu && FindWorldArgument(context.LaunchArguments) is { } world)
        {
            Game.GameManager.SetWorldToLoad(world + ".world");
        }
    }

    /// <summary>The world of <c>--world &lt;name&gt;</c>, or null, with an error in the log when the project has no such world.</summary>
    public static string FindWorldArgument(IReadOnlyList<string> arguments)
    {
        for (int i = 0; i < arguments.Count; i++)
        {
            if (arguments[i] != WorldArgument)
            {
                continue;
            }

            string name = i + 1 < arguments.Count ? arguments[i + 1] : string.Empty;
            if (name is RedWorld or BlueWorld)
            {
                return name;
            }

            Logs.WriteError($"{WorldArgument} takes {RedWorld} or {BlueWorld}, not '{name}': the first world of the project loads.");
            return null;
        }

        return null;
    }

    protected override void OnWorldLoaded(World world)
    {
        EnteredWorlds++;

        // Each world gives views with their default look.
        bool isRed = world.Name == RedWorld;
        _sky ??= new SkyBackgroundViewPipeline(new SkySettings());
        _sky.Sky = new SkySettings
        {
            ZenithColor = isRed ? new Color(74, 30, 44) : new Color(20, 44, 92),
            HorizonColor = isRed ? new Color(226, 150, 104) : new Color(136, 186, 220),
        };
        foreach (var view in Game.GameManager.GameViews)
        {
            view.Pipeline = _sky;
        }

        _controller = new PlayerController { Player = new LocalPlayer { ControllerId = PlayerIndex.One } };
        world.AddPlayerController(_controller);
        if (FindEntity(world, PlayerName) is { } pawn)
        {
            _controller.Possess(pawn);
        }

        _status = null;
        if (_opensMenu)
        {
            // The interface of the view is new too: nothing remains of the screens of the previous world.
            _status = new StatusScreen();
            Game.GameManager.GameViews[0].UIView?.PushScreen(_status);
            ShowStatus();
            if (EnteredWorlds == 1)
            {
                Game.GameManager.ScreenManager.TransitionTo(MenuState);
            }
        }

        Logs.WriteInfo($"Sample: entered '{world.Name}', worlds entered: {EnteredWorlds}.");
    }

    protected override void OnUpdate(FrameTime frameTime)
    {
        var input = _controller?.Input;
        if (input == null || Game.GameManager.ScreenManager.CurrentState != null)
        {
            return;
        }

        if (input.IsKeyJustPressed(Keys.Tab))
        {
            string next = Game.GameManager.CurrentWorld.Name == RedWorld ? BlueWorld : RedWorld;
            Game.GameManager.SetWorldToLoad(next + ".world");
        }
        else if (_opensMenu && input.IsKeyJustPressed(Keys.Escape))
        {
            Game.GameManager.ScreenManager.TransitionTo(MenuState);
        }
        else
        {
            Move(input.IsKeyPressed(Keys.Left), input.IsKeyPressed(Keys.Right), input.IsKeyPressed(Keys.Down), input.IsKeyPressed(Keys.Up), frameTime.DeltaTime);
        }
    }

    protected override void OnShutdown()
    {
        // The engine clears the world, the screens and the views. The start may have failed: nothing here needs it.
        _controller = null;
        _status = null;
        _sky?.Dispose();
        _sky = null;
        Logs.WriteInfo($"Sample: shut down after {EnteredWorlds} worlds.");
    }

    private void Move(bool left, bool right, bool down, bool up, float elapsed)
    {
        if (_controller.Pawn?.RootComponent is not { } root)
        {
            return;
        }

        var direction = new Vector3((right ? 1f : 0f) - (left ? 1f : 0f), (up ? 1f : 0f) - (down ? 1f : 0f), 0f);
        if (direction != Vector3.Zero)
        {
            root.LocalPosition += direction * (Speed * elapsed);
        }
    }

    private void Rename(string name)
    {
        PlayerDisplayName = name;
        ShowStatus();
    }

    private void ShowStatus()
        => _status?.Show($"{PlayerDisplayName} - {Game.GameManager.CurrentWorld.Name} - worlds entered: {EnteredWorlds} - arrows: move, Tab: other world, Esc: menu");

    private static Entity FindEntity(World world, string name)
    {
        foreach (var entity in world.Entities)
        {
            if (entity.Name == name)
            {
                return entity;
            }
        }

        return null;
    }
}
