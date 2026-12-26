using CasaEngine.Framework.Input;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Input;

public sealed class InputMappingErrorTests
{
    [Fact]
    public void AnUnknownKeyNamesTheActionTheKeyAndTheValue()
    {
        var entry = Entry();
        entry["key_button"]!["key"] = "Spacee";

        AssertNamed(entry, "'Jump'", "key_button.key", "Spacee");
    }

    [Theory]
    [InlineData("key_button", "mouse_button")]
    [InlineData("alternative_key_button", "input_device")]
    public void AnAbsentKeyOfAButtonNamesTheActionAndTheKey(string button, string key)
    {
        var entry = Entry();
        ((JObject)entry[button]!).Remove(key);

        AssertNamed(entry, "'Jump'", $"{button}.{key}");
    }

    [Theory]
    [InlineData("key_button")]
    [InlineData("dead_zone")]
    [InlineData("button_behavior")]
    public void AnAbsentKeyOfTheEntryNamesTheActionAndTheKey(string key)
    {
        var entry = Entry();
        entry.Remove(key);

        AssertNamed(entry, "'Jump'", key);
    }

    private static void AssertNamed(JObject entry, params string[] parts)
    {
        var exception = Assert.Throws<InvalidDataException>(() => new InputMapping().Load(entry));

        Assert.All(parts, part => Assert.Contains(part, exception.Message));
    }

    private static JObject Entry() => JObject.Parse("""
        {
          "id": "6a1c4c1e-0d0f-4c4e-9a53-3c2c2a5c9b11", "name": "Jump",
          "game_pad_number": "One", "button_behavior": "DigitalInput", "analog_axis": "MouseX",
          "invert": false, "dead_zone": 0.75,
          "key_button": { "key": "Space", "game_pad_button": "A", "mouse_button": "LeftButton", "input_device": "Keyboard" },
          "alternative_key_button": { "key": "None", "game_pad_button": "A", "mouse_button": "LeftButton", "input_device": "GamePad" }
        }
        """);
}
