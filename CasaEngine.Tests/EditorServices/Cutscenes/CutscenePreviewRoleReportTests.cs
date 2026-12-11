using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.EditorServices.Cutscenes;

/// <summary>What the editor preview says when a cutscene declares roles that nothing binds (ADR-0302).</summary>
public sealed class CutscenePreviewRoleReportTests
{
    private static CutsceneAsset Asset(string[] roles, params CutsceneActionData[] actions)
    {
        var root = new SequenceCutsceneActionData();
        root.Actions.AddRange(actions);
        var asset = new CutsceneAsset { Name = "Strike", RootAction = root };
        asset.Roles.AddRange(roles);
        return asset;
    }

    private static CutsceneDebugSnapshot PlayLikeThePreview(CutsceneAsset asset)
    {
        var world = new World();

        // The preview plays a copy of the edited asset, with the director's plain Play: no binding.
        world.CutsceneDirector.Play(asset);
        return world.CutsceneDirector.GetDebugSnapshot();
    }

    [Fact]
    public void AnAssetWithUnboundRoles_IsInvalid_AndTheReportNamesEachRole()
    {
        var asset = Asset(
            ["attacker", "target"],
            new MoveToCutsceneActionData { EntityName = "$attacker", Destination = new Microsoft.Xna.Framework.Vector3(1, 0, 0) });

        var snapshot = PlayLikeThePreview(asset);
        string report = CutscenePreviewRoleReport.Describe(snapshot.ValidationMessages);

        Assert.Equal(CutsceneRuntimeState.Invalid, snapshot.State);
        Assert.Contains("Role 'attacker' of cutscene 'Strike' is not bound to an entity.", report, StringComparison.Ordinal);
        Assert.Contains("Role 'target' of cutscene 'Strike' is not bound to an entity.", report, StringComparison.Ordinal);
        Assert.EndsWith("The preview does not bind roles to entities.", report, StringComparison.Ordinal);
    }

    [Fact]
    public void AnAssetWithoutRoles_PlaysAsBefore_AndTheReportIsEmpty()
    {
        var snapshot = PlayLikeThePreview(Asset([], new WaitCutsceneActionData { Seconds = 1 }));

        Assert.Equal(CutsceneRuntimeState.Playing, snapshot.State);
        Assert.Equal(string.Empty, CutscenePreviewRoleReport.Describe(snapshot.ValidationMessages));
    }

    [Fact]
    public void AnAssetThatIsInvalidForAnotherReason_IsReportedAsBefore()
    {
        var snapshot = PlayLikeThePreview(Asset([], new EventCutsceneActionData()));

        Assert.Equal(CutsceneRuntimeState.Invalid, snapshot.State);
        Assert.NotEmpty(snapshot.ValidationMessages);
        Assert.Equal(string.Empty, CutscenePreviewRoleReport.Describe(snapshot.ValidationMessages));
    }

    [Fact]
    public void AnAssetWithDeclaredRolesThatNoActionUses_IsStillRefusedWithoutBinding()
    {
        var snapshot = PlayLikeThePreview(Asset(["attacker"], new WaitCutsceneActionData { Seconds = 1 }));

        Assert.Equal(CutsceneRuntimeState.Invalid, snapshot.State);
        Assert.Contains("'attacker'", CutscenePreviewRoleReport.Describe(snapshot.ValidationMessages), StringComparison.Ordinal);
    }

    [Fact]
    public void AnAssetThatNamesAPlayParameter_IsInvalid_AndTheReportNamesTheParameter()
    {
        var asset = Asset(
            ["actor", "target"],
            new MoveRelativeCutsceneActionData { EntityName = "$actor", TowardName = "$target", StopDistance = 1f, StopDistanceAddParameter = "reach" });

        var snapshot = PlayLikeThePreview(asset);
        string report = CutscenePreviewRoleReport.Describe(snapshot.ValidationMessages);

        Assert.Equal(CutsceneRuntimeState.Invalid, snapshot.State);
        Assert.Contains("Play parameter 'reach' of cutscene 'Strike' is not supplied, and MoveRelative reads it.", report, StringComparison.Ordinal);
        Assert.Contains("Role 'actor' of cutscene 'Strike' is not bound to an entity.", report, StringComparison.Ordinal);
        Assert.EndsWith("The preview does not supply play parameters.", report, StringComparison.Ordinal);
        Assert.False(report.EndsWith(' '));
    }

    [Fact]
    public void AnAssetWithoutRoles_ThatNamesAPlayParameter_ReportsOnlyTheParameter_WithoutAnException()
    {
        var asset = Asset(
            [],
            new MoveRelativeCutsceneActionData { EntityName = "Hero", TowardName = "Boss", StopDistanceAddParameter = "reach" },
            new MoveRelativeCutsceneActionData { EntityName = "Hero", TowardName = "Boss", StopDistanceAddParameter = "margin" });

        var snapshot = PlayLikeThePreview(asset);
        string report = CutscenePreviewRoleReport.Describe(snapshot.ValidationMessages);

        Assert.Equal(CutsceneRuntimeState.Invalid, snapshot.State);
        Assert.Contains("'reach'", report, StringComparison.Ordinal);
        Assert.Contains("'margin'", report, StringComparison.Ordinal);
        Assert.DoesNotContain("Role '", report, StringComparison.Ordinal);
        Assert.DoesNotContain("bind roles", report, StringComparison.Ordinal);
        Assert.EndsWith("The preview does not supply play parameters.", report, StringComparison.Ordinal);
    }

    [Fact]
    public void AMoveRelativeWithoutAParameterName_PlaysInThePreview_AndTheReportIsEmpty()
    {
        var snapshot = PlayLikeThePreview(Asset([], new MoveRelativeCutsceneActionData { EntityName = "Hero", TowardName = "Boss", StopDistance = 1f }));

        Assert.NotEqual(CutsceneRuntimeState.Invalid, snapshot.State);
        Assert.Equal(string.Empty, CutscenePreviewRoleReport.Describe(snapshot.ValidationMessages));
    }

    [Fact]
    public void AnErrorThatOnlyLooksLikeAParameterMessage_ButIsAWarning_IsNotReported()
    {
        var messages = new[]
        {
            new CutsceneValidationMessage(CutsceneValidationSeverity.Warning, "root_action", "Play parameter 'x' of cutscene 'y' is not supplied, and MoveRelative reads it."),
        };

        Assert.Equal(string.Empty, CutscenePreviewRoleReport.Describe(messages));
    }
}
