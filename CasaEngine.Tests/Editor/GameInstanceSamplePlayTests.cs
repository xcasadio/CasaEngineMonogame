using CasaEngine.Core.Logging;
using CasaEngine.Editor.PlayMode;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.PlayMode;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.GameInstanceSample;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.Audio;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The game instance of Projects/GameInstanceSample, played twice in a row by the editor: nothing of a session stays for the next
/// one. The two worlds have the names of the sample and only the entities its code reads, since a model needs a graphics device.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class GameInstanceSamplePlayTests : IDisposable
{
    private sealed class ErrorLogger : ILogger
    {
        public List<string> Errors { get; } = [];

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) { }
        public void WriteError(string msg) => Errors.Add(msg);
    }

    private const string RedFile = SampleGameInstance.RedWorld + ".world";
    private const string BlueFile = SampleGameInstance.BlueWorld + ".world";

    private readonly string _folder = Directory.CreateTempSubdirectory("casa-sample-play").FullName;
    private readonly string _projectBefore = EngineEnvironment.ProjectPath;
    private readonly string _firstWorldBefore = GameSettings.ProjectSettings.FirstWorldLoaded;
    private readonly ErrorLogger _logger = new();
    private readonly HeadlessGameRig _rig = new(GameplayExecutionPolicies.EditorPreview);
    private readonly RenderView _view = HeadlessGameRig.NewView("World Viewport");
    private readonly EditorPlaySessionController _controller;
    private readonly EditorPlayModeService _service;
    private readonly World _edited;

    public GameInstanceSamplePlayTests()
    {
        Logs.AddLogger(_logger);
        EngineEnvironment.ProjectPath = _folder;
        _rig.Set(typeof(CasaEngineGame), "<UIViewRuntimeFactory>k__BackingField", new GameSessionEndTests.RuntimeFactory());
        _rig.AddServices(new FakeAudioBackend());
        AssetLoaderRegistry.RegisterLoaders(_rig.Assets);
        _rig.Manager.ViewManager.Add(_view);

        string catalog = Path.Combine(_folder, "AssetInfos.json");
        File.WriteAllText(catalog, "{}");
        AssetCatalog.Load(catalog);
        WriteWorld(SampleGameInstance.RedWorld);
        WriteWorld(SampleGameInstance.BlueWorld);
        GameSettings.ProjectSettings.FirstWorldLoaded = RedFile;
        _rig.Manager.SetWorldToLoad(RedFile);
        _rig.UpdateWorld();
        _edited = _rig.Manager.CurrentWorld;
        _view.World = _edited;
        Player(_edited).RootComponent.LocalPosition = new Vector3(5, 0, 0);

        _rig.Context.GameInstanceFactory = () => new SampleGameInstance();
        _controller = new EditorPlaySessionController(() => _rig.Game, NewHost);
        _service = new EditorPlayModeService(_controller);
    }

    public void Dispose()
    {
        Logs.RemoveLogger(_logger);
        GameSettings.ProjectSettings.FirstWorldLoaded = _firstWorldBefore;
        EngineEnvironment.ProjectPath = _projectBefore;
        AssetCatalog.ClearInternal();
        Directory.Delete(_folder, true);
    }

    private EditorGameHost NewHost(GameStartMode mode)
        => new(_rig.Game, _view, mode, _rig.Window, () => true, () => new Rectangle(0, 0, 640, 360), world => _view.World = world);

    private void WriteWorld(string name)
    {
        var camera = new Entity { Name = "camera", RootComponent = new PerspectiveCameraComponent() };
        var player = new Entity { Name = SampleGameInstance.PlayerName, RootComponent = new PerspectiveCameraComponent() };
        var document = new JObject();
        EditorEntityJsonSerializer.SaveWorld(
            new World { Name = name },
            [new EntityReference { AssetId = Guid.Empty, Entity = camera }, new EntityReference { AssetId = Guid.Empty, Entity = player }],
            document);
        var info = new AssetInfo(Guid.NewGuid()) { Name = name, FileName = name + ".world", AssetType = "world" };
        File.WriteAllText(Path.Combine(_folder, info.FileName), document.ToString());
        AssetCatalog.AddInternal(info);
    }

    private static Entity Player(World world) => Assert.Single(world.Entities, entity => entity.Name == SampleGameInstance.PlayerName);

    [Theory]
    [InlineData(GameStartMode.OpenWorld)]
    [InlineData(GameStartMode.FullGame)]
    public void TwoSessionsInARow_StartTheSameWay_FromTheUnsavedWorld(GameStartMode mode)
    {
        var instances = new List<GameInstance>();
        for (int session = 0; session < 2; session++)
        {
            Assert.True(_service.TryStartPlay(new EditorPlayOptions { Mode = mode }));
            _rig.UpdateWorld();

            var instance = Assert.IsType<SampleGameInstance>(_rig.Game.GameInstance);
            instances.Add(instance);
            Assert.Equal(1, instance.EnteredWorlds);
            var red = _rig.Manager.CurrentWorld;
            Assert.Equal(5f, Player(red).RootComponent.LocalPosition.X);
            Assert.Equal(mode == GameStartMode.FullGame ? "Menu" : null, _rig.Manager.ScreenManager.CurrentState);

            _rig.Manager.SetWorldToLoad(BlueFile);
            _rig.UpdateWorld();
            Assert.Equal((2, SampleGameInstance.BlueWorld), (instance.EnteredWorlds, _rig.Manager.CurrentWorld.Name));
            Assert.Empty(red.Entities);

            Assert.True(_service.TryStopPlay());
            Assert.Same(_edited, _rig.Manager.CurrentWorld);
            Assert.Equal(5f, Player(_edited).RootComponent.LocalPosition.X);
            Assert.Null(_rig.Game.GameInstance);
            Assert.Null(_rig.Manager.ScreenManager.CurrentState);
            Assert.Null(_view.Pipeline);
        }

        Assert.NotSame(instances[0], instances[1]);
        Assert.Empty(_logger.Errors);
    }

    [Theory]
    [InlineData(GameStartMode.OpenWorld, SampleGameInstance.RedWorld)]
    [InlineData(GameStartMode.FullGame, SampleGameInstance.BlueWorld)]
    public void TheWorldArgument_ChoosesTheFirstWorldOfTheFullGameOnly(GameStartMode mode, string expected)
    {
        var options = new EditorPlayOptions { Mode = mode, LaunchArguments = [SampleGameInstance.WorldArgument, SampleGameInstance.BlueWorld] };

        Assert.True(_service.TryStartPlay(options));
        _rig.UpdateWorld();

        Assert.Equal(expected, _rig.Manager.CurrentWorld.Name);
        Assert.True(_service.TryStopPlay());
        Assert.Empty(_logger.Errors);
    }
}
