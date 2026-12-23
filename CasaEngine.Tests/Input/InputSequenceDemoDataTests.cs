using System.IO;
using System.Text.RegularExpressions;
using CasaEngine.Framework.Input;
using CasaEngine.Tests.UI;
using Microsoft.Xna.Framework.Input;
using Newtonsoft.Json.Linq;
using Xunit;
using static CasaEngine.Tests.Input.InputSequenceRig;

namespace CasaEngine.Tests.Input;

/// <summary>The mapping of the input sequence demo: it loads, it has what the demo reads, and its moves can be made.</summary>
public class InputSequenceDemoDataTests
{
    private static readonly string DemosDirectory = Path.Combine(DemoScreenXamlTests.RepositoryRoot(), "CasaEngine.Demos");

    private static ButtonsMapping Load()
    {
        var mapping = new ButtonsMapping();
        mapping.Load(JObject.Parse(File.ReadAllText(Path.Combine(DemosDirectory, "Content", "input-sequences.buttonsMapping"))));
        return mapping;
    }

    [Fact]
    public void TheDemoReadsEverySequenceOfItsFile_AndNothingElse()
    {
        string source = File.ReadAllText(Path.Combine(DemosDirectory, "Demos", "InputSequenceDemo.cs"));
        var read = Regex.Matches(source, @"TryConsumeAction\(([^,]*),").SelectMany(call => Regex.Matches(call.Groups[1].Value, "\"([^\"]+)\"")).Select(name => name.Groups[1].Value);

        Assert.Equal(Load().Sequences.Select(sequence => sequence.Name).Append("Attack").Order(), read.Order());
    }

    [Theory]
    [InlineData("DashLeft", Left, (Buttons)0, Left)]
    [InlineData("FireballRight", Down, Down | Right, Right, Right | Attack)]
    [InlineData("FireballLeft", Down, (Buttons)0, Left, (Buttons)0, Attack)]
    [InlineData("RushRight", Right, Right | Attack)]
    [InlineData("Spin", Up, Right, Down, Left, Up)]
    [InlineData("Spin", Buttons.LeftThumbstickUp, Buttons.LeftThumbstickRight, Buttons.LeftThumbstickDown, Buttons.LeftThumbstickLeft, Buttons.LeftThumbstickUp)]
    [InlineData("Struggle", Attack, (Buttons)0, Attack, (Buttons)0, Attack, (Buttons)0, Attack, (Buttons)0, Attack, (Buttons)0, Attack)]
    public void EachMove_CanBeMade_OnTheGamepad(string sequence, params Buttons[] held)
    {
        var rig = new InputSequenceRig(60);
        rig.Mappings.Load(Load);
        rig.Step();

        for (int i = 0; i < held.Length; i++)
        {
            Assert.False(rig.Input.TryConsumeAction(sequence, 0.1f));
            rig.Hold(held[i], 0.1);
        }

        Assert.True(rig.Input.TryConsumeAction(sequence, 0.1f));
    }
}
