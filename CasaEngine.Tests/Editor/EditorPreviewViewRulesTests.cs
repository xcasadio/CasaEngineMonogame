using System.Collections.Generic;
using CasaEngine.Editor.Runtime;
using CasaEngine.Framework.Scene.Entities;
using Xunit;

namespace CasaEngine.Tests.Editor;

public sealed class EditorPreviewViewRulesTests
{
    [Theory]
    [InlineData(false, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    public void ShouldShowGizmo_HidesItOnlyOnAPreviewWithoutAGizmo(bool hasWorldOverride, bool enablePreviewGizmo, bool expected)
    {
        Assert.Equal(expected, EditorPreviewViewRules.ShouldShowGizmo(hasWorldOverride, enablePreviewGizmo));
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    public void ShouldClickSelectPreview_OnlyWithASelectionAndNoGizmo(bool enableSelection, bool enableGizmo, bool expected)
    {
        Assert.Equal(expected, EditorPreviewViewRules.ShouldClickSelectPreview(enableSelection, enableGizmo));
    }

    [Fact]
    public void ResolveClickTarget_TakesThePreviewSubjectOverTheFirstEntity()
    {
        var light = new Entity();
        var subject = new Entity();
        var entities = new List<Entity> { light, subject };

        Assert.Same(subject, EditorPreviewViewRules.ResolveClickTarget(entities, () => subject));
    }

    [Fact]
    public void ResolveClickTarget_WithoutASubjectProvider_TakesTheFirstEntity()
    {
        var first = new Entity();
        var entities = new List<Entity> { first, new Entity() };

        Assert.Same(first, EditorPreviewViewRules.ResolveClickTarget(entities, null));
    }

    [Fact]
    public void ResolveClickTarget_IsNullForAnEmptyWorldOrAMissingSubject()
    {
        Assert.Null(EditorPreviewViewRules.ResolveClickTarget(new List<Entity>(), () => new Entity()));
        Assert.Null(EditorPreviewViewRules.ResolveClickTarget(new List<Entity> { new Entity() }, () => null));
    }
}
