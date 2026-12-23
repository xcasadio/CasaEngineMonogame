using System.Reflection;
using CasaEngine.Core.Logging;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Engine.Input;
using CasaEngine.Engine.Input.Providers;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Gameplay;
using CasaEngine.Framework.Input;
using CasaEngine.Tests.RPGDemo;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Input;

/// <summary>The gameplay actions of each player (ADR-0398): one copy per player, read on the gamepad of that player.</summary>
// Some tests set the global project settings and the asset catalog: serialized collection.
[Collection(ProjectEnvironmentCollection.Name)]
public class PlayerInputMappingsTests
{
    private sealed class Pads : IGamePadStateProvider
    {
        public Buttons[] Held { get; } = new Buttons[4];

        public GamePadState GetState(PlayerIndex playerIndex, GamePadDeadZone gamePadDeadZone)
            => new(Vector2.Zero, Vector2.Zero, 0f, 0f, Held[(int)playerIndex]);
    }

    private sealed class CapturingLogger : ILogger
    {
        public List<string> Warnings { get; } = new();
        public void Write(string message) { }
        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) { }
    }

    private sealed class Rig
    {
        private readonly KeyboardManager _keyboard = new();
        private readonly MouseManager _mouse = new();
        private readonly GamePadManager _gamePads = new();

        public Rig()
        {
            Players = new PlayerInputMappings(Shared);
        }

        public Pads Pads { get; } = new();
        public InputMappingManager Shared { get; } = new();
        public PlayerInputMappings Players { get; }

        public PlayerInput Input(PlayerIndex player)
            => new(new PlayerController { Player = new LocalPlayer { ControllerId = player } }, _keyboard, _mouse, _gamePads, Shared, () => null!, Players);

        public void Step(params Keys[] keys)
        {
            _gamePads.Update(Pads, 1f / 60f);
            _keyboard.Update(new KeyboardState(keys));
            Shared.Update(_keyboard, _mouse, _gamePads);
            Players.Update(_keyboard, _mouse, _gamePads, 1d / 60d);
        }
    }

    private static InputMapping Action(string name, Buttons button, Keys key = Keys.None) => new()
    {
        Name = name,
        KeyButton = new KeyButton(button),
        AlternativeKeyButton = key == Keys.None ? new KeyButton() : new KeyButton(key),
    };

    private static ButtonsMapping Mapping(params (string Name, Buttons Button)[] actions)
    {
        var mapping = new ButtonsMapping { Name = "game" };
        foreach (var (name, button) in actions)
        {
            mapping.Buttons.Add(Action(name, button));
        }

        return mapping;
    }

    [Theory]
    [InlineData(PlayerIndex.One)]
    [InlineData(PlayerIndex.Two)]
    [InlineData(PlayerIndex.Three)]
    [InlineData(PlayerIndex.Four)]
    public void TheSameAction_IsPressedForThePlayerOfThePadOnly(PlayerIndex pressing)
    {
        var rig = new Rig();
        rig.Players.Load(() => Mapping(("Attack", Buttons.A)));
        rig.Pads.Held[(int)pressing] = Buttons.A;

        rig.Step();

        for (var player = PlayerIndex.One; player <= PlayerIndex.Four; player++)
        {
            var state = rig.Input(player).GetButtonState("Attack");
            Assert.Equal(player == pressing, state.IsKeyPressed);
            Assert.Equal(player == pressing, state.IsKeyJustPressed);
        }

        rig.Step();
        Assert.True(rig.Input(pressing).GetButtonState("Attack").IsKeyPressed);
        Assert.False(rig.Input(pressing).GetButtonState("Attack").IsKeyJustPressed);
    }

    [Fact]
    public void WithNoPlayerMapping_EveryPlayerReadsTheSharedList()
    {
        var rig = new Rig();
        rig.Shared.AddInputMapping(Action("Jump", Buttons.B));
        rig.Pads.Held[0] = Buttons.B;

        rig.Step();

        Assert.True(rig.Players.IsEmpty);
        Assert.True(rig.Input(PlayerIndex.One).GetButtonState("Jump").IsKeyPressed);
        Assert.True(rig.Input(PlayerIndex.Two).GetButtonState("Jump").IsKeyPressed);
    }

    [Fact]
    public void AnActionThePlayerMappingDoesNotDeclare_IsReadInTheSharedList_AndAnUnknownOneThrows()
    {
        var rig = new Rig();
        rig.Players.Load(() => Mapping(("Attack", Buttons.A)));
        rig.Shared.AddInputMapping(Action("Jump", Buttons.B));
        rig.Pads.Held[0] = Buttons.B;

        rig.Step();

        Assert.True(rig.Input(PlayerIndex.One).GetButtonState("Jump").IsKeyPressed);
        Assert.Throws<InvalidOperationException>(() => rig.Input(PlayerIndex.One).GetButtonState("Nope"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnActionDeclaredInBoth_IsTheOneOfThePlayer_AndWarnsWhateverTheOrder(bool sharedFirst)
    {
        var logger = new CapturingLogger();
        Logs.AddLogger(logger);
        try
        {
            var rig = new Rig();
            string name = "Attack-" + Guid.NewGuid().ToString("N");
            if (sharedFirst)
            {
                rig.Shared.AddInputMapping(Action(name, Buttons.B));
            }

            rig.Players.Load(() => Mapping((name, Buttons.A), ("Guard", Buttons.X)));

            if (!sharedFirst)
            {
                rig.Shared.AddInputMapping(Action(name, Buttons.B));
            }

            rig.Shared.AddInputMapping(Action("Jump", Buttons.Y));
            Assert.Single(logger.Warnings, warning => warning.Contains(name));
            Assert.DoesNotContain(logger.Warnings, warning => warning.Contains("'Jump'"));

            rig.Pads.Held[0] = Buttons.B;
            rig.Step();
            Assert.False(rig.Input(PlayerIndex.One).GetButtonState(name).IsKeyPressed);

            rig.Pads.Held[0] = Buttons.A;
            rig.Step();
            Assert.True(rig.Input(PlayerIndex.One).GetButtonState(name).IsKeyPressed);
        }
        finally
        {
            var loggers = (List<ILogger>)typeof(Logs).GetField("_loggers", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
            loggers.Remove(logger);
        }
    }

    [Fact]
    public void ALoadThatFails_KeepsTheCopiesHeldBefore()
    {
        var rig = new Rig();
        rig.Players.Load(() => Mapping(("Attack", Buttons.A)));
        var shared = Mapping(("Guard", Buttons.B));

        Assert.Throws<InvalidOperationException>(() => rig.Players.Load(() => shared));
        Assert.Throws<InvalidOperationException>(() => rig.Players.Load(() => null!));

        Assert.True(rig.Players.TryGet(PlayerIndex.Four, "Attack", out var action));
        Assert.Equal(PlayerIndex.Four, action.GamePadNumber);
        Assert.False(rig.Players.TryGet(PlayerIndex.One, "Guard", out _));

        rig.Players.Clear();
        Assert.False(rig.Players.TryGet(PlayerIndex.One, "Attack", out _));
    }

    [Fact]
    public void ADisabledPlayer_ReadsNothing()
    {
        var rig = new Rig();
        rig.Players.Load(() => Mapping(("Attack", Buttons.A)));
        rig.Pads.Held[0] = Buttons.A;
        rig.Step();

        var controller = new PlayerController { IsInputEnable = false };
        var input = new PlayerInput(controller, new KeyboardManager(), new MouseManager(), new GamePadManager(), rig.Shared, () => null!, rig.Players);

        Assert.False(input.GetButtonState("Attack").IsKeyPressed);
    }

    [Fact]
    public void TheInputComponent_UpdatesTheCopies_AndThePublicPlayerInputReadsThem()
    {
        RpgDemoLifecycleRig.CreateWorld(out var component);
        var pads = new Pads();
        component.SetProviders(new NoKeyboard(), new NoMouse(), pads);
        component.PlayerInputMappings.Load(() => Mapping(("Attack", Buttons.A)));
        pads.Held[1] = Buttons.A;

        component.Update(new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(1d / 60d)));

        Assert.True(new PlayerInput(ControllerOf(PlayerIndex.Two), component).GetButtonState("Attack").IsKeyPressed);
        Assert.False(new PlayerInput(ControllerOf(PlayerIndex.One), component).GetButtonState("Attack").IsKeyPressed);
    }

    /// <summary>The project key, read by the game: the copies come from the asset, and an unknown name fails.</summary>
    [Fact]
    public void TheGame_LoadsTheMappingTheProjectNames()
    {
        string directory = Path.Combine(Path.GetTempPath(), "casa-player-mapping-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string? previousProjectPath = EngineEnvironment.ProjectPath;
        try
        {
            EngineEnvironment.ProjectPath = directory;
            EditorAssetCatalogService.Clear();
            var id = Guid.NewGuid();
            var mapping = Mapping(("Attack", Buttons.A));
            Assert.True(EditorAssetJsonSerializer.TrySerialize(mapping, out var document));
            document["id"] = id.ToString();
            File.WriteAllText(Path.Combine(directory, "game.buttonsMapping"), document.ToString());
            EditorAssetCatalogService.Add(new AssetInfo(id) { Name = "game", FileName = "game.buttonsMapping", AssetType = "buttonsmapping" });

            var game = RpgDemoLifecycleRig.CreateWorld(out var component).Game;
            var content = new AssetContentManager();
            AssetLoaderRegistry.RegisterLoaders(content);
            var context = GameSettings.CreateRuntimeContext();
            SetBackingField(game, nameof(CasaEngineGame.AssetContentManager), content);
            SetBackingField(game, nameof(CasaEngineGame.RuntimeContext), context);
            string previousMapping = context.ProjectSettings.PlayerInputMapping;
            try
            {
                context.ProjectSettings.PlayerInputMapping = "game";
                game.LoadPlayerInputMappings();
                Assert.True(component.PlayerInputMappings.TryGet(PlayerIndex.One, "Attack", out var first));
                Assert.True(component.PlayerInputMappings.TryGet(PlayerIndex.Two, "Attack", out var second));
                Assert.NotSame(first, second);
                Assert.Equal(PlayerIndex.Two, second.GamePadNumber);

                context.ProjectSettings.PlayerInputMapping = "absent";
                Assert.Contains("'absent'", Assert.Throws<InvalidOperationException>(game.LoadPlayerInputMappings).Message);

                context.ProjectSettings.PlayerInputMapping = string.Empty;
                game.LoadPlayerInputMappings();
                Assert.True(component.PlayerInputMappings.IsEmpty);
            }
            finally
            {
                context.ProjectSettings.PlayerInputMapping = previousMapping;
            }
        }
        finally
        {
            EditorAssetCatalogService.Clear();
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(directory, recursive: true);
        }
    }

    private static PlayerController ControllerOf(PlayerIndex player) => new() { Player = new LocalPlayer { ControllerId = player } };

    private static void SetBackingField(CasaEngineGame game, string property, object value)
        => typeof(CasaEngineGame).GetField($"<{property}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, value);

    private sealed class NoKeyboard : IKeyboardStateProvider
    {
        public KeyboardState GetState() => default;
    }

    private sealed class NoMouse : IMouseStateProvider
    {
        public MouseState GetState() => default;
    }
}
