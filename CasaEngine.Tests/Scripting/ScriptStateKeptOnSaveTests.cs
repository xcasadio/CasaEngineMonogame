using CasaEngine.Core.Logging;
using CasaEngine.Editor;
using CasaEngine.Editor.Extensibility;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.PlayMode;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scripting;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Scripting;

/// <summary>The empty callbacks of the scripts below, public and top level so that the engine creates them by name.</summary>
public abstract class SavedStateScript : GameplayProxy
{
    public override IGameplayProxy Clone() => (IGameplayProxy)Activator.CreateInstance(GetType())!;
    public override void InitializeWithWorld(World world) { }
    public override void Update(float elapsedTime) { }
    public override void Draw() { }
    public override void OnHit(Collision collision) { }
    public override void OnHitEnded(Collision collision) { }
    public override void OnBeginPlay(World world) { }
    public override void OnEndPlay(World world) { }
}

/// <summary>Needs <c>speed</c> to load and has no <c>Save</c>.</summary>
public class SpeedReaderScript : SavedStateScript
{
    public int Speed { get; private set; }

    public override void Load(JObject element)
    {
        base.Load(element);
        Speed = (int)(element["speed"] ?? throw new InvalidDataException("speed is missing"))!;
    }
}

/// <summary>Another class, which only records whether it was given a state.</summary>
public class StateRecorderScript : SavedStateScript
{
    public JObject? Received { get; private set; }

    public override void Load(JObject element) => Received = element;
}

/// <summary>Writes into the node it is given.</summary>
public class NodeChangingScript : SavedStateScript
{
    public override void Load(JObject element)
    {
        base.Load(element);
        element["speed"] = 99;
        ((JObject)element["nested"]!)["added"] = true;
    }
}

/// <summary>Writes a dictionary, a list whose elements lose their <c>note</c>, and a key that had another name.</summary>
public class InventoryScript : SavedStateScript
{
    public Dictionary<string, int> Items { get; } = new();
    public List<string> Slots { get; } = new();
    public int Gold { get; set; }

    public override void Load(JObject element)
    {
        base.Load(element);
        foreach (var item in (JObject?)element["items"] ?? new JObject())
        {
            Items[item.Key] = (int)item.Value!;
        }

        Slots.AddRange(((JArray?)element["slots"] ?? new JArray()).Select(slot => (string)slot["name"]!));
        // The new name first: the old key stays in the file until someone removes it.
        Gold = (int?)(element["gold"] ?? element["coins"]) ?? 0;
    }

    public override void Save(JObject element)
    {
        base.Save(element);
        element["items"] = JObject.FromObject(Items);
        element["slots"] = new JArray(Slots.Select(name => new JObject { ["name"] = name }));
        element["gold"] = Gold;
    }
}

public class FailingSaveScript : SavedStateScript
{
    public override void Save(JObject element) => throw new NotSupportedException("no state today");
}

public class LoggedOnceScript : SavedStateScript
{
}

/// <summary>What the editor saves of a script whose <c>Save</c> does not write all it was given (ADR-0543).</summary>
public class ScriptStateKeptOnSaveTests
{
    private const string State = "{'id':'33333333-3333-3333-3333-333333333333','name':'s','speed':7,'nested':{'a':1}}";

    [Fact]
    public void AnEntityScript_KeepsWhatItDoesNotWrite_AndLoadsAgain()
    {
        var entity = Create<SpeedReaderScript>(State);

        var saved = Save(entity);
        Assert.True(JToken.DeepEquals(Parse(State), saved["script"]), Text(saved["script"]));

        var reopened = Open(saved);
        Assert.Equal(7, ((SpeedReaderScript)reopened.GameplayProxy).Speed);
        Assert.Equal(Text(saved), Text(Save(reopened)));
    }

    [Fact]
    public void AWorldScript_KeepsWhatItDoesNotWrite_AndLoadsAgain()
    {
        var saved = Save(CreateWorld<SpeedReaderScript>(State));
        Assert.True(JToken.DeepEquals(Parse(State), saved["script"]), Text(saved["script"]));

        var reopened = OpenWorld(saved);
        Assert.Equal(7, ((SpeedReaderScript)reopened.GameplayProxy).Speed);
        Assert.Equal(Text(saved), Text(Save(reopened)));
    }

    [Fact]
    public void WhatTheScriptWritesWins_AndNestedObjectsAreCompleted()
    {
        var entity = Create<InventoryScript>("{'gold':5,'items':{'sword':1},'other':{'x':1}}");
        ((InventoryScript)entity.GameplayProxy).Gold = 9;
        ((InventoryScript)entity.GameplayProxy).Items["sword"] = 2;

        var script = Save(entity)["script"]!;

        Assert.Equal(9, (int)script["gold"]!);
        Assert.Equal(2, (int)script["items"]!["sword"]!);
        Assert.Equal(1, (int)script["other"]!["x"]!);
    }

