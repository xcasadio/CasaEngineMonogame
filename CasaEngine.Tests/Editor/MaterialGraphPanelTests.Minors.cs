using CasaEngine.EditorServices.MaterialGraphs;
using CasaEngine.Framework.Configuration;
using CasaEngine.Framework.Materials;
using CasaEngine.Tests.EditorServices.MaterialGraphs;
using Xunit;

namespace CasaEngine.Tests.Editor;

public sealed partial class MaterialGraphPanelTests
{
    [Fact]
    public void WithoutAutoApply_AGraphChangedSinceTheLastApply_SaysThePreviewIsOutOfDate()
    {
        var panel = Open(MaterialGraphSamples.Shield());
        panel.AutoApply = false;

        Add(panel, MaterialGraphNodeTypes.Fresnel);
        panel.Update();

        Assert.Contains("out of date", panel.CostText);
        Assert.True(panel.Apply());
        Assert.DoesNotContain("out of date", panel.CostText);
    }

    [Fact]
    public void NodesWithNoChosenPlace_DoNotCoverEachOther()
    {
        var panel = Open(new MaterialGraphBuilder().Graph);

        Assert.True(panel.TryAddNode(MaterialGraphNodeTypes.Time, panel.PositionBelowTheNodes(), out _, out string error), error);
        var first = panel.View.Document.Nodes[^1].Position;
        Assert.True(panel.TryAddNode(MaterialGraphNodeTypes.Time, panel.PositionBelowTheNodes(), out _, out error), error);

        Assert.True(panel.View.Document.Nodes[^1].Position.Y > first.Y);
    }

    [Fact]
    public void ARegenerationLeftByAProjectChange_SaysHowManyGraphsWereNotDone()
    {
        string project = EngineEnvironment.ProjectPath;
        var regeneration = new MaterialGraphRegeneration(["a.materialgraph", "b.materialgraph"]);
        try
        {
            EngineEnvironment.ProjectPath = Path.Combine(_folder, "other");

            Assert.True(regeneration.Update());
            Assert.Contains("2 graphs", regeneration.Summary);
        }
        finally
        {
            EngineEnvironment.ProjectPath = project;
        }
    }
}
