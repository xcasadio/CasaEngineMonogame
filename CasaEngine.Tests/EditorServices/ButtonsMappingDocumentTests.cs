using CasaEngine.EditorServices.Input;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Input;
using CasaEngine.Tests.UI;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>
/// The model of the <c>.buttonsMapping</c> document (ADR-0400), on the file of the input sequence demo: each edit, its undo, its
/// problems and the save. The project path is global state, hence the serialized collection.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ButtonsMappingDocumentTests : IDisposable
{
    private const string FileName = "game.buttonsMapping";

    private readonly string? _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "casa-buttons-mapping-" + Guid.NewGuid().ToString("N"));
    private readonly string _source = File.ReadAllText(Path.Combine(DemoScreenXamlTests.RepositoryRoot(), "CasaEngine.Demos", "Content", "input-sequences.buttonsMapping"));

    public ButtonsMappingDocumentTests()
    {
        Directory.CreateDirectory(_folder);
        EngineEnvironment.ProjectPath = _folder;
    }

    public void Dispose()
    {
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_folder, recursive: true);
    }

    private string FullPath => Path.Combine(_folder, FileName);

    private ButtonsMappingDocument Open(string? json = null)
    {
        File.WriteAllText(FullPath, json ?? _source);
        Assert.True(ButtonsMappingDocument.TryLoad(FullPath, out var document, out string error), error);
        return document;
    }

    /// <summary>The sequences: DashRight, FireballRight, RushRight, DashLeft, FireballLeft, RushLeft, Spin, Struggle.</summary>
    public static TheoryData<string, Action<ButtonsMappingDocument>> Edits() => new()
    {
        { "add a sequence", document => document.AddSequence() },
        { "remove a sequence", document => document.RemoveSequence(1) },
        { "move a sequence", document => document.MoveSequence(1, 1) },
        { "rename a sequence", document => document.RenameSequence(1, "Hadoken") },
        { "add a step", document => document.AddStep(1) },
        { "remove the first step", document => document.RemoveStep(1, 0) },
        { "move a step", document => document.MoveStep(1, 2, -1) },
        { "change the kind of a step", document => document.SetStepKind(1, 0, InputSequenceStepKind.RepeatedPress) },
        { "make a step a rotation", document => document.SetStepKind(1, 0, InputSequenceStepKind.Rotation) },
        { "change a value", document => document.EditStep(1, 1, step => step with { Within = 0.5f }) },
        { "change a direction", document => document.EditDirections(directions => directions with { Up = "Attack" }) },
    };

    [Theory]
    [MemberData(nameof(Edits))]
    public void EachEdit_IsUndone_Redone_AndSaved(string label, Action<ButtonsMappingDocument> edit)
    {
        var document = Open();
        var before = document.Capture();
        Assert.Equal(before, document.Capture());

        edit(document);
        var after = document.Capture();
        Assert.False(before.Equals(after), label);
        Assert.Empty(document.Problems);

        document.Restore(before);
        Assert.Equal(before, document.Capture());
        document.Restore(after);
        Assert.Equal(after, document.Capture());

        Assert.True(document.TrySave(FileName, out string error), error);
        Assert.True(ButtonsMappingDocument.TryLoad(FullPath, out var saved, out error), error);
        Assert.Equal(after, saved.Capture());
    }

    [Fact]
    public void SavingAfterAnEdit_KeepsTheActionsAsTheyWere()
    {
        var document = Open();
        document.AddSequence();
        document.RenameSequence(8, "Hop");
        Assert.Equal(new InputSequence("Hop", document.Sequences[8].Steps), document.Sequences[8]);

        Assert.True(document.TrySave(FileName, out _));

        var saved = JObject.Parse(File.ReadAllText(FullPath));
        var source = JObject.Parse(_source);
        Assert.Equal((string?)source["id"], (string?)saved["id"]);
        Assert.True(JToken.DeepEquals(source["buttons"], saved["buttons"]));
        Assert.True(JToken.DeepEquals(source["directions"], saved["directions"]));
        Assert.Equal("""{"name":"Hop","steps":[{"press":"Up","count":2,"duration":0.25}]}""", saved["sequences"]![8]!.ToString(Newtonsoft.Json.Formatting.None));
    }

    [Fact]
    public void AFileWithNothing_TakesDirectionsAndSequences_AndLosesThem()
    {
        var root = JObject.Parse(_source);
        root.Remove("sequences");
        root.Remove("directions");
        var document = Open(root.ToString());
        Assert.Null(document.Directions);

        document.SetHasDirections(true);
        Assert.Equal(new InputDirections("Up", "Down", "Left", "Right"), document.Directions);
        document.AddSequence();
        document.AddSequence();
        Assert.Equal(new[] { "Sequence1", "Sequence2" }, document.Sequences.Select(sequence => sequence.Name));

        document.RemoveSequence(1);
        document.RemoveSequence(0);
        document.SetHasDirections(false);
        Assert.True(document.TrySave(FileName, out _));
        var saved = JObject.Parse(File.ReadAllText(FullPath));
        Assert.False(saved.ContainsKey("sequences") || saved.ContainsKey("directions"));
    }

    [Fact]
    public void ThePlaceOfAStep_DecidesItsDelay()
    {
        var document = Open();

        document.MoveStep(1, 0, 1);
        Assert.Equal(new float?[] { null, ButtonsMappingDocument.DefaultSeconds, 0.25f }, document.Sequences[1].Steps.Select(step => step.Within));
        Assert.Equal(new[] { "Right", "Down", "Attack" }, document.Sequences[1].Steps.Select(step => step.Action));

        document.MoveStep(1, 0, -1);
        document.MoveSequence(0, -1);
        document.MoveSequence(7, 1);
        Assert.Equal("Right", document.Sequences[1].Steps[0].Action);
        Assert.Equal("Struggle", document.Sequences[7].Name);
    }

    public static TheoryData<string, Action<ButtonsMappingDocument>> Mistakes() => new()
    {
        { "'name' is empty", document => document.RenameSequence(1, "  ") },
        { "already the name of an action", document => document.RenameSequence(1, "Attack") },
        { "another sequence", document => document.RenameSequence(1, "DashRight") },
        { "'steps' is empty", document => document.RemoveStep(0, 0) },
        { "must be the first step", document => document.SetStepKind(1, 1, InputSequenceStepKind.RepeatedPress) },
        { "not an action of the mapping", document => document.EditStep(1, 1, step => step with { Action = "Atack" }) },
        { "'within' is 0", document => document.EditStep(1, 1, step => step with { Within = 0f }) },
        { "needs the 'directions'", document => document.SetHasDirections(false) },
    };

    [Theory]
    [MemberData(nameof(Mistakes))]
    public void AMistake_IsShown_AndRefusesTheSave(string message, Action<ButtonsMappingDocument> mistake)
    {
        var document = Open();
        var before = document.Capture();

        mistake(document);

        Assert.Contains(document.Problems, problem => problem.Message.Contains(message));
        Assert.False(document.TrySave(FileName, out string error));
        Assert.Contains(message, error);
        Assert.Equal(_source, File.ReadAllText(FullPath));

        document.Restore(before);
        Assert.Empty(document.Problems);
        Assert.True(document.TrySave(FileName, out _));
    }

    [Fact]
    public void ANumberTooLarge_IsAnErrorWithTheFile()
    {
        var root = JObject.Parse(_source);
        root["repeat_initial_delay_ms"] = JToken.Parse("99999999999999999999");
        File.WriteAllText(FullPath, root.ToString());

        Assert.False(ButtonsMappingDocument.TryLoad(FullPath, out _, out string error));
        Assert.Contains(FullPath, error);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{ "id": "0e470a8a-1582-5839-9a0c-96d2adc604eb", "name": "x", "buttons": [], "sequences": [ { "name": "A", "steps": [] } ] }""")]
    public void AFileTheGameRefuses_IsNotOpened(string json)
    {
        File.WriteAllText(FullPath, json);

        Assert.False(ButtonsMappingDocument.TryLoad(FullPath, out _, out string error));
        Assert.Contains(FullPath, error);
    }
}
