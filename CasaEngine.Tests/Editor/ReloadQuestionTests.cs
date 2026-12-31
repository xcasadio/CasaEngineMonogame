using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Controls;
using CasaEngine.Engine.Environment;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The Reload button of a document asks before it drops unsaved changes.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ReloadQuestionTests : IDisposable
{
    private const string MissingFile = "missing.asset";

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "casa-reload-question-" + Guid.NewGuid().ToString("N"));
    private readonly MGWindow _window = new(HeadlessUiTestHarness.NewDesktop().Desktop, 0, 0, 640, 480);

    public ReloadQuestionTests()
    {
        Directory.CreateDirectory(_directory);
        EngineEnvironment.ProjectPath = _directory;
    }

    public void Dispose()
    {
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_directory, recursive: true);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sound(bool modified)
    {
        using var panel = new SoundAssetInspectorPanel(_window);
        panel.IsModifiedSource = () => modified;
        var asked = new List<Action>();
        panel.AskDiscardChanges = asked.Add;

        AssertReload(panel, panel.CreateInspectorContent(), modified, asked);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnimationClip(bool modified)
    {
        using var panel = new AnimationClipPreviewPanel(_window, null, (HostedEditorGameAdapter)RuntimeHelpers.GetUninitializedObject(typeof(HostedEditorGameAdapter)));
        panel.IsModifiedSource = () => modified;
        var asked = new List<Action>();
        panel.AskDiscardChanges = asked.Add;

        AssertReload(panel, panel.CreateInspectorContent(), modified, asked);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StaticModel(bool modified)
    {
        using var panel = new StaticModelAssetDocumentPanel(_window, null, null);
        panel.IsModifiedSource = () => modified;
        var asked = new List<Action>();
        panel.AskDiscardChanges = asked.Add;

        AssertReload(panel, panel.CreateInspectorContent(), modified, asked);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Texture(bool modified)
    {
        using var panel = new TextureAssetDocumentPanel(_window, null);
        panel.IsModifiedSource = () => modified;
        var asked = new List<Action>();
        panel.AskDiscardChanges = asked.Add;

        AssertReload(panel, panel.CreateInspectorContent(), modified, asked);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void VisualEffect(bool modified)
    {
        using var panel = new VisualEffectAssetInspectorPanel(_window, null, null);
        panel.IsModifiedSource = () => modified;
        var asked = new List<Action>();
        panel.AskDiscardChanges = asked.Add;

        AssertReload(panel, panel.CreateInspectorContent(), modified, asked);
    }

    // The file of the document is missing, so a reload that runs says so in the panel.
    private static void AssertReload(object panel, MGElement content, bool modified, List<Action> asked)
    {
        panel.GetType().GetField("_loadedRelativePath", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(panel, MissingFile);
        var button = content.TraverseVisualTree().OfType<MGButton>()
            .Single(candidate => candidate.TraverseVisualTree().OfType<MGTextBlock>().Any(text => text.Text == "Reload"));
        var before = Texts(content);

        button.Command(button);

        if (!modified)
        {
            Assert.Empty(asked);
            Assert.NotEqual(before, Texts(content));
            return;
        }

        var discard = Assert.Single(asked);
        Assert.Equal(before, Texts(content));

        discard();

        Assert.NotEqual(before, Texts(content));
    }

    private static string Texts(MGElement content)
        => string.Join("\n", content.TraverseVisualTree().OfType<MGTextBlock>().Select(text => text.Text));
}
