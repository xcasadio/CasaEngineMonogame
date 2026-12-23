using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Controls.ComponentEditors;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Animation;
using CasaEngine.Tests.ContentBrowser;
using MGUI.Core.UI.Inspector;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>The directional animations of an animated sprite, chosen in the inspector of the component.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class AnimatedSpriteComponentEditorTests : IDisposable
{
    private const string Category = "Directional Animations";
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "animated-sprite-component-editor-tests");
    private static readonly Guid SetId = AnimatedSpriteDirectionalAnimationTests.SetId;
    private static readonly Guid OtherId = Guid.Parse("d3000000-0000-0000-0000-000000000001");

    private int _refreshes;

    public AnimatedSpriteComponentEditorTests() => EditorHistoryService.Current.Remove(Context);

    public void Dispose()
    {
        EditorHistoryService.Current.IsSuspended = false;
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
    }

    private static EditorHistoryStack Stack => EditorHistoryService.Current.GetOrCreate(Context);

    private InspectorTree Build(AnimatedSpriteComponent component)
        => ComponentEditorRegistry.Create(null, component, () => _refreshes++, Context).BuildTree();

    private bool Set(AnimatedSpriteComponent component, string row, Guid id)
    {
        Assert.True(Build(component).TryFind($"{Category}/{row}", out InspectorNode node), row);
        Assert.Equal(EntityDetailsPanel.GetAssetEditorKey("directionalAnim2d"), node.Property.EditorKey);
        return Assert.IsAssignableFrom<IInspectorProperty<Guid>>(node.Property).TrySetValue(id);
    }

    [Fact]
    public void TheRows_AddReplaceAndRemoveASet_AndUndoPutsEachListBack()
    {
        var component = new AnimatedSpriteComponent();

        Assert.True(Set(component, "Add", SetId));
        Assert.True(Set(component, "Add", OtherId));
        Assert.Equal(new[] { SetId, OtherId }, component.DirectionalAnimationAssetIds);
        Assert.True(Set(component, "Set0", OtherId));
        Assert.Equal(new[] { OtherId, OtherId }, component.DirectionalAnimationAssetIds);
        Assert.True(Set(component, "Set0", Guid.Empty));
        Assert.Equal(new[] { OtherId }, component.DirectionalAnimationAssetIds);
        Assert.Equal(4, _refreshes);

        Stack.Undo();
        Assert.Equal(new[] { OtherId, OtherId }, component.DirectionalAnimationAssetIds);
        Stack.Undo();
        Stack.Undo();
        Assert.Equal(new[] { SetId }, component.DirectionalAnimationAssetIds);
        Stack.Undo();
        Assert.Empty(component.DirectionalAnimationAssetIds);
        Assert.False(Stack.CanUndo);

        Stack.Redo();
        Assert.Equal(new[] { SetId }, component.DirectionalAnimationAssetIds);
    }

    [Fact]
    public void TheSameValue_AddsNoEntry_AndAPlaySessionRefusesAnEdit()
    {
        var component = new AnimatedSpriteComponent();
        component.DirectionalAnimationAssetIds.Add(SetId);

        Assert.True(Set(component, "Set0", SetId));
        Assert.True(Set(component, "Add", Guid.Empty));
        Assert.False(Stack.CanUndo);

        EditorHistoryService.Current.IsSuspended = true;
        Assert.False(Set(component, "Add", OtherId));
        Assert.Equal(new[] { SetId }, component.DirectionalAnimationAssetIds);
    }

    [Fact]
    public void InAWorld_TheChosenSetIsLoaded_AndUndoUnloadsIt()
    {
        var component = AnimatedSpriteClockTestHost.Create(out var world, out _);
        AnimatedSpriteDirectionalAnimationTests.UseAssets(world);
        component.InitializeWithWorld(world);

        Assert.True(Set(component, "Add", SetId));
        Assert.Equal("walk", component.CurrentDirectionalAnimation.DirectionalAnimation2dData.Name);

        Stack.Undo();
        Assert.Empty(component.DirectionalAnimations);
        Assert.Null(component.CurrentDirectionalAnimation);

        Stack.Redo();
        Assert.Single(component.DirectionalAnimations);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ASetThatCannotBeLoaded_IsRefused_AndTheComponentKeepsWhatItHad(bool sameNameTwice)
    {
        var component = AnimatedSpriteClockTestHost.Create(out var world, out _);
        AnimatedSpriteDirectionalAnimationTests.UseAssets(world);
        component.DirectionalAnimationAssetIds.Add(SetId);
        component.InitializeWithWorld(world);

        Assert.False(Set(component, "Add", sameNameTwice ? SetId : OtherId));

        Assert.Equal(new[] { SetId }, component.DirectionalAnimationAssetIds);
        Assert.Equal("walk", component.CurrentDirectionalAnimation.DirectionalAnimation2dData.Name);
        Assert.False(Stack.CanUndo);
        Assert.Equal(0, _refreshes);
    }

    [Fact]
    public void ThePicker_ListsTheSetsOnly()
    {
        AssetCatalog.ClearInternal();
        try
        {
            foreach (var (id, fileName) in new[] { (SetId, "walk.directionalAnim2d"), (OtherId, "walk_front.anim2d") })
            {
                AssetCatalog.AddInternal(new AssetInfo(id) { Name = fileName, FileName = fileName, AssetType = AssetInfo.InferAssetType(fileName) });
            }

            Assert.True(Build(new AnimatedSpriteComponent()).TryFind($"{Category}/Add", out InspectorNode node));
            var window = ContentBrowserViewTestHarness.Create(400, 400, surfaceHeight: 400).Window;
            var editor = Assert.IsType<EditorAssetValueEditor>(EntityDetailsPanel.CreateInspectorRegistry().Resolve(node.Property)(window));

            Assert.Equal(new[] { SetId }, editor.Selector.GetPickableAssets().Select(info => info.Id));
        }
        finally
        {
            AssetCatalog.ClearInternal();
        }
    }
}
