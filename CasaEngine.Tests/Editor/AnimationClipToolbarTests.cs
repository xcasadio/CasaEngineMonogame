using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// Root Motion and Blend Weight are view settings of the clip document, in the toolbar above its viewport (ADR-0558): the preview
/// follows them and the editor history never sees them. The editor history is global state, hence the serialized collection.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class AnimationClipToolbarTests : IDisposable
{
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.AnimationClip, "animation-clip-toolbar-tests");

    public AnimationClipToolbarTests()
    {
        EditorHistoryService.Current.Remove(Context);
    }

    public void Dispose()
    {
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
    }

    // Clips blended together must share one skeleton.
    private static readonly SkeletonDefinition Skeleton = new(new[] { new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity, 0) });

    private static AnimationClip Clip(string name) => new(name, Skeleton, Array.Empty<JointAnimationTrack>(), 2f);

    private static AnimationClipPreviewPanel Open()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 640, 480);
        desktop.Windows.Add(window);

        var runtime = (HostedEditorGameAdapter)RuntimeHelpers.GetUninitializedObject(typeof(HostedEditorGameAdapter));
        var document = new AnimationClipPreviewPanel(window, null, runtime);
        document.SetHistoryContextId(Context.Id);
        AnimationClip clip = Clip("Walk");
        Set(document, "_selectedClip", clip);
        Set(document, "_selectedClipNode", new AnimationClipNode(clip));
        Set(document, "_blendReferenceClip", Clip("Run"));
        Set(document, "_skinnedMeshComponent", new SkinnedMeshComponent());
        window.SetContent(document.CreateContent());
        return document;
    }

    private static void Set(AnimationClipPreviewPanel document, string field, object value)
        => typeof(AnimationClipPreviewPanel).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(document, value);

    private static T Get<T>(AnimationClipPreviewPanel document, string field)
        => (T)typeof(AnimationClipPreviewPanel).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(document)!;

    [Fact]
    public void BlendWeightIsShownInTheBlendModeOnly()
    {
        var document = Open();
        Assert.Equal(Visibility.Collapsed, document.BlendWeightGroup.Visibility);

        Assert.True(document.SetBlendMode(true));
        Assert.Equal(Visibility.Visible, document.BlendWeightGroup.Visibility);
        Assert.Equal(0.5f, document.BlendWeightSlider.Value);

        Assert.True(document.SetBlendMode(false));
        Assert.Equal(Visibility.Collapsed, document.BlendWeightGroup.Visibility);
    }

    [Fact]
    public void ThePreviewFollowsTheSettings()
    {
        var document = Open();
        var blendNode = new LinearBlendAnimationNode(new AnimationClipNode(Clip("Run")), new AnimationClipNode(Clip("Walk")), 0.5f);
        Set(document, "_linearBlendNode", blendNode);

        document.BlendWeightSlider.Value = 0.25f;
        document.RootMotionCheckBox.IsChecked = true;

        Assert.Equal(0.25f, blendNode.Weight);
        Assert.True(Get<bool>(document, "_applyRootMotion"));
    }

    [Fact]
    public void TheSettingsAddNoHistoryEntry()
    {
        var document = Open();
        document.SetBlendMode(true);

        document.BlendWeightSlider.Value = 0.9f;
        document.RootMotionCheckBox.IsChecked = true;

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.False(EditorHistoryService.Current.Undo());
    }
}