    [Fact]
    public void ACopyOfAnEntity_KeepsTheState()
    {
        var copy = Create<SpeedReaderScript>(State).Clone();

        Assert.Equal(7, (int?)Save(copy)["script"]!["speed"]);
        Assert.Equal(7, ((SpeedReaderScript)Open(Save(copy)).GameplayProxy).Speed);
    }

    [Fact]
    public void AScriptThatChangesTheNodeItIsGiven_ChangesNeitherTheFileNorACopy()
    {
        var entity = new Entity();
        entity.Load(Document<NodeChangingScript>(State));
        var copyMadeBefore = entity.Clone();
        entity.Initialize();
        var copyMadeAfter = entity.Clone();

        foreach (var saved in new[] { entity, copyMadeBefore, copyMadeAfter }.Select(Save))
        {
            Assert.Equal(7, (int)saved["script"]!["speed"]!);
            Assert.Equal("{\"a\":1}", Text(saved["script"]!["nested"]));
        }

        var world = CreateWorld<NodeChangingScript>(State);
        Assert.Equal(7, (int)Save(world)["script"]!["speed"]!);
    }

    // A limit written in the guide: nothing tells a removed entry from a key the script does not write.
    [Fact]
    public void AnEntryTheScriptRemovesFromADictionary_ComesBack()
    {
        var entity = Create<InventoryScript>("{'items':{'sword':1,'shield':1}}");
        ((InventoryScript)entity.GameplayProxy).Items.Remove("shield");

        Assert.Equal("{\"sword\":1,\"shield\":1}", Text(Save(entity)["script"]!["items"]));
    }

    // A limit written in the guide: a list belongs to the script, and the log names what it leaves out.
    [Fact]
    public void AKeyInAListElement_IsNotKept_AndIsNamedInTheLog()
    {
        var entity = Create<InventoryScript>("{'slots':[{'name':'left','note':'mine'},{'name':'right'}]}");

        JObject saved = null!;
        var warnings = Warnings(() => saved = Save(entity));

        Assert.Equal("[{\"name\":\"left\"},{\"name\":\"right\"}]", Text(saved["script"]!["slots"]));
        string warning = Assert.Single(warnings, text => text.Contains("slots[].note"));
        Assert.Contains(typeof(InventoryScript).FullName!, warning);
        Assert.Contains("not kept", warning);
    }

    [Fact]
    public void AnEmptiedList_IsTheChoiceOfTheScript_AndIsNotReported()
    {
        var entity = Create<InventoryScript>("{'slots':[{'name':'left','emptied_note':'mine'}]}");
        ((InventoryScript)entity.GameplayProxy).Slots.Clear();

        Assert.DoesNotContain(Warnings(() => Save(entity)), text => text.Contains("emptied_note"));
    }

    [Fact]
    public void ARenamedKey_IsReadByItsNewName_AndTheOldKeyStays()
    {
        var entity = Create<InventoryScript>("{'coins':5}");
        ((InventoryScript)entity.GameplayProxy).Gold = 9;

        var saved = Save(entity);

        Assert.Equal(5, (int)saved["script"]!["coins"]!);
        Assert.Equal(9, ((InventoryScript)Open(saved).GameplayProxy).Gold);
    }

    [Fact]
    public void AnotherClass_DoesNotGetTheState_AndUndoingTheChangeGivesItBack()
    {
        var entity = Create<SpeedReaderScript>(State);
        var world = CreateWorld<SpeedReaderScript>(State);

        entity.GameplayProxyClassName = typeof(StateRecorderScript).FullName;
        world.GameplayProxyClassName = typeof(StateRecorderScript).FullName;

        Assert.Null(Save(entity)["script"]);
        Assert.Null(Save(world)["script"]);

        // The new script is created on the next initialized instance: a copy, or the world opened again.
        var copy = entity.Clone();
        copy.Initialize();
        Assert.Null(Assert.IsType<StateRecorderScript>(copy.GameplayProxy).Received);
        Assert.Null(Save(copy)["script"]!["speed"]);
        world.CreateGameplayProxy();
        Assert.Null(Assert.IsType<StateRecorderScript>(world.GameplayProxy).Received);

        entity.GameplayProxyClassName = typeof(SpeedReaderScript).FullName;
        world.GameplayProxyClassName = typeof(SpeedReaderScript).FullName;

        Assert.Equal(7, (int)Save(entity)["script"]!["speed"]!);
        Assert.Equal(7, (int)Save(world)["script"]!["speed"]!);
    }

    [Fact]
    public void AMissingClass_KeepsItsState_UntilAnotherClassIsChosen()
    {
        var entity = new Entity();
        var document = Document<SpeedReaderScript>(State);
        document["script_class_name"] = "Gone.Script";
        entity.Load(document);

        Assert.True(JToken.DeepEquals(Parse(State), Save(entity)["script"]));

        entity.GameplayProxyClassName = typeof(StateRecorderScript).FullName;
        Assert.Null(Save(entity)["script"]);
    }

