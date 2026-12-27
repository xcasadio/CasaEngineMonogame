using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Cutscenes;

/// <summary>Editing the branches of a RandomChoice and the delays with a random part (ADR-0544).</summary>
public sealed class RandomChoiceEditingTests
{
    private readonly EditorHistoryStack _history = new();

    // root Repeat(0) [ choice [ a (3), group (2) [ b, c ], single (4) [ d ] ], wait 1..3 ]
    private sealed class Tree
    {
        public readonly RepeatCutsceneActionData Root = new() { Count = 0 };
        public readonly RandomChoiceCutsceneActionData Choice = new();
        public readonly EventCutsceneActionData A = new() { Name = "a", Weight = 3f };
        public readonly SequenceCutsceneActionData Group = new() { Weight = 2f };
        public readonly SequenceCutsceneActionData Single = new() { Weight = 4f };
        public readonly EventCutsceneActionData B = new() { Name = "b" };
        public readonly EventCutsceneActionData C = new() { Name = "c" };
        public readonly EventCutsceneActionData D = new() { Name = "d" };
        public readonly WaitCutsceneActionData Wait = new() { Seconds = 1f, RandomExtraSeconds = 2f };
        public readonly CutsceneEditSession Session;

        public Tree()
        {
            Group.Actions.AddRange([B, C]);
            Single.Actions.Add(D);
            Choice.Actions.AddRange([A, Group, Single]);
            Root.Actions.AddRange([Choice, Wait]);
            Session = new CutsceneEditSession(new CutsceneAsset { RootAction = Root });
        }

        public string Save()
        {
            var node = new JObject();
            CutsceneAssetJsonWriter.Save(Session.Asset, node);
            return node["root_action"]!.ToString();
        }
    }

    [Theory]
    [InlineData(CutsceneActionTypes.Sequence)]
    [InlineData(CutsceneActionTypes.At)]
    [InlineData(CutsceneActionTypes.RandomChoice)]
    public void WrappingABranch_GivesItsWeightToTheContainer(string type)
    {
        var t = new Tree();
        string before = t.Save();
        var command = new WrapCutsceneActionCommand(t.Session, t.A, type);

        _history.Execute(command);

        Assert.Same(command.Container, t.Choice.Actions[0]);
        Assert.Equal(3f, command.Container.Weight);
        Assert.Equal(1f, t.A.Weight);
        string wrapped = t.Save();

        _history.Undo();
        Assert.Equal(3f, t.A.Weight);
        Assert.Equal(before, t.Save());

        _history.Redo();
        Assert.Equal(wrapped, t.Save());
    }

    [Fact]
    public void WrappingAnActionThatIsNoBranch_LeavesTheWeights()
    {
        var t = new Tree();
        var command = new WrapCutsceneActionCommand(t.Session, t.B, CutsceneActionTypes.RandomChoice);

        _history.Execute(command);

        Assert.Equal(1f, command.Container.Weight);
        Assert.Equal(2f, t.Group.Weight);
    }

    [Fact]
    public void UngroupingABranchOfSeveralActions_IsRefused()
    {
        var t = new Tree();

        Assert.Contains("branch", UngroupCutsceneActionCommand.GetRefusal(t.Session, t.Group));
        Assert.Throws<ArgumentException>(() => new UngroupCutsceneActionCommand(t.Session, t.Group));
        Assert.Null(UngroupCutsceneActionCommand.GetRefusal(t.Session, t.Choice));
    }

    [Fact]
    public void UngroupingABranchOfOneAction_GivesItTheWeight()
    {
        var t = new Tree();
        string before = t.Save();

        _history.Execute(new UngroupCutsceneActionCommand(t.Session, t.Single));

        Assert.Same(t.D, t.Choice.Actions[2]);
        Assert.Equal(4f, t.D.Weight);

        _history.Undo();
        Assert.Equal(1f, t.D.Weight);
        Assert.Equal(before, t.Save());
    }

    [Fact]
    public void ABranchWithAMalformedWeight_IsNeitherWrappedNorUngrouped()
    {
        var t = new Tree();
        t.Single.WeightFormatError = "is text";

        Assert.Contains("weight", WrapCutsceneActionCommand.GetRefusal(t.Session, t.Single, CutsceneActionTypes.Sequence));
        Assert.Contains("weight", UngroupCutsceneActionCommand.GetRefusal(t.Session, t.Single));
    }

