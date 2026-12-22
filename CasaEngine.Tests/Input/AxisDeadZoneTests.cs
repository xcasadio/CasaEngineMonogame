using CasaEngine.EditorServices;
using CasaEngine.Engine.Input;
using CasaEngine.Framework.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Newtonsoft.Json.Linq;
using Xunit;
using static CasaEngine.Tests.Input.GamePadRawStateTests;

namespace CasaEngine.Tests.Input;

/// <summary>The continuous dead zone of an analog entry, key <c>axis_dead_zone</c> (ADR-0342).</summary>
public sealed class AxisDeadZoneTests
{
    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(0.2f, 0f)]
    [InlineData(0.5f, 0.5f)]
    [InlineData(0.8f, 1f)]
    [InlineData(1f, 1f)]
    [InlineData(-0.5f, -0.5f)]
    [InlineData(-0.1f, 0f)]
    public void AnAxialDeadZone_RescalesTheAxisBetweenItsThresholds_AndKeepsItsSign(float value, float expected)
    {
        var zone = new AxisDeadZone(AxisDeadZoneShape.Axial, 0.2f, 0.8f);

        Assert.Equal(expected, zone.ApplyAxial(value), 5);
    }

    [Fact]
    public void ARadialDeadZone_RescalesTheLengthOfTheStick_AndKeepsItsDirection()
    {
        var zone = new AxisDeadZone(AxisDeadZoneShape.Radial, 0.2f, 0.8f);

        // Under the lower threshold, whatever the direction.
        Assert.Equal(0f, zone.ApplyRadial(new Vector2(0.1f, 0.1f), false));

        // A diagonal of length 0.5: rescaled to 0.5, direction kept.
        var diagonal = new Vector2(0.3f, 0.4f);
        Assert.Equal(0.3f, zone.ApplyRadial(diagonal, false), 5);
        Assert.Equal(0.4f, zone.ApplyRadial(diagonal, true), 5);

        // Beyond the upper threshold the length is 1.
        var full = new Vector2(0.6f, -0.8f) * 0.9f;
        Assert.Equal(0.6f, zone.ApplyRadial(full, false), 5);
        Assert.Equal(-0.8f, zone.ApplyRadial(full, true), 5);

        Assert.Equal(0f, zone.ApplyRadial(Vector2.Zero, true));
    }

    [Fact]
    public void AnAxialAndARadialDeadZone_DifferOnADiagonal()
    {
        // Each axis alone is under the lower threshold, the stick is not.
        var stick = new Vector2(0.25f, 0.25f);

        Assert.Equal(0f, new AxisDeadZone(AxisDeadZoneShape.Axial, 0.3f, 0.9f).ApplyAxial(stick.X));
        Assert.True(new AxisDeadZone(AxisDeadZoneShape.Radial, 0.3f, 0.9f).ApplyRadial(stick, false) > 0f);
    }

    [Fact]
    public void TheTriggers_AreTheRightTriggerMinusTheLeftOne_ThroughAnAxialDeadZone()
    {
        var zone = new AxisDeadZone(AxisDeadZoneShape.Axial, 0.1f, 0.9f);
        var state = new GamePadState(new GamePadThumbSticks(), new GamePadTriggers(0.2f, 0.7f), new GamePadButtons(), new GamePadDPad());

        Assert.Equal(0.5f, zone.Apply(AnalogAxis.Triggers, state), 5);
        Assert.Equal(0f, zone.Apply(AnalogAxis.MouseX, state));
    }

    [Theory]
    [InlineData(-0.1f, 0.5f)]
    [InlineData(0.5f, 0.5f)]
    [InlineData(0.6f, 0.5f)]
    [InlineData(0.2f, 1.1f)]
    [InlineData(float.NaN, 0.5f)]
    public void TheConstructor_RefusesInvalidThresholds(float lower, float upper)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new AxisDeadZone(AxisDeadZoneShape.Axial, lower, upper));
    }

    [Fact]
    public void TheAxesThatAcceptAShape()
    {
        Assert.True(AxisDeadZone.Accepts(AnalogAxis.LeftStickX, AxisDeadZoneShape.Radial));
        Assert.True(AxisDeadZone.Accepts(AnalogAxis.RightStickY, AxisDeadZoneShape.Axial));
        Assert.True(AxisDeadZone.Accepts(AnalogAxis.Triggers, AxisDeadZoneShape.Axial));
        Assert.False(AxisDeadZone.Accepts(AnalogAxis.Triggers, AxisDeadZoneShape.Radial));
        Assert.False(AxisDeadZone.Accepts(AnalogAxis.MouseX, AxisDeadZoneShape.Axial));
        Assert.False(AxisDeadZone.Accepts(AnalogAxis.MouseWheel, AxisDeadZoneShape.Axial));
    }

    [Fact]
    public void AnEntryWithADeadZone_ReadsTheRawStick_ThenInvertsIt_ThenComparesItWithItsPressThreshold()
    {
        var provider = new FakeGamePadStateProvider { FilteredLeft = Vector2.Zero, RawLeft = new Vector2(-0.5f, 0f) };
        var pads = new GamePadManager();
        var mapping = new InputMapping
        {
            ButtonBehavior = ButtonBehaviors.AnalogInput,
            AnalogAxis = AnalogAxis.LeftStickX,
            Invert = true,
            DeadZone = 0.4f,
            AxisDeadZone = new AxisDeadZone(AxisDeadZoneShape.Axial, 0.2f, 0.8f),
        };

        pads.Update(provider, 0.016f);
        mapping.Update(new KeyboardManager(), new MouseManager(), pads);

        Assert.Equal(0.5f, mapping.Value, 5);
        Assert.True(mapping.Pressed);
    }

    [Fact]
    public void AnEntryWithoutADeadZone_ReadsTheFilteredStick_AndNeverTheRawState()
    {
        var provider = new FakeGamePadStateProvider { FilteredLeft = new Vector2(0.3f, 0f), RawLeft = new Vector2(0.9f, 0f) };
        var pads = new GamePadManager();
        var mapping = new InputMapping { ButtonBehavior = ButtonBehaviors.AnalogInput, AnalogAxis = AnalogAxis.LeftStickX, DeadZone = 0.75f };

        pads.Update(provider, 0.016f);
        mapping.Update(new KeyboardManager(), new MouseManager(), pads);

        Assert.Equal(0.3f, mapping.Value, 5);
        Assert.False(mapping.Pressed);
        Assert.Equal(0, provider.RawReads);
    }

    [Fact]
    public void UpdatingAnEntryWithADeadZone_DoesNotAllocate()
    {
        var provider = new FakeGamePadStateProvider { RawLeft = new Vector2(0.3f, 0.4f) };
        var pads = new GamePadManager();
        var keyboard = new KeyboardManager();
        var mouse = new MouseManager();
        var mapping = new InputMapping
        {
            ButtonBehavior = ButtonBehaviors.AnalogInput,
            AnalogAxis = AnalogAxis.LeftStickY,
            DeadZone = 0.5f,
            AxisDeadZone = new AxisDeadZone(AxisDeadZoneShape.Radial, 0.1f, 0.9f),
        };
        for (int i = 0; i < 20; i++)
        {
            pads.Update(provider, 0.016f);
            mapping.Update(keyboard, mouse, pads);
        }

        long before = AllocationWindow.Start();
        for (int i = 0; i < 1000; i++)
        {
            pads.Update(provider, 0.016f);
            mapping.Update(keyboard, mouse, pads);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void TheKey_IsLoaded_AndWrittenBackOnlyWhenItIsSet()
    {
        var mapping = new ButtonsMapping();
        mapping.Load(Mapping(
            Entry("Move", "LeftStickX", """{ "shape": "Radial", "lower": 0.2, "upper": 0.9 }"""),
            Entry("Plain", "LeftStickY", null)));

        var zone = mapping.Buttons[0].AxisDeadZone;
        Assert.Equal(AxisDeadZoneShape.Radial, zone.Shape);
        Assert.Equal(0.2f, zone.Lower, 5);
        Assert.Equal(0.9f, zone.Upper, 5);
        Assert.Null(mapping.Buttons[1].AxisDeadZone);

        Assert.True(EditorAssetJsonSerializer.TrySerialize(mapping, out var document));
        var written = (JArray)document["buttons"]!;
        Assert.Equal("Radial", written[0]["axis_dead_zone"]!["shape"]!.Value<string>());
        Assert.False(((JObject)written[1]).ContainsKey("axis_dead_zone"));

        var reloaded = new ButtonsMapping();
        reloaded.Load(document);
        Assert.Equal(AxisDeadZoneShape.Radial, reloaded.Buttons[0].AxisDeadZone.Shape);
        Assert.Equal(0.9f, reloaded.Buttons[0].AxisDeadZone.Upper, 5);
        Assert.Null(reloaded.Buttons[1].AxisDeadZone);
    }

    [Theory]
    [InlineData("LeftStickX", "3", "must be an object")]
    [InlineData("LeftStickX", """{ "lower": 0.2, "upper": 0.9 }""", "shape")]
    [InlineData("LeftStickX", """{ "shape": "Round", "lower": 0.2, "upper": 0.9 }""", "shape")]
    [InlineData("LeftStickX", """{ "shape": "Axial", "upper": 0.9 }""", "'lower'")]
    [InlineData("LeftStickX", """{ "shape": "Axial", "lower": 0.2 }""", "'upper'")]
    [InlineData("LeftStickX", """{ "shape": "Axial", "lower": "0.2", "upper": 0.9 }""", "lower must be a number")]
    [InlineData("LeftStickX", """{ "shape": "Axial", "lower": 0.9, "upper": 0.2 }""", "0 <= lower < upper <= 1")]
    [InlineData("LeftStickX", """{ "shape": "Axial", "lower": 0.2, "upper": 1.5 }""", "0 <= lower < upper <= 1")]
    [InlineData("Triggers", """{ "shape": "Radial", "lower": 0.2, "upper": 0.9 }""", "accepts Axial only")]
    [InlineData("MouseX", """{ "shape": "Axial", "lower": 0.2, "upper": 0.9 }""", "mouse axis")]
    public void AMalformedDeadZone_FailsTheLoad_NamingTheEntryAndTheProblem(string axis, string zone, string expected)
    {
        var error = Assert.Throws<InvalidDataException>(() => new ButtonsMapping().Load(Mapping(Entry("Move", axis, zone))));

        Assert.Contains("'Move'", error.Message);
        Assert.Contains(expected, error.Message);
    }

    [Fact]
    public void ADeadZone_OnADigitalEntry_FailsTheLoad()
    {
        var entry = Entry("Submit", "LeftStickX", """{ "shape": "Axial", "lower": 0.2, "upper": 0.9 }""");
        entry["button_behavior"] = "DigitalInput";

        var error = Assert.Throws<InvalidDataException>(() => new ButtonsMapping().Load(Mapping(entry)));

        Assert.Contains("'Submit'", error.Message);
        Assert.Contains("analog entry", error.Message);
    }

    private static JObject Entry(string name, string axis, string? zone)
    {
        var entry = JObject.Parse($$"""
            {
              "id": "{{Guid.NewGuid()}}",
              "name": "{{name}}",
              "game_pad_number": "One",
              "button_behavior": "AnalogInput",
              "analog_axis": "{{axis}}",
              "invert": false,
              "dead_zone": 0.5,
              "key_button": { "key": "None", "game_pad_button": "None", "mouse_button": "LeftButton", "input_device": "Keyboard" },
              "alternative_key_button": { "key": "None", "game_pad_button": "None", "mouse_button": "LeftButton", "input_device": "GamePad" }
            }
            """);
        if (zone != null)
        {
            entry["axis_dead_zone"] = JToken.Parse(zone);
        }

        return entry;
    }

    private static JObject Mapping(params JObject[] entries)
    {
        var document = new JObject
        {
            ["id"] = "15eedf05-d2ad-4a26-b7f2-1f95c482fb17",
            ["name"] = "Mapping",
            ["buttons"] = new JArray(entries),
        };
        return document;
    }
}
