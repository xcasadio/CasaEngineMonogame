using System.Collections.Concurrent;
using System.Text;
using System.Threading;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Controls;
using CasaEngine.EditorServices.ScreenEditor.Commands;
using CasaEngine.EditorServices.ScreenEditor.Session;
using CasaEngine.Framework.UI.MGUI;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Controls;

/// <summary>
/// The save of a screen writes <c>world_attachments</c> into its <c>.uiscreen</c> (ADR-0435): that key only, and only when the
/// attachments changed. The content of both files is made before the first write.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class UIScreenSaveWorldAttachmentTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("save-world-attachments-").FullName;
    private readonly string _xamlPath;
    private readonly string _assetPath;
    private readonly UIScreenPreviewPanel _panel;

    public UIScreenSaveWorldAttachmentTests()
    {
        _xamlPath = Path.Combine(_directory, "Hud.xaml");
        _assetPath = Path.Combine(_directory, "Hud.uiscreen");
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 800, 600);
        desktop.Windows.Add(window);
        _panel = new UIScreenPreviewPanel(window);
        window.SetContent(_panel.CreateContent());
    }

    public void Dispose()
    {
        if (File.Exists(_xamlPath))
        {
            File.SetAttributes(_xamlPath, FileAttributes.Normal);
        }

        Directory.Delete(_directory, recursive: true);
    }

    [Theory]
    [InlineData(false, "\n")]
    [InlineData(true, "\r\n")]
    public void AChangedAttachment_IsWritten_AndTheRestOfTheEnvelopeIsKept(bool bom, string newLine)
    {
        Load(bom: bom, newLine: newLine);
        string before = File.ReadAllText(_assetPath);
        SetOffset(new Vector2(3, -4));

        Assert.True(_panel.TrySaveDocument(out string error), error);

        byte[] written = File.ReadAllBytes(_assetPath);
        Assert.Equal(bom, written.AsSpan().StartsWith(Encoding.UTF8.Preamble));
        string text = File.ReadAllText(_assetPath);
        Assert.Equal(before.Split(newLine).Length > 1, text.Contains(newLine));
        Assert.Equal(newLine == "\r\n", text.Contains('\r'));

        var expected = Parse(before);
        expected["world_attachments"]![0]!["offset"] = new JArray(3f, -4f);
        var actual = Parse(text);
        Assert.Equal(new Vector2(3, -4), Offset(actual));
        Assert.Equal(expected.Properties().Select(property => property.Name), actual.Properties().Select(property => property.Name));
        expected.Remove("world_attachments");
        actual.Remove("world_attachments");
        Assert.Equal(expected.ToString(), actual.ToString());
        // A text that looks like a date is written back as it was.
        Assert.Contains("\"2026-01-02T03:04:05Z\"", text);
        Assert.Equal(new Vector2(3, -4), ReadBack().WorldAttachments[0].Settings.Offset);
    }

    [Fact]
    public void AChangedPreviewPointAlone_IsWritten()
    {
        Load();
        var changed = _panel.CurrentDocument!.WorldAttachments[0].Clone();
        changed.PreviewPoint = new Vector2(0.25f, 0.75f);
        _panel.CurrentDocument.SetWorldAttachments([changed]);

        Assert.True(_panel.TrySaveDocument(out string error), error);

        Assert.Equal(new Vector2(0.25f, 0.75f), ReadBack().WorldAttachments[0].PreviewPoint);
    }

    [Fact]
    public void TheLastAttachmentRemoved_RemovesTheKey()
    {
        Load();
        _panel.CurrentDocument!.SetWorldAttachments([]);

        Assert.True(_panel.TrySaveDocument(out string error), error);

        Assert.False(Parse(File.ReadAllText(_assetPath)).ContainsKey("world_attachments"));
    }

    [Fact]
    public void AnEditOfTheXaml_OrAnUndoneAttachment_LeavesTheEnvelopeAlone()
    {
        Load();
        byte[] before = File.ReadAllBytes(_assetPath);
        // A write that was not needed would fail here.
        File.SetAttributes(_assetPath, FileAttributes.ReadOnly);
        try
        {
            _panel.CurrentDocument!.Root!.SetProperty("Width", "210");
            Assert.True(_panel.TrySaveDocument(out string error), error);
            Assert.Contains("210", File.ReadAllText(_xamlPath));

            var attachments = _panel.CurrentDocument.WorldAttachments;
            _panel.CurrentDocument.SetWorldAttachments([]);
            _panel.CurrentDocument.SetWorldAttachments(attachments);
            Assert.True(_panel.TrySaveDocument(out error), error);
        }
        finally
        {
            File.SetAttributes(_assetPath, FileAttributes.Normal);
        }

        Assert.Equal(before, File.ReadAllBytes(_assetPath));
    }

    [Fact]
    public void AnEnvelopeChangedByAnotherProgram_IsWrittenOnlyOnceAccepted_AndKeepsWhatItChanged()
    {
        Load();
        SetOffset(new Vector2(9, 9));
        var outside = Parse(File.ReadAllText(_assetPath));
        outside["theme_name"] = "Outside";
        outside["world_attachments"]![0]!["offset"] = new JArray(1, 1);
        File.WriteAllText(_assetPath, outside.ToString());

        Assert.False(_panel.TrySaveDocument(out _));
        Assert.Equal(new Vector2(1, 1), Offset(Parse(File.ReadAllText(_assetPath))));

        _panel.AcceptExternalVersion(_panel.ReadExternalVersion());
        Assert.True(_panel.TrySaveDocument(out string error), error);

        var written = Parse(File.ReadAllText(_assetPath));
        Assert.Equal("Outside", (string)written["theme_name"]!);
        Assert.Equal(new Vector2(9, 9), Offset(written));
    }

    [Fact]
    public void AnAttachmentAddedByAnotherProgram_OnceAccepted_IsKeptByTheNextSaves()
    {
        Load();
        _panel.CurrentDocument!.Root!.SetProperty("Width", "210");
        AddOutsideAttachment();

        _panel.AcceptExternalVersion(_panel.ReadExternalVersion());
        Assert.True(_panel.TrySaveDocument(out string error), error);
        Assert.Equal(["Badge", "Late"], _panel.CurrentDocument.WorldAttachments.Select(attachment => attachment.Element));

        SetOffset(new Vector2(9, 9));
        Assert.False(_panel.HasExternalConflict());
        Assert.True(_panel.TrySaveDocument(out error), error);

        Assert.Equal(["Badge", "Late"], ReadBack().WorldAttachments.Select(attachment => attachment.Element));
        Assert.Equal(new Vector2(9, 9), Offset(Parse(File.ReadAllText(_assetPath))));
    }

    [Fact]
    public void TheAttachmentsTakenFromAnotherProgram_RebuildThePreview_EvenWhenTheXamlCannotBeWritten()
    {
        Load();
        _panel.CurrentDocument!.Root!.SetProperty("Width", "210");
        AddOutsideAttachment();
        _panel.AcceptExternalVersion(_panel.ReadExternalVersion());
        int rebuilds = 0;
        _panel.DocumentLoaded += _ => rebuilds++;
        File.SetAttributes(_xamlPath, FileAttributes.ReadOnly);

        Assert.False(_panel.TrySaveDocument(out _));

        Assert.Equal(1, rebuilds);
    }

    [Theory]
    [InlineData("set")]
    [InlineData("add")]
    [InlineData("remove")]
    [InlineData("rename")]
    public void AnUndo_AfterTheAttachmentsOfAnotherProgramWereTaken_KeepsThem(string which)
    {
        Load();
        var document = _panel.CurrentDocument!;
        var badge = document.FindFirstNamed("Badge")!;
        var changed = document.WorldAttachments[0].Clone();
        changed.Settings = changed.Settings with { Offset = new Vector2(3, 3) };
        IUIScreenCommand command = which switch
        {
            "set" => new SetWorldAttachmentCommand(document, "Badge", changed, "Edit"),
            "add" => new SetWorldAttachmentCommand(document, "Other", new UIScreenWorldAttachmentData(), "Add"),
            "remove" => new RemoveNodeCommand(document, badge),
            _ => new RenameNodeCommand(badge, "Label", document),
        };
        command.Execute();
        Assert.True(_panel.TrySaveDocument(out string error), error);
        document.Root!.SetProperty("Width", "210");
        AddOutsideAttachment();
        _panel.AcceptExternalVersion(_panel.ReadExternalVersion());
        Assert.True(_panel.TrySaveDocument(out error), error);

        command.Undo();
        Assert.True(_panel.TrySaveDocument(out error), error);

        var written = ReadBack().WorldAttachments;
        Assert.Equal(["Badge", "Late"], written.Select(attachment => attachment.Element));
        Assert.Equal(new Vector2(0, -4), written[0].Settings.Offset);
    }

    [Fact]
    public void AnUndoneRename_WhoseFormerNameAnotherProgramTook_WritesItOnce_AndRedoGivesItBack()
    {
        Load();
        var rename = new RenameNodeCommand(_panel.CurrentDocument!.FindFirstNamed("Badge")!, "Label", _panel.CurrentDocument);
        rename.Execute();
        Assert.True(_panel.TrySaveDocument(out string error), error);
        AcceptOutside("Badge");

        rename.Undo();
        Assert.True(_panel.TrySaveDocument(out error), error);
        AssertWritten(("Badge", new Vector2(0, -4)));

        rename.Execute();
        Assert.True(_panel.TrySaveDocument(out error), error);
        AssertWritten(("Label", new Vector2(0, -4)), ("Badge", Vector2.Zero));
    }

    [Fact]
    public void ARedoneRename_WhoseNewNameAnotherProgramTook_WritesItOnce_AndUndoGivesItBack()
    {
        Load();
        var rename = new RenameNodeCommand(_panel.CurrentDocument!.FindFirstNamed("Badge")!, "Label", _panel.CurrentDocument);
        rename.Execute();
        rename.Undo();
        AcceptOutside("Label");

        rename.Execute();
        Assert.True(_panel.TrySaveDocument(out string error), error);
        AssertWritten(("Label", new Vector2(0, -4)));

        rename.Undo();
        Assert.True(_panel.TrySaveDocument(out error), error);
        AssertWritten(("Badge", new Vector2(0, -4)), ("Label", Vector2.Zero));
    }

    [Fact]
    public void AnEnvelopeThatNamesAnElementTwice_IsLoadedOnce_AndWrittenBackOnce()
    {
        Load();
        AddOutsideAttachment("Badge");
        LoadFromDisk();
        Assert.Single(_panel.CurrentDocument!.WorldAttachments);

        _panel.CurrentDocument.Root!.SetProperty("Width", "210");
        Assert.True(_panel.TrySaveDocument(out string error), error);

        AssertWritten(("Badge", new Vector2(0, -4)));
    }

    [Fact]
    public void TheWarningOfARepeatedEntry_SaysThatTheScreenHasToChangeFirst()
    {
        Load();
        AddOutsideAttachment("Badge");
        var logger = Record();

        LoadFromDisk();

        Assert.Single(logger.Warnings, warning => warning.Contains(_assetPath) && warning.Contains("Change the screen and save it"));
    }

    /// <summary>The loaded asset is the instance Play in the editor shows: it must not keep refusing a repaired screen.</summary>
    [Fact]
    public void ARepairedEnvelope_LeavesNoFormatErrorOnTheLoadedAsset()
    {
        Load();
        AddOutsideAttachment("Badge");
        var asset = LoadFromDisk();
        Assert.NotEmpty(asset.WorldAttachmentFormatErrors);

        _panel.CurrentDocument!.Root!.SetProperty("Width", "210");
        Assert.True(_panel.TrySaveDocument(out string error), error);

        Assert.Empty(asset.WorldAttachmentFormatErrors);
        Assert.Single(asset.WorldAttachments);
    }

    [Fact]
    public void AVersionThatNamesAnElementTwice_OnceAccepted_IsTakenAndWrittenBackOnce()
    {
        Load();
        _panel.CurrentDocument!.Root!.SetProperty("Width", "210");
        AddOutsideAttachment("Badge");
        AcceptOutside("Late");

        AssertWritten(("Badge", new Vector2(0, -4)), ("Late", Vector2.Zero));
    }

    [Fact]
    public void ARepeatedEntryOfAnAcceptedVersion_IsAnnouncedWhenItIsRemoved()
    {
        Load();
        _panel.CurrentDocument!.Root!.SetProperty("Width", "210");
        AddOutsideAttachment("Badge");
        var logger = Record();

        _panel.AcceptExternalVersion(_panel.ReadExternalVersion());
        Assert.True(_panel.TrySaveDocument(out string error), error);

        Assert.Single(logger.Warnings, warning => warning.Contains(_assetPath) && warning.Contains("repeated entries"));
    }

    [Theory]
    // Two entries without an element are not one element named twice.
    [InlineData("[ {}, {} ]", false)]
    // The entry that would be kept is malformed: removing the other would not make the file readable.
    [InlineData("[ { \"element\": \"Badge\", \"pivot\": 7 }, { \"element\": \"Badge\" } ]", true)]
    public void EntriesThatCannotBeRepaired_DoNotKeepTheXamlFromBeingSaved_AndStayInTheFile(string entries, bool isRepeated)
    {
        Load();
        var broken = Parse(File.ReadAllText(_assetPath));
        broken["world_attachments"] = JArray.Parse(entries);
        File.WriteAllText(_assetPath, broken.ToString());
        byte[] before = File.ReadAllBytes(_assetPath);
        var logger = Record();
        LoadFromDisk();

        _panel.CurrentDocument!.Root!.SetProperty("Width", "210");
        Assert.True(_panel.TrySaveDocument(out string error), error);

        Assert.Contains("210", File.ReadAllText(_xamlPath));
        Assert.Equal(before, File.ReadAllBytes(_assetPath));
        Assert.Equal(isRepeated, logger.Warnings.Any(warning => warning.Contains(_assetPath) && warning.Contains("twice")));
    }

    [Theory]
    [InlineData("\"theme_name\": \"\"", "\"theme_name\": [ 1 ]", "'theme_name'")]
    [InlineData("\"name\": \"Hud\",", "", "'name'")]
    [InlineData("\"pivot\": [", "\"pivot\": [ 7, ", "world_attachments[0].pivot")]
    [InlineData("{", "{ ,", "JSON")]
    public void AnEnvelopeInError_FailsTheSave_AndBothFilesAreIntact(string former, string malformed, string expected)
    {
        Load();
        _panel.CurrentDocument!.Root!.SetProperty("Width", "210");
        SetOffset(new Vector2(9, 9));
        byte[] xaml = File.ReadAllBytes(_xamlPath);
        string envelope = File.ReadAllText(_assetPath);
        int index = envelope.IndexOf(former, StringComparison.Ordinal);
        File.WriteAllText(_assetPath, envelope[..index] + malformed + envelope[(index + former.Length)..]);
        byte[] asset = File.ReadAllBytes(_assetPath);
        _panel.AcceptExternalVersion(_panel.ReadExternalVersion());

        Assert.False(_panel.TrySaveDocument(out string error));

        Assert.Contains("Hud.uiscreen", error);
        Assert.Contains(expected, error);
        Assert.Equal(xaml, File.ReadAllBytes(_xamlPath));
        Assert.Equal(asset, File.ReadAllBytes(_assetPath));
    }

    [Fact]
    public void ADocumentThatCannotBeSerialized_WritesNeitherFile()
    {
        Load();
        SetOffset(new Vector2(9, 9));
        byte[] asset = File.ReadAllBytes(_assetPath);
        _panel.CurrentDocument!.ClearRoot();

        Assert.False(_panel.TrySaveDocument(out string error));

        Assert.Contains("Hud.xaml", error);
        Assert.Equal(asset, File.ReadAllBytes(_assetPath));
    }

    [Fact]
    public void WhenTheXamlCannotBeWritten_TheMessageNamesIt_AndTheNextSaveWritesItAlone()
    {
        Load();
        _panel.CurrentDocument!.Root!.SetProperty("Width", "210");
        SetOffset(new Vector2(9, 9));
        File.SetAttributes(_xamlPath, FileAttributes.ReadOnly);

        Assert.False(_panel.TrySaveDocument(out string error));
        Assert.Contains("Hud.xaml", error);
        Assert.Equal(new Vector2(9, 9), Offset(Parse(File.ReadAllText(_assetPath))));

        File.SetAttributes(_xamlPath, FileAttributes.Normal);
        File.SetAttributes(_assetPath, FileAttributes.ReadOnly);
        try
        {
            Assert.True(_panel.TrySaveDocument(out error), error);
        }
        finally
        {
            File.SetAttributes(_assetPath, FileAttributes.Normal);
        }

        Assert.Contains("210", File.ReadAllText(_xamlPath));
    }

    [Fact]
    public void TheWriteOfTheEnvelope_DoesNotReloadTheScreen()
    {
        Load();
        SetOffset(new Vector2(9, 9));
        var document = _panel.CurrentDocument;
        Assert.True(_panel.TrySaveDocument(out string error), error);

        // The watcher of the panel sees its own writes, on a thread of its own.
        var deadline = DateTime.UtcNow.AddSeconds(1);
        while (DateTime.UtcNow < deadline)
        {
            _panel.Update();
            Assert.Same(document, _panel.CurrentDocument);
            Thread.Sleep(20);
        }

        Assert.Equal(new Vector2(9, 9), document!.WorldAttachments[0].Settings.Offset);
    }

    [Fact]
    public void Prepare_WithoutAFinalNewLine_AddsNone()
    {
        byte[] envelope = Encoding.UTF8.GetBytes("{ \"id\": \"" + Guid.NewGuid() + "\", \"name\": \"Hud\" }");

        string written = Encoding.UTF8.GetString(UIScreenWorldAttachmentFileWriter.Prepare(
            envelope, [new UIScreenWorldAttachmentData { Element = "Badge" }]));

        Assert.EndsWith("}", written);
        Assert.Equal("Badge", (string)Parse(written)["world_attachments"]![0]!["element"]!);
    }

    /// <summary>Another program adds an entry, and the save of an edited XAML is accepted over it.</summary>
    private void AcceptOutside(string element)
    {
        _panel.CurrentDocument!.Root!.SetProperty("Width", "220");
        AddOutsideAttachment(element);
        _panel.AcceptExternalVersion(_panel.ReadExternalVersion());
        Assert.True(_panel.TrySaveDocument(out string error), error);
    }

    private void AssertWritten(params (string Element, Vector2 Offset)[] expected)
    {
        var asset = ReadBack();
        Assert.Empty(asset.WorldAttachmentFormatErrors);
        Assert.Equal(expected, asset.WorldAttachments.Select(attachment => (attachment.Element, attachment.Settings.Offset)));
    }

    private UIScreenAsset LoadFromDisk()
    {
        var asset = ReadBack();
        asset.FileName = "Hud.uiscreen";
        _panel.LoadAsset(asset, _assetPath);
        return asset;
    }

    // The logger list is global and has no removal: a test only reads the messages that name its own folder.
    private RecordingLogger Record()
    {
        var logger = new RecordingLogger();
        Logs.AddLogger(logger);
        return logger;
    }

    private sealed class RecordingLogger : ILogger
    {
        public ConcurrentQueue<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Enqueue(msg);
        public void WriteError(string msg) { }
    }

    private void AddOutsideAttachment(string element = "Late")
    {
        var outside = Parse(File.ReadAllText(_assetPath));
        if (outside["world_attachments"] is not JArray attachments)
        {
            outside["world_attachments"] = attachments = new JArray();
        }

        attachments.Add(new JObject { ["element"] = element });
        File.WriteAllText(_assetPath, outside.ToString());
    }

    private void SetOffset(Vector2 offset)
    {
        var changed = _panel.CurrentDocument!.WorldAttachments[0].Clone();
        changed.Settings = changed.Settings with { Offset = offset };
        _panel.CurrentDocument.SetWorldAttachments([changed, .. _panel.CurrentDocument.WorldAttachments.Skip(1)]);
    }

    private static Vector2 Offset(JObject envelope)
        => new((float)envelope["world_attachments"]![0]!["offset"]![0]!, (float)envelope["world_attachments"]![0]!["offset"]![1]!);

    private static JObject Parse(string text)
    {
        using var reader = new JsonTextReader(new StringReader(text)) { DateParseHandling = DateParseHandling.None };
        return JObject.Load(reader);
    }

    private UIScreenAsset ReadBack()
    {
        var asset = new UIScreenAsset();
        asset.Load(Parse(File.ReadAllText(_assetPath)));
        return asset;
    }

    private void Load(bool bom = false, string newLine = "\n")
    {
        File.WriteAllText(_xamlPath, """
<Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core" Width="200" Height="120">
  <Canvas>
    <TextBlock Name="Badge" Text="12" Visibility="Hidden" />
  </Canvas>
</Window>
""");
        string envelope = $$"""
{
  "id": "{{Guid.NewGuid()}}",
  "name": "Hud",
  "unknown_before": { "date": "2026-01-02T03:04:05Z", "values": [ 1, 2.50 ] },
  "source_xaml_file": {{JsonConvert.ToString(_xamlPath)}},
  "theme_name": "",
  "world_attachments": [
    { "element": "Badge", "pivot": [ 0.5, 1 ], "offset": [ 0, -4 ] }
  ],
  "unknown_after": "kept"
}

""";
        File.WriteAllText(_assetPath, envelope.ReplaceLineEndings(newLine), new UTF8Encoding(bom));
        var asset = ReadBack();
        asset.FileName = "Hud.uiscreen";
        _panel.LoadAsset(asset, _assetPath);
        Assert.Single(_panel.CurrentDocument!.WorldAttachments);
    }
}