    /// <summary>Out of its choice the Inspector no longer shows the weight: its error could not be fixed and would block every save.</summary>
    [Fact]
    public void ABranchWithAMalformedWeight_StaysInItsChoice()
    {
        var t = new Tree();
        t.A.WeightFormatError = "weight must be a number";

        Assert.Contains("weight", MoveCutsceneActionCommand.GetRefusal(t.Session, t.A, t.Root, 0));
        Assert.Contains("weight", UngroupCutsceneActionCommand.GetRefusal(t.Session, t.Choice));
        Assert.Null(MoveCutsceneActionCommand.GetRefusal(t.Session, t.A, t.Choice, 3));
        Assert.Null(MoveCutsceneActionCommand.GetRefusal(t.Session, t.Group, t.Root, 0));
        t.A.WeightFormatError = null;
        Assert.Null(UngroupCutsceneActionCommand.GetRefusal(t.Session, t.Choice));
    }

    [Fact]
    public void AnActionThatLeftItsChoice_StartsANewChoiceWithTheDefaultWeight()
    {
        var t = new Tree();
        t.A.Weight = 0f;
        _history.Execute(new MoveCutsceneActionCommand(t.Session, t.A, t.Root, 0));

        _history.Execute(new WrapCutsceneActionCommand(t.Session, t.A, CutsceneActionTypes.RandomChoice));
        Assert.Equal(1f, t.A.Weight);

        _history.Undo();
        Assert.Equal(0f, t.A.Weight);
    }

    [Fact]
    public void AMovedACopiedAndADuplicatedBranch_KeepTheirWeight()
    {
        var t = new Tree();
        _history.Execute(new MoveCutsceneActionCommand(t.Session, t.A, t.Choice, 2));
        Assert.Equal(3f, t.A.Weight);

        var clipboard = new CutsceneClipboard();
        Assert.Null(clipboard.TryCopy(t.Session, t.A));
        Assert.Equal(3f, clipboard.CreatePaste()!.Weight);

        var duplicate = InsertCutsceneActionCommand.TryCreateDuplicate(t.Session, t.Group, out _)!;
        _history.Execute(duplicate);
        Assert.Equal(2f, duplicate.Action.Weight);
        Assert.Equal(4, t.Choice.Actions.Count);
    }

    [Fact]
    public void TheWeight_IsSetOnABranchOnly_WithUndo()
    {
        var t = new Tree();
        var weight = CutsceneActionPropertyEditor.Weight;

        _history.Execute(new SetCutsceneActionPropertyCommand(t.Session, t.A, weight, 0f));
        Assert.Equal(0f, t.A.Weight);
        _history.Undo();
        Assert.Equal(3f, t.A.Weight);

        Assert.Throws<ArgumentException>(() => new SetCutsceneActionPropertyCommand(t.Session, t.B, weight, 2f));
    }

    [Fact]
    public void SettingAMalformedWeight_ClearsItsErrorAndItsLoss()
    {
        var session = CutsceneEditSession.Load(new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = "test",
            ["type"] = nameof(CutsceneAsset),
            ["version"] = 2,
            ["root_action"] = JObject.Parse("{'type':'RandomChoice','actions':[{'type':'Wait','weight':'abc','seconds':1}]}"),
        });
        var branch = ((RandomChoiceCutsceneActionData)session.Asset.RootAction!).Actions[0];
        Assert.True(CutsceneSaveGuard.TryGetBlockingReason(session, out string reason));
        Assert.Contains("weight", reason);

        _history.Execute(new SetCutsceneActionPropertyCommand(session, branch, CutsceneActionPropertyEditor.Weight, 2f));

        Assert.False(CutsceneSaveGuard.TryGetBlockingReason(session, out _));
        Assert.Empty(session.Asset.Validate().Messages);

