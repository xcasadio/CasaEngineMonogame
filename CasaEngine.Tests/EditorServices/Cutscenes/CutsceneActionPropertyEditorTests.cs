using System.Globalization;
using System.Reflection;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Cutscenes;

public sealed class CutsceneActionPropertyEditorTests
{
    private static readonly string[] ActionTypes = typeof(CutsceneActionTypes)
        .GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy)
        .Where(field => field is { IsLiteral: true, IsInitOnly: false } && field.FieldType == typeof(string))
        .Select(field => (string)field.GetRawConstantValue()!)
        .ToArray();

    public static IEnumerable<object[]> EveryProperty()
    {
        foreach (string type in ActionTypes)
        {
            foreach (var property in CutsceneActionPropertyEditor.GetProperties(type))
            {
                yield return [type, property.Key];
            }
        }
    }

    [Fact]
    public void TheActionTypesAreAllFound()
    {
        Assert.True(ActionTypes.Length >= 22);
        Assert.Contains(CutsceneActionTypes.FadeScreen, ActionTypes);
        Assert.Contains(CutsceneActionTypes.PlaySound, ActionTypes);
    }

    [Fact]
    public void EveryActionType_HasEditablePropertiesOrANamedExemption()
    {
        foreach (string type in ActionTypes)
        {
            bool hasProperties = CutsceneActionPropertyEditor.GetProperties(type).Count > 0;
            bool isExempt = CutsceneActionPropertyEditor.ExemptActionTypes.Contains(type);

            Assert.True(hasProperties != isExempt, $"{type} must have editable properties, or be a named exemption, not both.");
        }

        Assert.Equal([CutsceneActionTypes.Sequence, CutsceneActionTypes.Parallel], CutsceneActionPropertyEditor.ExemptActionTypes);
    }

    [Fact]
    public void AnUnknownAction_IsExemptAndHasNoProperty()
    {
        var unknown = new UnknownCutsceneActionData("Wait");

        Assert.True(CutsceneActionPropertyEditor.IsExempt(unknown));
        Assert.Empty(CutsceneActionPropertyEditor.GetProperties(unknown));
        Assert.True(CutsceneActionPropertyEditor.IsExempt(new SequenceCutsceneActionData()));
        Assert.True(CutsceneActionPropertyEditor.IsExempt(new ParallelCutsceneActionData()));
        Assert.False(CutsceneActionPropertyEditor.IsExempt(new WaitCutsceneActionData()));
    }

    [Fact]
    public void TheProperties_AreTheKeysSaveWritesForAFullyFilledAction()
    {
        foreach (string type in ActionTypes)
        {
            var action = CreateAction(type);
            foreach (var property in CutsceneActionPropertyEditor.GetProperties(action))
            {
                // The last enum name is never the default of an optional key, so Save writes it. A camera shot (ADR-0355), a
                // camera shake (ADR-0417) and a visual effect (ADR-0351) leave a key out at its default, so their flags take the value other than their default
                // (most default to true; the hold at the end of an orbit, ADR-0387, defaults to false).
                bool otherFlag = type is CutsceneActionTypes.CameraShot or CutsceneActionTypes.CameraShake or CutsceneActionTypes.PlayEffect && property.Kind == CutsceneActionPropertyKind.Boolean;
                object? value = otherFlag
                    ? !(bool)property.GetValue(action)!
                    : property.Kind == CutsceneActionPropertyKind.Enum ? Samples(property).Last() : Sample(property);
                property.SetValue(action, value);
            }

            var node = new JObject();
            CutsceneAssetJsonSerializer.Save(new CutsceneAsset { RootAction = action }, node);

            // The eye, the focus, their blend and their orbit are nested objects: their rows are named by the path of their keys.
            var saved = Flatten((JObject)node["root_action"]!, string.Empty, type == CutsceneActionTypes.CameraShot)
                // The children of a group and the tracks of an AnimateTransform have their own editor, not a row.
                .Where(name => name is not "type" and not "actions" and not "tracks")
                .Order()
                .ToArray();
            // A fully filled FadeScreen is in the explicit form, which writes no colour channel (ADR-0340).
            var editable = CutsceneActionPropertyEditor.GetProperties(action).Select(property => property.Key)
                .Where(key => type != CutsceneActionTypes.FadeScreen || key is not ("r" or "g" or "b"))
                .Order()
                .ToArray();

            Assert.True(saved.SequenceEqual(editable), $"{type}: Save writes [{string.Join(", ", saved)}], the editor offers [{string.Join(", ", editable)}].");
        }
    }

    private static IEnumerable<string> Flatten(JObject node, string prefix, bool nestedPoints)
    {
        foreach (var property in node.Properties())
        {
            bool nested = nestedPoints && property.Name is "eye" or "focus" or "blend" or "orbit" && property.Value is JObject;
            if (nested)
            {
                foreach (string name in Flatten((JObject)property.Value, $"{prefix}{property.Name}.", nestedPoints))
                {
                    yield return name;
                }
            }
            else
            {
                yield return prefix + property.Name;
            }
        }
    }

    [Theory]
    [MemberData(nameof(EveryProperty))]
    public void AValidValue_IsReadBackEqual_AndItsTextReadsBackEqual(string type, string key)
    {
        var action = CreateAction(type);
        var property = CutsceneActionPropertyEditor.FindProperty(action, key)!;

        foreach (object value in Samples(property))
        {
            property.SetValue(action, value);

            Assert.True(property.AreEqual(value, property.GetValue(action)), $"{type}.{key}: {value}");

            string text = property.GetText(action);
            Assert.True(property.TryParse(text, out object? parsed, out string error), $"{type}.{key}: '{text}' -> {error}");
            Assert.True(property.AreEqual(value, parsed), $"{type}.{key}: '{text}'");
        }
    }

    [Theory]
    [MemberData(nameof(EveryProperty))]
    public void AnInvalidText_IsRefusedWithAMessage_AndChangesNothing(string type, string key)
    {
        var action = CreateAction(type);
        var property = CutsceneActionPropertyEditor.FindProperty(action, key)!;
        if (property.Kind is CutsceneActionPropertyKind.String or CutsceneActionPropertyKind.StringList)
        {
            return;
        }

        property.SetValue(action, Sample(property));
        object? before = property.GetValue(action);

        Assert.False(property.TryParse("not a value", out object? value, out string error));
        Assert.Null(value);
        Assert.False(string.IsNullOrWhiteSpace(error));
        Assert.True(property.AreEqual(before, property.GetValue(action)));
    }

    [Fact]
    public void ANumber_IsWrittenWithoutLoss_InTheInvariantCulture()
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
        try
        {
            var wait = new WaitCutsceneActionData();
            var property = CutsceneActionPropertyEditor.FindProperty(wait, "seconds")!;

            foreach (float number in new[] { 0.1f, 1234.5678f, -2.5f, 1e-7f, 16777217f })
            {
                property.SetValue(wait, number);
                string text = property.GetText(wait);

                Assert.DoesNotContain(",", text);
                Assert.True(property.TryParse(text, out object? parsed, out _));
                Assert.Equal(number, (float)parsed!);
            }

            Assert.Equal("0.1", property.FormatValue(0.1f));
            Assert.True(property.TryParse("1.5", out object? invariant, out _));
            Assert.Equal(1.5f, (float)invariant!);
            Assert.False(property.TryParse("1,5", out _, out _));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Theory]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("-Infinity")]
    [InlineData("1e40")]
    [InlineData("-1e40")]
    [InlineData("")]
    [InlineData("  ")]
    public void ANumber_MustBeFinite_AndNotBlank(string text)
    {
        var property = CutsceneActionPropertyEditor.FindProperty(new WaitCutsceneActionData(), "seconds")!;

        Assert.False(property.TryParse(text, out object? value, out string error));
        Assert.Null(value);
        Assert.NotEmpty(error);
    }

    [Theory]
    [InlineData("NaN")]
    [InlineData("1e40")]
    public void ANullableNumber_MustBeFinite_Too(string text)
    {
        var property = CutsceneActionPropertyEditor.FindProperty(new MoveSpriteCutsceneActionData(), "speed")!;

        Assert.False(property.TryParse(text, out _, out _));
    }

    [Theory]
    [InlineData("5")]
    [InlineData("0")]
    [InlineData("additive")]
    [InlineData("Nope")]
    public void AnEnumeration_MustBeADefinedName_NotANumber(string text)
    {
        var property = CutsceneActionPropertyEditor.FindProperty(new FadeScreenCutsceneActionData(), "blend_mode")!;

        Assert.False(property.TryParse(text, out _, out string error));
        Assert.Contains("Additive", error);
    }

    [Fact]
    public void AnEnumeration_ReadsItsExactName()
    {
        var property = CutsceneActionPropertyEditor.FindProperty(new FadeScreenCutsceneActionData(), "blend_mode")!;

        Assert.True(property.TryParse(" Additive ", out object? value, out _));
        Assert.Equal(Framework.Rendering.Depth.SpriteBlendMode.Additive, value);
    }

    [Theory]
    [InlineData("a,,b")]
    [InlineData("a,")]
    [InlineData(",a")]
    [InlineData("a, ,b")]
    public void AList_HasNoEmptyEntry(string text)
    {
        var property = CutsceneActionPropertyEditor.FindProperty(new ExitOnInputCutsceneActionData(), "inputs")!;

        Assert.False(property.TryParse(text, out object? value, out string error));
        Assert.Null(value);
        Assert.NotEmpty(error);
    }

    [Theory]
    [InlineData("player", "name=value entries, but has 'player'")]
    [InlineData("=two", "name=value entries, but has '=two'")]
    [InlineData("player=", "name=value entries, but has 'player='")]
    [InlineData("player=one, player=two", "gives 'player' twice")]
    public void TheParametersOfAScreen_AreNamesWithAValue(string text, string expected)
    {
        var action = new OpenScreenCutsceneActionData();
        var property = CutsceneActionPropertyEditor.FindProperty(action, "parameters")!;

        Assert.False(property.TryParse(text, out _, out string error));
        Assert.Contains(expected, error);
        Assert.Throws<ArgumentException>(() => property.SetValue(action, text.Split(", ").ToList()));
        Assert.Empty(action.Parameters);
    }

    [Theory]
    [InlineData("player", "a, b", @"player=a\, b")]
    [InlineData("player", "x=1", "player=x=1")]
    [InlineData("a=b", "two", @"a\=b=two")]
    [InlineData("a,b", "two", @"a\,b=two")]
    [InlineData(@"path\", @"c:\", @"path\\=c:\\")]
    [InlineData(@"a\=b", @"\,", @"a\\\=b=\\\,")]
    public void TheParametersOfAScreen_KeepTheSeparatorsOfTheirNamesAndValues(string name, string value, string expected)
    {
        var action = new OpenScreenCutsceneActionData();
        action.Parameters.Add(name, value);
        action.Parameters.Add("last", "one");
        var property = CutsceneActionPropertyEditor.FindProperty(action, "parameters")!;

        string text = property.GetText(action);
        Assert.Equal(expected + ", last=one", text);
        Assert.True(property.TryParse(text, out object? parsed, out string error), error);
        var copy = new OpenScreenCutsceneActionData();
        property.SetValue(copy, parsed);
        Assert.Equal(action.Parameters, copy.Parameters);

        // The lists of the Inspector write through the same entries.
        property.SetValue(copy, CutsceneScreenParameters.With(copy, name, "p,q=r"));
        Assert.Equal([KeyValuePair.Create(name, "p,q=r"), KeyValuePair.Create("last", "one")], copy.Parameters);
        property.SetValue(copy, CutsceneScreenParameters.With(copy, name, string.Empty));
        Assert.Equal([KeyValuePair.Create("last", "one")], copy.Parameters);
    }

    [Fact]
    public void ABackslashThatPrecedesNoSeparator_IsPlain()
    {
        var action = new OpenScreenCutsceneActionData();
        var property = CutsceneActionPropertyEditor.FindProperty(action, "parameters")!;

        Assert.True(property.TryParse(@"path=a\b\", out object? value, out _));
        property.SetValue(action, value);

        Assert.Equal(@"a\b\", action.Parameters["path"]);
    }

    [Fact]
    public void AList_ReadsItsEntries_AndABlankTextIsTheEmptyList()
    {
        var property = CutsceneActionPropertyEditor.FindProperty(new ExitOnInputCutsceneActionData(), "inputs")!;

        Assert.True(property.TryParse("a, b ,c", out object? value, out _));
        Assert.Equal(["a", "b", "c"], (IEnumerable<string>)value!);

        Assert.True(property.TryParse("  ", out object? empty, out _));
        Assert.Empty((IEnumerable<string>)empty!);
    }

    [Fact]
    public void ABlankText_FollowsTheRuleOfItsProperty()
    {
        var showSprite = new ShowSpriteCutsceneActionData();
        var fadeScreen = new FadeScreenCutsceneActionData();
        var moveTo = new MoveToCutsceneActionData();
        var playMusic = new PlayMusicCutsceneActionData();
        var playSound = new PlaySoundCutsceneActionData();

        // Nullable and not a string: null.
        foreach (string key in new[] { "x", "color", "blend_mode" })
        {
            Assert.True(CutsceneActionPropertyEditor.FindProperty(showSprite, key)!.TryParse(" ", out object? value, out _));
            Assert.Null(value);
        }

        // A string: the empty string (P9), even when nullable.
        Assert.True(CutsceneActionPropertyEditor.FindProperty(showSprite, "entity")!.TryParse(string.Empty, out object? text, out _));
        Assert.Equal(string.Empty, text);

        // Not nullable: refused.
        Assert.False(CutsceneActionPropertyEditor.FindProperty(fadeScreen, "duration_seconds")!.TryParse(string.Empty, out _, out _));
        Assert.False(CutsceneActionPropertyEditor.FindProperty(fadeScreen, "r")!.TryParse(string.Empty, out _, out _));
        Assert.False(CutsceneActionPropertyEditor.FindProperty(fadeScreen, "blend_mode")!.TryParse(string.Empty, out _, out _));
        Assert.False(CutsceneActionPropertyEditor.FindProperty(moveTo, "destination")!.TryParse(string.Empty, out _, out _));
        Assert.False(CutsceneActionPropertyEditor.FindProperty(playMusic, "crossfade")!.TryParse(string.Empty, out _, out _));
        Assert.False(CutsceneActionPropertyEditor.FindProperty(playSound, "sound_asset_id")!.TryParse(string.Empty, out _, out _));
    }

    [Fact]
    public void ATextIsParsedByTheRulesOfItsKind()
    {
        var showSprite = new ShowSpriteCutsceneActionData();
        var fadeScreen = new FadeScreenCutsceneActionData();
        var moveTo = new MoveToCutsceneActionData();

        var color = CutsceneActionPropertyEditor.FindProperty(showSprite, "color")!;
        Assert.True(color.TryParse("1, 2, 3, 4", out object? rgba, out _));
        Assert.Equal(new Color(1, 2, 3, 4), rgba);
        Assert.True(color.TryParse("1, 2, 3", out object? rgb, out _));
        Assert.Equal(new Color(1, 2, 3, 255), rgb);
        Assert.False(color.TryParse("1, 2", out _, out _));
        Assert.False(color.TryParse("1, 2, 3, 256", out _, out _));
        Assert.False(color.TryParse("1, 2, 3, -1", out _, out _));
        Assert.False(color.TryParse("1, 2, 3, 4, 5", out _, out _));
        Assert.False(color.TryParse("1, 2, 3.5, 4", out _, out _));

        var vector = CutsceneActionPropertyEditor.FindProperty(moveTo, "destination")!;
        Assert.True(vector.TryParse("1, -2.5, 3", out object? position, out _));
        Assert.Equal(new Vector3(1f, -2.5f, 3f), position);
        Assert.False(vector.TryParse("1, 2", out _, out _));
        Assert.False(vector.TryParse("1, 2, NaN", out _, out _));

        var channel = CutsceneActionPropertyEditor.FindProperty(fadeScreen, "r")!;
        Assert.True(channel.TryParse("255", out object? maximum, out _));
        Assert.Equal((byte)255, maximum);
        Assert.False(channel.TryParse("256", out _, out _));
        Assert.False(channel.TryParse("-1", out _, out _));

        var count = CutsceneActionPropertyEditor.FindProperty(new RepeatCutsceneActionData(), "count")!;
        Assert.True(count.TryParse("-3", out object? negative, out _));
        Assert.Equal(-3, negative);
        Assert.False(count.TryParse("2.5", out _, out _));
        Assert.False(count.TryParse("99999999999", out _, out _));

        var crossfade = CutsceneActionPropertyEditor.FindProperty(new PlayMusicCutsceneActionData(), "crossfade")!;
        Assert.True(crossfade.TryParse("false", out object? off, out _));
        Assert.Equal(false, off);
        Assert.False(crossfade.TryParse("yes", out _, out _));
        Assert.False(crossfade.TryParse("1", out _, out _));

        var identifier = CutsceneActionPropertyEditor.FindProperty(new PlaySoundCutsceneActionData(), "sound_asset_id")!;
        var guid = Guid.NewGuid();
        Assert.True(identifier.TryParse(guid.ToString(), out object? parsedGuid, out _));
        Assert.Equal(guid, parsedGuid);
        Assert.False(identifier.TryParse("12", out _, out _));
    }

    [Fact]
    public void AStringIsKeptAsTyped()
    {
        var property = CutsceneActionPropertyEditor.FindProperty(new OpenScreenCutsceneActionData(), "target")!;

        Assert.True(property.TryParse("  main title ", out object? value, out _));
        Assert.Equal("  main title ", value);
    }

    [Fact]
    public void ANullStringIsAcceptedOnWrite_AndHasAnEmptyText()
    {
        var action = new OpenScreenCutsceneActionData { Target = "title" };
        var property = CutsceneActionPropertyEditor.FindProperty(action, "target")!;

        property.SetValue(action, null);

        Assert.Null(action.Target);
        Assert.Equal(string.Empty, property.GetText(action));
    }

    [Fact]
    public void SetValue_RefusesAValueOfTheWrongType_OrANullForANonNullableProperty()
    {
        var wait = new WaitCutsceneActionData();
        var seconds = CutsceneActionPropertyEditor.FindProperty(wait, "seconds")!;

        Assert.Throws<ArgumentException>(() => seconds.SetValue(wait, "1"));
        Assert.Throws<ArgumentException>(() => seconds.SetValue(wait, 1));
        Assert.Throws<ArgumentException>(() => seconds.SetValue(wait, null));
    }

    [Fact]
    public void AListValue_IsACopy_OnReadAndOnWrite()
    {
        var action = new ExitOnInputCutsceneActionData();
        action.Inputs.AddRange(["a", "b"]);
        var property = CutsceneActionPropertyEditor.FindProperty(action, "inputs")!;

        var captured = (List<string>)property.GetValue(action)!;
        var replacement = new List<string> { "c" };
        property.SetValue(action, replacement);
        replacement.Add("d");

        Assert.Equal(["a", "b"], captured);
        Assert.Equal(["c"], action.Inputs);
        Assert.Equal(["c"], (IEnumerable<string>)property.GetValue(action)!);
        Assert.NotSame(action.Inputs, property.GetValue(action));
    }

    [Fact]
    public void GetFormatErrors_ExistsForTheActionClassesThatCarryOne()
    {
        string[] withErrors =
        [
            CutsceneActionTypes.FadeScreen, CutsceneActionTypes.ShowSprite,
            CutsceneActionTypes.HideSprite, CutsceneActionTypes.PlayVideoSprite, CutsceneActionTypes.StartVideoSprite,
            CutsceneActionTypes.MoveSprite, CutsceneActionTypes.TintSprite, CutsceneActionTypes.Repeat,
            CutsceneActionTypes.At, CutsceneActionTypes.ExitOnInput, CutsceneActionTypes.PlayCameraTrack,
            CutsceneActionTypes.StartCameraTrack,
            CutsceneActionTypes.PlaySound, CutsceneActionTypes.PlayMusic, CutsceneActionTypes.Event, CutsceneActionTypes.PlayClip, CutsceneActionTypes.FaceEntity, CutsceneActionTypes.MoveRelative,
            CutsceneActionTypes.MoveBy, CutsceneActionTypes.RestoreTransform, CutsceneActionTypes.SetVisible, CutsceneActionTypes.FadeEntity, CutsceneActionTypes.CameraShot,
            CutsceneActionTypes.PlayEffect, CutsceneActionTypes.WaitSignal, CutsceneActionTypes.StopSound, CutsceneActionTypes.TintGroup, CutsceneActionTypes.AnimateTransform,
            CutsceneActionTypes.CameraShake, CutsceneActionTypes.PlaySpriteAnimation, CutsceneActionTypes.PlayTransformTrack, CutsceneActionTypes.OpenScreen, CutsceneActionTypes.FadeSound,
        ];

        foreach (string type in ActionTypes)
        {
            var errors = CutsceneActionPropertyEditor.GetFormatErrors(CreateAction(type));

            Assert.Equal(withErrors.Contains(type), errors != null);
        }

        var action = new ShowSpriteCutsceneActionData();
        action.FormatErrors["x"] = "bad";
        Assert.Same(action.FormatErrors, CutsceneActionPropertyEditor.GetFormatErrors(action));
    }

    [Fact]
    public void AFadeScreen_ShowsTheKeysOfItsExplicitForm_AndEditingThemLeavesTheColourOnlyForm()
    {
        var fade = Assert.IsType<FadeScreenCutsceneActionData>(Load("{\"type\":\"FadeScreen\",\"r\":1,\"g\":2,\"b\":3,\"duration_seconds\":1}"));
        Assert.True(fade.HasColourChannels);

        foreach (string key in new[] { "from", "to", "layer", "sort_order", "wipe_edge", "wipe_from", "wipe_to" })
        {
            var property = CutsceneActionPropertyEditor.FindProperty(fade, key);
            Assert.NotNull(property);
            Assert.True(property!.IsNullable);
        }

        CutsceneActionPropertyEditor.FindProperty(fade, "to")!.SetValue(fade, new Color(0, 0, 0, 255));
        Assert.False(fade.HasColourChannels);
        Assert.True(fade.IsExplicit);

        CutsceneActionPropertyEditor.FindProperty(fade, "g")!.SetValue(fade, (byte)7);
        Assert.True(fade.HasColourChannels);
    }

    [Fact]
    public void AnExplicitFadeScreenEditedFromAColourOnlyOne_SavesNoColourChannel()
    {
        var fade = Assert.IsType<FadeScreenCutsceneActionData>(Load("{\"type\":\"FadeScreen\",\"r\":1,\"g\":2,\"b\":3,\"duration_seconds\":1}"));
        CutsceneActionPropertyEditor.FindProperty(fade, "from")!.SetValue(fade, new Color(0, 0, 0, 0));
        CutsceneActionPropertyEditor.FindProperty(fade, "to")!.SetValue(fade, new Color(0, 0, 0, 255));

        var node = new JObject();
        CutsceneAssetJsonSerializer.Save(new CutsceneAsset { RootAction = fade }, node);

        Assert.Null(node["root_action"]!["r"]);
        Assert.True(new CutsceneAsset { RootAction = fade }.Validate().IsValid);
    }

    private static CutsceneActionData Load(string json)
    {
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, new JObject { ["root_action"] = JObject.Parse(json) });
        return asset.RootAction!;
    }

    private static CutsceneActionData CreateAction(string type)
    {
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, new JObject { ["root_action"] = new JObject { ["type"] = type } });
        Assert.IsNotType<UnknownCutsceneActionData>(asset.RootAction);
        return asset.RootAction!;
    }

    private static IEnumerable<object> Samples(CutsceneActionProperty property)
    {
        switch (property.Kind)
        {
            case CutsceneActionPropertyKind.Number:
                yield return 0.1f;
                yield return 1234.5678f;
                yield return -3f;
                yield return 0f;
                break;
            case CutsceneActionPropertyKind.Integer:
                yield return 3;
                yield return 0;
                yield return -4;
                break;
            case CutsceneActionPropertyKind.Byte:
                yield return (byte)0;
                yield return (byte)200;
                break;
            case CutsceneActionPropertyKind.Boolean:
                yield return true;
                yield return false;
                break;
            case CutsceneActionPropertyKind.Guid:
                yield return Guid.NewGuid();
                yield return Guid.Empty;
                break;
            case CutsceneActionPropertyKind.Color:
                yield return new Color(10, 20, 30, 40);
                yield return Color.Transparent;
                break;
            case CutsceneActionPropertyKind.Vector3:
                yield return new Vector3(0.1f, -2.5f, 1234.5678f);
                break;
            case CutsceneActionPropertyKind.Enum:
                foreach (object name in Enum.GetValues(property.ValueType))
                {
                    yield return name;
                }

                break;
            case CutsceneActionPropertyKind.String:
                yield return "an entity";
                yield return string.Empty;
                break;
            case CutsceneActionPropertyKind.StringList when property.Semantic == CutsceneActionPropertySemantic.ScreenParameters:
                yield return new List<string> { "a=1", "b=2" };
                yield return new List<string>();
                break;
            default:
                yield return new List<string> { "a", "b" };
                yield return new List<string>();
                break;
        }
    }

    private static object Sample(CutsceneActionProperty property) => Samples(property).First();

    [Fact]
    public void AnEvent_IsLoadedWithoutLoss_WhateverItsPayload_AndSavedBackIdentically()
    {
        var source = JObject.Parse("""
            {
              "id": "5f9d4a52-6a3b-4a53-9d63-0a4b6b7c0001",
              "name": "Fixture",
              "type": "CutsceneAsset",
              "version": 1,
              "root_action": {
                "type": "Sequence",
                "actions": [
                  { "type": "Event", "name": "impact", "payload": "fire" },
                  { "type": "Event", "name": "bare", "payload": "" },
                  { "type": "Event", "name": "none" }
                ]
              }
            }
            """);

        var session = CutsceneEditSession.Load(source);

        Assert.Empty(session.LoadLosses);
        var saved = new JObject();
        CutsceneAssetJsonSerializer.Save(session.Asset, saved);
        var actions = (JArray)saved["root_action"]!["actions"]!;
        Assert.Equal("fire", (string?)actions[0]["payload"]);
        Assert.Equal(string.Empty, (string?)actions[1]["payload"]);
        Assert.Null(actions[2]["payload"]);
    }
}
