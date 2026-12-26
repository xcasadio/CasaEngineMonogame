using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>The roles a cutscene declares and the <c>$name</c> references of its actions (ADR-0302).</summary>
public sealed class CutsceneRolesTests
{
    [Fact]
    public void SaveLoad_RoundTripsRolesInOrder()
    {
        CutsceneAsset asset = CreateAsset("attacker", "target");
        var node = new JObject();

        CutsceneAssetJsonWriter.Save(asset, node);

        Assert.Equal(new[] { "attacker", "target" }, node["roles"]!.Values<string>());
        var loaded = new CutsceneAsset();
        loaded.Load(node);
        Assert.Equal(["attacker", "target"], loaded.Roles);
        Assert.Null(loaded.RolesFormatError);
        Assert.Equal("$target", Assert.IsType<HideSpriteCutsceneActionData>(loaded.RootAction).EntityName);
        Assert.True(loaded.Validate().IsValid);
    }

    [Fact]
    public void Save_WithoutRoles_WritesNoRolesKey()
    {
        CutsceneAsset asset = CreateAsset();
        asset.RootAction = new WaitCutsceneActionData { Seconds = 0.5f };
        var node = new JObject();

        CutsceneAssetJsonWriter.Save(asset, node);

        Assert.Equal(["id", "name", "type", "version", "schema_version", "root_action"], node.Properties().Select(property => property.Name));
    }

    [Fact]
    public void LoadSave_OfAFileWithoutRoles_WritesTheSameJson()
    {
        string id = Guid.NewGuid().ToString();
        string json = $$"""
            {
              "id": "{{id}}",
              "name": "Old",
              "type": "CutsceneAsset",
              "version": 2,
              "schema_version": 2,
              "root_action": {
                "type": "Sequence",
                "actions": [
                  { "type": "Wait", "seconds": 0.5 },
                  { "type": "HideSprite", "entity": "Hero" }
                ]
              }
            }
            """;
        JObject original = JObject.Parse(json);
        var asset = new CutsceneAsset();
        asset.Load(original);
        var saved = new JObject();

        CutsceneAssetJsonWriter.Save(asset, saved);

        Assert.Empty(asset.Roles);
        Assert.True(JToken.DeepEquals(original, saved), saved.ToString());
        Assert.Equal(original.ToString(Newtonsoft.Json.Formatting.None), saved.ToString(Newtonsoft.Json.Formatting.None));
    }

    [Fact]
    public void Load_ReportsAMalformedRolesKeyThroughTheValidator()
    {
        CutsceneAsset asset = CreateAsset("attacker");
        var node = new JObject();
        CutsceneAssetJsonWriter.Save(asset, node);
        node["roles"] = new JArray("attacker", 3);

        var loaded = new CutsceneAsset();
        loaded.Load(node);

        Assert.Equal(["attacker"], loaded.Roles);
        AssertError(loaded.Validate(), "roles[1] must be a role name");

        node["roles"] = "attacker";
        loaded.Load(node);

        Assert.Empty(loaded.Roles);
        AssertError(loaded.Validate(), "roles must be a list of role names");
    }

    [Fact]
    public void Validate_RefusesAnEmptyRoleName()
    {
        CutsceneAsset asset = CreateAsset("");

        CutsceneValidationResult result = asset.Validate();

        AssertError(result, "must not be empty");
        Assert.Contains(result.Messages, message => message.Path == "roles[0]");
    }

    [Theory]
    [InlineData("has space")]
    [InlineData("$attacker")]
    [InlineData("a.b")]
    [InlineData("a/b")]
    [InlineData("cr\u00e9ateur")]
    [InlineData("\uff41")]
    [InlineData("\u0431")]
    public void Validate_RefusesARoleNameThatIsNotAnIdentifier(string role)
    {
        CutsceneAsset asset = CreateAsset(role);

        AssertError(asset.Validate(), $"'{role}' is not an identifier");
    }

    [Theory]
    [InlineData("attacker")]
    [InlineData("target-2")]
    [InlineData("Target_B")]
    public void Validate_AcceptsAnIdentifierRoleName(string role)
    {
        Assert.True(CreateAsset(role).Validate().IsValid);
    }

    [Fact]
    public void Validate_RefusesADuplicateRoleName()
    {
        CutsceneAsset asset = CreateAsset("attacker", "target", "attacker");

        CutsceneValidationResult result = asset.Validate();

        AssertError(result, "'attacker' is declared more than once");
        Assert.Contains(result.Messages, message => message.Path == "roles[2]");
    }

