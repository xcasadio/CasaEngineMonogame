using CasaEngine.EditorServices.MaterialGraphs;
using CasaEngine.Framework.Materials.Runtime;
using Microsoft.Xna.Framework;
using Xunit;
using Type = CasaEngine.EditorServices.MaterialGraphs.MaterialGraphValueType;

namespace CasaEngine.Tests.EditorServices.MaterialGraphs;

public sealed class MaterialGraphValidationTests
{
    private static readonly Type[] Carried = [Type.Float, Type.Vector2, Type.Vector3, Type.Vector4, Type.Color];

    [Fact]
    public void ALinkIsAllowed_BetweenEqualTypesAndFromANumber_AndNothingElse()
    {
        foreach (var from in Carried)
        {
            foreach (var to in Carried)
            {
                Assert.Equal(from == to || from == Type.Float, MaterialGraphNodeDescription.CanConnect(from, to));
            }

            Assert.True(MaterialGraphNodeDescription.CanConnect(from, Type.Generic));
        }
    }

    [Fact]
    public void EveryNodeType_HasOneDescription()
    {
        Assert.Equal(MaterialGraphNodeTypes.All.Order(), MaterialGraphNodeDescription.All.Select(description => description.Type).Order());
        Assert.All(MaterialGraphNodeDescription.All, description =>
        {
            Assert.Equal(description.Inputs.Count, description.Inputs.Select(port => port.Name).Distinct().Count());
            Assert.Equal(description.Outputs.Count, description.Outputs.Select(port => port.Name).Distinct().Count());
        });
    }

    [Fact]
    public void ANumberIsCopiedOverAColour_AndAColourIsRefusedWhereANumberIsExpected()
    {
        var builder = new MaterialGraphBuilder();
        builder.Node("n", "number");
        builder.Node("c", "color");
        builder.Link("n.value", "out.color").Link("c.color", "out.opacity");

        var result = MaterialGraphValidation.Validate(builder.Graph);

        var problem = Assert.Single(result.Problems);
        Assert.Equal(("out", "opacity", true), (problem.NodeId, problem.Port, problem.Blocks));
        Assert.False(result.CanGenerate);
    }

    [Fact]
    public void ANodeTakesTheTypeOfWhatFeedsIt_AndTwoSizesAreRefused()
    {
        var builder = new MaterialGraphBuilder();
        builder.Node("c", "color");
        builder.Node("u", "uv");
        builder.Node("n", "number");
        builder.Node("add", "add");
        builder.Link("n.value", "add.a").Link("c.color", "add.b").Link("add.value", "out.color");
        var valid = MaterialGraphValidation.Validate(builder.Graph);
        Assert.Empty(valid.Problems);
        MaterialGraphNodeDescription.TryGet("add", out var add);
        Assert.Equal(Type.Color, valid.TypeOf("add", add.Outputs[0]));

        builder.Graph.Links.RemoveAll(link => link.Input == "a" || link.To == "out");
        builder.Link("u.uv", "add.a");
        builder.Link("add.value", "out.emissive");

        var problem = Assert.Single(MaterialGraphValidation.Validate(builder.Graph).Problems, found => found.NodeId == "add");
        Assert.Equal(("add", "b"), (problem.NodeId, problem.Port));
    }

    [Fact]
    public void AValueTypedOnAnInput_FollowsTheSameRule()
    {
        var builder = new MaterialGraphBuilder();
        builder.Graph.Nodes[0].Inputs["opacity"] = MaterialValue.FromVector2(Vector2.One);
        builder.Graph.Nodes[0].Inputs["alpha"] = MaterialValue.FromFloat(1f);

        var problems = MaterialGraphValidation.Validate(builder.Graph).Problems;

        Assert.Equal(new[] { "alpha", "opacity" }, problems.Select(problem => problem.Port).Order());
    }

    [Fact]
    public void ALoop_IsRefusedOnItsNodes()
    {
        var builder = new MaterialGraphBuilder();
        builder.Node("a", "add");
        builder.Node("b", "add");
        builder.Link("a.value", "b.a").Link("b.value", "a.a").Link("b.value", "out.opacity");

        var problems = MaterialGraphValidation.Validate(builder.Graph).Problems;

        Assert.Contains(problems, problem => problem.NodeId == "a" && problem.Blocks);
        Assert.Contains(problems, problem => problem.NodeId == "b" && problem.Blocks);
    }

    [Theory]
    [InlineData("n.value", "out.color", "n.value", "out.color")]
    [InlineData("n.valeur", "out.color", null, null)]
    [InlineData("n.value", "out.colour", null, null)]
    public void ASecondLinkOrAPortThatIsNotThere_IsRefused(string from, string to, string secondFrom, string secondTo)
    {
        var builder = new MaterialGraphBuilder();
        builder.Node("n", "number");
        builder.Link(from, to);
        if (secondFrom != null)
        {
            builder.Link(secondFrom, secondTo);
        }

        Assert.False(MaterialGraphValidation.Validate(builder.Graph).CanGenerate);
    }

    [Theory]
    [InlineData("", "a")]
    [InlineData("1a", "a")]
    [InlineData("two words", "a")]
    [InlineData("A", "a")]
    [InlineData("tint\n", "other")]
    public void AKeyThatIsNotANameOfCodeOrIsTwice_IsRefused(string first, string second)
    {
        var builder = new MaterialGraphBuilder();
        builder.Node("x", "number").Key = first.Length == 0 ? null : first;
        builder.Node("y", "number").Key = second;

        Assert.False(MaterialGraphValidation.Validate(builder.Graph).CanGenerate);
    }

    [Theory]
    [InlineData(6, 0, true)]
    [InlineData(7, 1, true)]
    [InlineData(16, 1, true)]
    [InlineData(17, 1, false)]
    public void TheTexturesThatReachTheSurface_AreCounted(int textures, int problems, bool canGenerate)
    {
        var builder = new MaterialGraphBuilder();
        var last = "out.color";
        for (int i = 0; i < textures; i++)
        {
            builder.Node($"t{i:D2}", "texture");
            builder.Node($"a{i:D2}", "add");
            builder.Link($"t{i:D2}.color", $"a{i:D2}.a").Link($"a{i:D2}.value", last);
            last = $"a{i:D2}.b";
        }

        // Not wired: neither counted nor written.
        builder.Node("alone", "texture");

        var result = MaterialGraphValidation.Validate(builder.Graph);

        Assert.Equal(problems, result.Problems.Count(problem => problem.Message.Contains("textures")));
        Assert.Equal(canGenerate, result.CanGenerate);
        Assert.DoesNotContain(result.Reached, node => node.Id == "alone");
        Assert.Equal("out", result.Reached[^1].Id);
    }

    [Fact]
    public void AMaskedCutAndManySettings_OnlyWarn()
    {
        var builder = new MaterialGraphBuilder();
        var last = "out.color";
        for (int i = 0; i < 17; i++)
        {
            builder.Node($"p{i:D2}", "number");
            builder.Node($"a{i:D2}", "add");
            builder.Link($"p{i:D2}.value", $"a{i:D2}.a").Link($"a{i:D2}.value", last);
            last = $"a{i:D2}.b";
        }

        builder.Node("m", "noise");
        builder.Link("m.value", "out.opacity_mask");

        var result = MaterialGraphValidation.Validate(builder.Graph);

        Assert.True(result.CanGenerate);
        Assert.Contains(result.Problems, problem => problem.Message.Contains("settings"));
        Assert.Contains(result.Problems, problem => problem.Port == "opacity_mask" && problem.Message.Contains("cast_shadows"));
    }
}
