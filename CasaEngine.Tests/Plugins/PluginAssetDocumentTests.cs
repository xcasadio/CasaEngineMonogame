using CasaEngine.Editor.Extensibility;
using CasaEngine.Editor.Extensibility.Registries;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices.History;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using Xunit;

namespace CasaEngine.Tests.Plugins;

/// <summary>An asset opened by a plugin: modified, saved, undone, closed, and what happens when the plugin fails.</summary>
public sealed class PluginAssetDocumentTests
{
    private const string PanelId = "plugin-asset:rules/easy.rules";

    private readonly EditorHistoryService _history = new();
    private readonly FakeDocument _document = new();

    [Fact]
    public void ThePanelId_DependsOnlyOnTheFile()
    {
        Assert.Equal(PanelId, PluginAssetDocumentPanel.GetPanelId(@"Rules\Easy.rules"));
        Assert.Equal(PanelId, PluginAssetDocumentPanel.GetPanelId("rules/easy.rules"));
    }

    [Fact]
    public void AnEdit_IsModified_ThenUndone_InItsOwnHistory()
    {
        using var panel = Open();
        var changes = 0;
        panel.ModifiedChanged += _ => changes++;

        _document.Edit(1);

        Assert.True(panel.IsModified);
        Assert.Equal(new EditorHistoryContext(EditorHistoryContextKind.PluginAsset, PanelId), panel.HistoryContext);
        Assert.Equal("Edit", _history.GetOrCreate(panel.HistoryContext).UndoDescription);
        _history.GetOrCreate(panel.HistoryContext).Undo();
        Assert.False(panel.IsModified);
        Assert.Equal(2, changes);
    }

    [Fact]
    public void ASave_WritesOnlyAModifiedDocument()
    {
        using var panel = Open();
        Assert.True(panel.TrySave());
        Assert.Equal(0, _document.Saves);

        _document.Edit(1);

        Assert.True(panel.TrySave());
        Assert.Equal(1, _document.Saves);
        Assert.False(panel.IsModified);
    }

    [Fact]
    public void TheSaveQuestions_SeeTheDocumentUnderItsTypeAndItsFile()
    {
        using var panel = Open();
        _document.Edit(1);
        var savable = new EditorSavableDocument(PanelId, panel.Kind, panel.Title, () => panel.IsModified, panel.TrySave);

        Assert.Equal(new[] { "Rules: Easy" }, ModifiedDocuments.GetModifiedTitles(new[] { savable }));
        Assert.True(ModifiedDocuments.TrySaveAll(new[] { savable }));
        Assert.Empty(ModifiedDocuments.GetModifiedTitles(new[] { savable }));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ASaveThatFails_KeepsTheDocumentModified(bool throws)
    {
        using var panel = Open();
        _document.Edit(1);
        _document.Save = throws ? () => throw new IOException("on purpose") : () => false;

        Assert.False(panel.TrySave());

        Assert.True(panel.IsModified);
    }

    [Fact]
    public void ADocumentThatCannotTellItsState_CountsAsModified()
    {
        using var panel = Open();
        _document.FailsToTellItsState = true;

        Assert.True(panel.IsModified);
        Assert.False(panel.TrySave());
    }

    [Fact]
    public void TheContents_AreAskedOnce_AndDroppedWhenTheTabIsClosed()
    {
        var window = new MGWindow(HeadlessUiTestHarness.NewDesktop().Desktop, 0, 0, 320, 240);
        var panel = Open();

        Assert.Same(panel.GetContent(window), panel.GetContent(window));
        Assert.Null(panel.GetInspectorContent(window));
        Assert.Null(panel.GetInspectorContent(window));
        Assert.Equal((1, 1), (_document.ContentRequests, _document.InspectorRequests));

        var changes = 0;
        panel.ModifiedChanged += _ => changes++;
        panel.Dispose();
        panel.Dispose();
        _document.Edit(1);

        Assert.Equal(1, _document.Disposals);
        Assert.Equal(0, changes);
        Assert.Null(panel.GetContent(window));
        Assert.False(panel.IsModified);
    }

    [Fact]
    public void AnEditorThatFails_OpensNothing()
    {
        Assert.Null(Open(_ => throw new InvalidDataException("on purpose")));
        Assert.Null(Open(_ => null));
    }

    private PluginAssetDocumentPanel Open() => Open(context =>
    {
        Assert.Equal(@"C:\Project\Rules\Easy.rules", context.FilePath);
        _document.History = context.History;
        return _document;
    });

    private PluginAssetDocumentPanel Open(Func<IAssetEditorContext, IAssetEditorDocument> openEditor)
        => PluginAssetDocumentPanel.TryOpen(
            new PluginAssetTypeEntry("first", new AssetTypeContribution { Extension = ".rules", DisplayName = "Rules", OpenEditor = openEditor }),
            @"C:\Project\Rules\Easy.rules", PanelId, _history);

    private sealed class FakeDocument : IAssetEditorDocument
    {
        private int _value;
        private int _savedValue;

        public FakeDocument()
        {
            Save = () =>
            {
                Saves++;
                _savedValue = _value;
                ModifiedChanged?.Invoke();
                return true;
            };
        }

        public IEditorHistory History { get; set; }

        public Func<bool> Save { get; set; }

        public bool FailsToTellItsState { get; set; }

        public int Saves { get; private set; }

        public int ContentRequests { get; private set; }

        public int InspectorRequests { get; private set; }

        public int Disposals { get; private set; }

        public bool IsModified => FailsToTellItsState ? throw new InvalidOperationException() : _value != _savedValue;

        public event Action ModifiedChanged;

        public void Edit(int value)
        {
            var previous = _value;
            History.Execute(new EditorDelegateCommand("Edit", () => Set(value), () => Set(previous)));
        }

        public MGElement CreateContent(MGWindow window)
        {
            ContentRequests++;
            return new MGTextBlock(window, "rules");
        }

        public MGElement CreateInspectorContent(MGWindow window)
        {
            InspectorRequests++;
            return null;
        }

        public bool TrySave() => Save();

        public void Dispose() => Disposals++;

        private void Set(int value)
        {
            _value = value;
            ModifiedChanged?.Invoke();
        }
    }
}