    [Fact]
    public void Validate_RefusesAReferenceToARoleThatIsNotDeclared()
    {
        var asset = new CutsceneAsset
        {
            Roles = { "attacker" },
            RootAction = new SequenceCutsceneActionData
            {
                Actions =
                {
                    new HideSpriteCutsceneActionData { EntityName = "$attacker" },
                    new ParallelCutsceneActionData
                    {
                        Actions = { new TintSpriteCutsceneActionData { EntityName = "$victim", Color = Microsoft.Xna.Framework.Color.Red, Duration = 1f } },
                    },
                },
            },
        };

        CutsceneValidationResult result = asset.Validate();

        AssertError(result, "TintSprite.entity '$victim' is not a declared role");
        Assert.Contains(result.Messages, message => message.Path == "root_action.actions[1].actions[0]");
        Assert.Single(result.Messages, message => message.Severity == CutsceneValidationSeverity.Error);
    }

    [Fact]
    public void Validate_RefusesAReferenceWhenNoRoleIsDeclared()
    {
        var asset = new CutsceneAsset { RootAction = new HideSpriteCutsceneActionData { EntityName = "$attacker" } };

        AssertError(asset.Validate(), "'$attacker' is not a declared role");
    }

    [Fact]
    public void Validate_ChecksTheEntityFieldOfEveryActionThatHasOne()
    {
        CutsceneActionData[] actions =
        [
            new MoveToCutsceneActionData { EntityName = "$ghost" },
            new NavigateToCutsceneActionData { EntityName = "$ghost" },
            new ShowSpriteCutsceneActionData { EntityName = "$ghost" },
            new HideSpriteCutsceneActionData { EntityName = "$ghost" },
            new PlayVideoSpriteCutsceneActionData { EntityName = "$ghost" },
            new StartVideoSpriteCutsceneActionData { EntityName = "$ghost" },
            new PlayCameraTrackCutsceneActionData { EntityName = "$ghost" },
            new StartCameraTrackCutsceneActionData { EntityName = "$ghost" },
            new MoveSpriteCutsceneActionData { EntityName = "$ghost", X = 0f, Y = 0f, Speed = 1f },
            new TintSpriteCutsceneActionData { EntityName = "$ghost", Color = Microsoft.Xna.Framework.Color.Red, Duration = 1f },
        ];

        foreach (CutsceneActionData action in actions)
        {
            var asset = new CutsceneAsset { RootAction = action };

            AssertError(asset.Validate(), $"{action.Type}.entity '$ghost' is not a declared role");
        }
    }

    [Fact]
    public void Validate_LeavesAnEntityNameWithoutPrefixAlone()
    {
        var asset = new CutsceneAsset { Roles = { "hero" }, RootAction = new HideSpriteCutsceneActionData { EntityName = "hero" } };

        Assert.True(asset.Validate().IsValid);
    }

    [Fact]
    public void Validate_ReportsTheRolesEvenWhenTheRootActionIsMissing()
    {
        var asset = new CutsceneAsset { Roles = { "a b" } };

        CutsceneValidationResult result = asset.Validate();

        AssertError(result, "'a b' is not an identifier");
        AssertError(result, "RootAction is required");
    }

    [Fact]
    public void RoleReference_HelpersConvertBothWays()
    {
        Assert.True(CutsceneRoles.IsRoleReference("$target"));
        Assert.False(CutsceneRoles.IsRoleReference("target"));
        Assert.False(CutsceneRoles.IsRoleReference(null));
        Assert.Equal("target", CutsceneRoles.GetRoleName("$target"));
        Assert.Equal("$target", CutsceneRoles.ToReference("target"));
        Assert.Throws<ArgumentException>(() => CutsceneRoles.GetRoleName("target"));
    }

    private static CutsceneAsset CreateAsset(params string[] roles)
    {
        var asset = new CutsceneAsset { Name = "Roles", RootAction = new HideSpriteCutsceneActionData { EntityName = "$target" } };
        asset.Roles.AddRange(roles);
        if (!roles.Contains("target"))
        {
            // Keeps the reference valid unless the test is about the role list itself.
            ((HideSpriteCutsceneActionData)asset.RootAction).EntityName = "Hero";
        }

        return asset;
    }

    private static void AssertError(CutsceneValidationResult result, string text)
    {
        Assert.False(result.IsValid);
        Assert.Contains(result.Messages, message => message.Severity == CutsceneValidationSeverity.Error && message.Message.Contains(text, StringComparison.Ordinal));
    }
}