        _history.Undo();
        Assert.True(CutsceneSaveGuard.TryGetBlockingReason(session, out _));
    }

    [Fact]
    public void TheShareOfABranch_IsItsPartOfTheWeights()
    {
        var t = new Tree();
        t.Choice.Actions[2].Weight = 5f;

        Assert.True(CutsceneBranch.TryGetChoice(t.Root, t.Group, out var choice, out int index));
        Assert.Same(t.Choice, choice);
        Assert.Equal("20 %", CutsceneBranch.DescribeShare(choice, index));
        Assert.Equal("30 %", CutsceneBranch.DescribeShare(choice, 0));
        Assert.False(CutsceneBranch.TryGetChoice(t.Root, t.B, out _, out _));
        Assert.False(CutsceneBranch.TryGetChoice(t.Root, t.Root, out _, out _));
    }

    // ---- Placing and resizing ----

    [Fact]
    public void ABranch_IsNotPlacedInTime()
    {
        var root = new ParallelCutsceneActionData();
        var t = new Tree();
        root.Actions.Add(t.Choice);
        var session = new CutsceneEditSession(new CutsceneAsset { RootAction = root });

        Assert.False(CutscenePlacement.Resolve(root, t.A).CanDrag);
        Assert.False(CutscenePlacement.Resolve(root, t.B).CanDrag);
        Assert.Equal(CutscenePlacementKind.WrapInAt, CutscenePlacement.Resolve(root, t.Choice).Kind);
        Assert.Contains("RandomChoice", CutscenePlacement.GetPlaceRefusal(session, t.A, 1d));
    }

    [Fact]
    public void PlacingAnAtWithARandomPart_ChangesItsSecondsOnly()
    {
        var at = new AtCutsceneActionData { Seconds = 1f, RandomExtraSeconds = 2f };
        var action = new EventCutsceneActionData { Name = "a" };
        at.Actions.Add(action);
        var session = new CutsceneEditSession(new CutsceneAsset { RootAction = new ParallelCutsceneActionData { Actions = { at } } });

        // Its bar is drawn at 2.2 s and dropped half a second later.
        double seconds = CutscenePlacement.ConvertDrop(at.Seconds, 2.2d, 2.7d);
        _history.Execute(CutscenePlacement.TryCreatePlace(session, action, seconds, out _)!);

        Assert.Equal(1.5f, at.Seconds);
        Assert.Equal(2f, at.RandomExtraSeconds);
        Assert.Equal(1.2d, CutscenePlacement.LowestInstant(1f, 2.2d), 6);
        Assert.Equal(0d, CutscenePlacement.ConvertDrop(1f, 2.2d, 0.1d));
    }

    [Fact]
    public void ResizingAWaitWithARandomPart_ChangesItsSecondsByAsMuchAsTheBar()
    {
        var t = new Tree();
        const double drawn = 2.2d;

        Resize(t, 2.7d);
        Assert.Equal(1.5f, t.Wait.Seconds);
        Assert.Equal(2f, t.Wait.RandomExtraSeconds);

        _history.Undo();
        Resize(t, 0.3d);
        Assert.Equal(0f, t.Wait.Seconds);
        Assert.Equal(2f, t.Wait.RandomExtraSeconds);

        var fixedWait = new WaitCutsceneActionData { Seconds = 1f };
        Assert.Equal(0.3d, CutsceneActionDuration.ConvertResize(fixedWait, 1d, 0.3d));

        void Resize(Tree tree, double bar)
            => _history.Execute(CutsceneActionDuration.TryCreateResize(tree.Session, tree.Wait, CutsceneActionDuration.ConvertResize(tree.Wait, drawn, bar), out _)!);
    }

    [Fact]
    public void AWaitThatIsABranch_DelaysNoAction()
    {
        var wait = new WaitCutsceneActionData { Seconds = 1f };
        var choice = new RandomChoiceCutsceneActionData { Actions = { wait, new EventCutsceneActionData { Name = "a" } } };
        var before = new WaitCutsceneActionData { Seconds = 1f };
        var root = new SequenceCutsceneActionData { Actions = { before, choice } };

        Assert.False(CutsceneWaitPlacement.IsBeforeAction(root, wait));
        Assert.True(CutsceneWaitPlacement.IsBeforeAction(root, before));
        Assert.Equal(1, CutsceneWaitPlacement.CountBeforeAction(root));
    }

    [Fact]
    public void AddingToASelectedChoice_AddsABranch()
    {
        var t = new Tree();

        Assert.True(CutsceneActionTree.TryGetInsertionTarget(t.Root, t.Choice, out var parent, out int index, out _));
        Assert.Same(t.Choice, parent);
        Assert.Equal(3, index);
    }
}