    [Fact]
    public void AnExceptionInSave_RefusesTheSave_AndNamesTheScript()
    {
        var entity = Create<FailingSaveScript>("{}");
        var world = CreateWorld<FailingSaveScript>("{}");
        var refusals = new List<string>();

        Assert.False(GameEditor.TryPersistWorld(() => Save(world) != null, refusals.Add));
        Assert.False(GameEditor.TryPersistWorld(() => Save(entity) != null, refusals.Add));

        Assert.Equal(2, refusals.Count);
        Assert.All(refusals, refusal =>
        {
            Assert.Contains(typeof(FailingSaveScript).FullName!, refusal);
            Assert.Contains("no state today", refusal);
        });
        Assert.Contains("world 'W'", refusals[0]);
        Assert.Contains("entity 'E'", refusals[1]);
    }

    [Fact]
    public void AKeptKey_IsNamedOnceInTheLog()
    {
        var first = Create<LoggedOnceScript>("{'speed':7}");
        var second = Create<LoggedOnceScript>("{'speed':8}");

        var warnings = Warnings(() =>
        {
            Save(first);
            Save(first);
            Save(second);
        });

        string warning = Assert.Single(warnings, text => text.Contains(typeof(LoggedOnceScript).FullName!));
        Assert.Contains("'speed'", warning);
    }

    [Fact]
    public void ThePlayCopy_AndACodeReload_GiveTheSameState()
    {
        var world = CreateWorld<SpeedReaderScript>(State);
        string saved = Text(Save(world));

        var play = EditorWorldPlaySnapshot.CreatePlayWorld(world);
        play.CreateGameplayProxy();
        Assert.Equal(7, ((SpeedReaderScript)play.GameplayProxy).Speed);

        World reloaded = null!;
        var keeper = new ReloadedWorldKeeper();
        keeper.Capture(world);
        Assert.Null(keeper.TryRestore(opened => { opened.CreateGameplayProxy(); reloaded = opened; }, () => new World()));
        Assert.Equal(saved, Text(Save(reloaded)));
    }

    // The editor captures the state of a referenced entity after its script was created: at the opening of a world
    // (World.LoadContent) and when an asset is placed.
    [Theory]
    [InlineData(State)]
    [InlineData(null)]
    public void AWorldWithAReferenceToAScriptedEntity_IsSaved(string? state)
    {
        var entity = new Entity();
        var document = Document<SpeedReaderScript>(state ?? "{}");
        if (state == null)
        {
            document.Remove("script");
        }

        entity.Load(document);
        var reference = new EntityReference { AssetId = Guid.NewGuid(), Name = "E" };
        typeof(EntityReference).GetProperty(nameof(EntityReference.Entity))!.SetValue(reference, entity);
        var world = new World();

        EditorWorldEditingService.AddEntityReference(world, reference);

        Assert.NotNull(entity.GameplayProxy);
        Assert.Single((JArray)Save(world)["entity_references"]!);
    }

    private static JObject Parse(string text) => JObject.Parse(text);

    private static string Text(JToken? token) => token?.ToString(Formatting.None) ?? "(none)";

    private static JObject Document<TScript>(string state) => new()
    {
        ["id"] = "11111111-1111-1111-1111-111111111111",
        ["name"] = "E",
        ["script_class_name"] = typeof(TScript).FullName,
        ["script"] = Parse(state),
        ["root_component"] = "null",
        ["components"] = new JArray(),
    };

    private static Entity Create<TScript>(string state) => Open(Document<TScript>(state));

    private static Entity Open(JObject document)
    {
        var entity = new Entity();
        entity.Load(document);
        entity.Initialize();
        return entity;
    }

    private static World CreateWorld<TScript>(string state) => OpenWorld(new JObject
    {
        ["id"] = "22222222-2222-2222-2222-222222222222",
        ["name"] = "W",
        ["entity_references"] = new JArray(),
        ["script_class_name"] = typeof(TScript).FullName,
        ["script"] = Parse(state),
    });

    private static World OpenWorld(JObject document)
    {
        var world = new World();
        world.Load(document);
        world.CreateGameplayProxy();
        return world;
    }

    private static JObject Save(Entity entity)
    {
        var node = new JObject();
        EditorEntityJsonSerializer.SaveEntity(entity, node);
        return node;
    }

    private static JObject Save(World world)
    {
        var node = new JObject();
        EditorEntityJsonSerializer.SaveWorld(world, node);
        return node;
    }

    private static List<string> Warnings(Action action)
    {
        var logger = new WarningLogger();
        Logs.AddLogger(logger);
        try
        {
            action();
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        lock (logger.Warnings)
        {
            return logger.Warnings.ToList();
        }
    }

    private sealed class WarningLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) { lock (Warnings) { Warnings.Add(msg); } }
        public void WriteError(string msg) { }
    }
}
