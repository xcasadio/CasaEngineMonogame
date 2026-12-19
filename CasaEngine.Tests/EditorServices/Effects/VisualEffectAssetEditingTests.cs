using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering.Models;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Effects;

/// <summary>The edits an editor makes to a visual effect (ADR-0324): each is all or nothing, and the effect stays readable and writable.</summary>
public sealed class VisualEffectAssetEditingTests
{
    private static VisualEffectAsset NewEffect(double duration = 1.0)
        => new() { Name = "impact", DurationSeconds = duration };

    [Fact]
    public void AddKeyAt_InsertsTheRawSampleBeforeClampingAndKeepsNeighboringKeys()
    {
        var effect = NewEffect();
        var mesh = VisualEffectAssetEditing.AddElement(effect, VisualEffectElementType.Mesh);
        var track = new EffectTrack(EffectTrackKind.Number, EffectTrackInterpolation.Linear) { Max = 1f, ScaleByParameter = "strength" };
        track.AddNumberKey(0, 0);
        track.AddNumberKey(1, 4);
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Opacity, track));

        Assert.True(VisualEffectAssetEditing.TryAddKeyAt(effect, mesh, VisualEffectProperty.Opacity, 0.5, out int index, out _));
        var edited = mesh.FindTrack(VisualEffectProperty.Opacity)!;
        Assert.Equal(0.5, edited.Keys[index].Time);
        Assert.Equal(2f, edited.Keys[index].Value.X);
        Assert.Equal(track.Keys[0], edited.Keys[0]);
        Assert.Equal(track.Keys[1], edited.Keys[2]);
        Assert.Equal(track.Evaluate(0.5, 0.25f), edited.Evaluate(0.5, 0.25f));
    }

    [Fact]
    public void AddElement_AddsAnElementOfEachType_WithItsDefaults()
    {
        VisualEffectAsset effect = NewEffect();

        VisualEffectElement mesh = VisualEffectAssetEditing.AddElement(effect, VisualEffectElementType.Mesh);
        VisualEffectElement particles = VisualEffectAssetEditing.AddElement(effect, VisualEffectElementType.Particles);
        VisualEffectElement bound = VisualEffectAssetEditing.AddElement(effect, VisualEffectElementType.BoundMeshes);

        Assert.Equal([mesh, particles, bound], effect.Elements);
        Assert.IsType<VisualEffectMeshElement>(mesh);
        Assert.IsType<VisualEffectParticlesElement>(particles);
        Assert.IsType<VisualEffectBoundMeshesElement>(bound);
        Assert.All(effect.Elements, element =>
        {
            Assert.Equal(0.0, element.StartSeconds);
            Assert.Null(element.EndSeconds);
            Assert.Empty(element.Tracks);
        });
    }

    [Fact]
    public void MoveAndRemoveElement_RefuseAnIndexOutOfRange()
    {
        VisualEffectAsset effect = NewEffect();
        VisualEffectElement first = VisualEffectAssetEditing.AddElement(effect, VisualEffectElementType.Mesh);
        VisualEffectElement second = VisualEffectAssetEditing.AddElement(effect, VisualEffectElementType.Particles);

        Assert.False(VisualEffectAssetEditing.TryMoveElement(effect, 0, -1));
        Assert.False(VisualEffectAssetEditing.TryMoveElement(effect, 1, 1));
        Assert.False(VisualEffectAssetEditing.TryRemoveElement(effect, 2));
        Assert.True(VisualEffectAssetEditing.TryMoveElement(effect, 0, 1));
        Assert.Equal([second, first], effect.Elements);
        Assert.True(VisualEffectAssetEditing.TryRemoveElement(effect, 0));
        Assert.Equal([first], effect.Elements);
    }

    [Fact]
    public void AddParameter_TakesANameNoOtherParameterHas()
    {
        VisualEffectAsset effect = NewEffect();
        effect.Parameters.Add(new VisualEffectParameter("parameter2", 3f));

        VisualEffectParameter added = VisualEffectAssetEditing.AddParameter(effect);
        VisualEffectParameter another = VisualEffectAssetEditing.AddParameter(effect);

        Assert.Equal("parameter3", added.Name);
        Assert.Equal("parameter4", another.Name);
        Assert.Equal(1f, added.DefaultValue);
        Assert.True(VisualEffectAssetEditing.TryRemoveParameter(effect, 0));
        Assert.False(VisualEffectAssetEditing.TryRemoveParameter(effect, 5));
    }

    [Fact]
    public void TryRenameParameter_RefusesANameAnotherParameterHasAndAnUnknownIndex()
    {
        VisualEffectAsset effect = NewEffect();
        effect.Parameters.Add(new VisualEffectParameter("power", 2f));
        effect.Parameters.Add(new VisualEffectParameter("size", 3f));

        Assert.False(VisualEffectAssetEditing.TryRenameParameter(effect, 1, "power", out string duplicate));
        Assert.NotEmpty(duplicate);
        Assert.False(VisualEffectAssetEditing.TryRenameParameter(effect, 2, "other", out string unknown));
        Assert.NotEmpty(unknown);
        Assert.Equal("size", effect.Parameters[1].Name);

        Assert.True(VisualEffectAssetEditing.TryRenameParameter(effect, 1, "size", out _));
        Assert.True(VisualEffectAssetEditing.TryRenameParameter(effect, 1, "scale", out _));
        Assert.Equal("scale", effect.Parameters[1].Name);
        Assert.Equal(3f, effect.Parameters[1].DefaultValue);
    }

    [Fact]
    public void AddTrack_StartsWithOneKeyThatHoldsTheValueTheElementHasWithoutTrack()
    {
        var mesh = new VisualEffectMeshElement();

        foreach (VisualEffectProperty property in VisualEffectAssetEditing.GetAddableProperties(mesh))
        {
            Assert.True(VisualEffectAssetEditing.TryAddTrack(mesh, property));
        }

        Assert.Equal(7, mesh.Tracks.Count);
        Assert.Equal(1f, mesh.FindTrack(VisualEffectProperty.Opacity)!.Evaluate(0).X);
        Assert.Equal(0f, mesh.FindTrack(VisualEffectProperty.TintAmount)!.Evaluate(0).X);
        Assert.Equal(new Vector3(1f), mesh.FindTrack(VisualEffectProperty.Color)!.EvaluateVector3(0));
        Assert.Equal((int)RiggedMaterialBlendMode.Alpha, mesh.FindTrack(VisualEffectProperty.Blend)!.EvaluateEnum(0));
        Assert.True(mesh.FindTrack(VisualEffectProperty.Visible)!.EvaluateBoolean(0));
        Assert.Equal(EffectTrackInterpolation.Step, mesh.FindTrack(VisualEffectProperty.Visible)!.Interpolation);
        Assert.Equal(EffectTrackInterpolation.Linear, mesh.FindTrack(VisualEffectProperty.Opacity)!.Interpolation);
        Assert.Empty(VisualEffectAssetEditing.GetAddableProperties(mesh).Where(property => property != VisualEffectProperty.Layering));
        Assert.False(VisualEffectAssetEditing.TryAddTrack(mesh, VisualEffectProperty.Opacity));
        Assert.False(VisualEffectAssetEditing.TryAddTrack(mesh, VisualEffectProperty.Layering));
    }

    [Fact]
    public void AnElement_OffersOnlyTheTracksItsTypeAllows()
    {
        Assert.Equal(
            [VisualEffectProperty.Scale, VisualEffectProperty.Visible],
            VisualEffectAssetEditing.GetAddableProperties(new VisualEffectParticlesElement()));
        Assert.DoesNotContain(VisualEffectProperty.Scale, VisualEffectAssetEditing.GetAddableProperties(new VisualEffectBoundMeshesElement()));
        Assert.DoesNotContain(VisualEffectProperty.Color, VisualEffectAssetEditing.GetAddableProperties(new VisualEffectBoundMeshesElement()));
        Assert.Contains(VisualEffectProperty.Layering, VisualEffectAssetEditing.GetAddableProperties(new VisualEffectBoundMeshesElement()));
    }

    [Fact]
    public void TryAddKey_AfterTheLastKey_HoldsTheValueTheTrackHasThere()
    {
        VisualEffectAsset effect = NewEffect(1.0);
        var mesh = new VisualEffectMeshElement();
        Assert.True(VisualEffectAssetEditing.TryAddTrack(mesh, VisualEffectProperty.Opacity));

        Assert.True(VisualEffectAssetEditing.TryAddKey(effect, mesh, VisualEffectProperty.Opacity, out double first, out _));
        Assert.True(VisualEffectAssetEditing.TryAddKey(effect, mesh, VisualEffectProperty.Opacity, out double second, out _));

        EffectTrack track = mesh.FindTrack(VisualEffectProperty.Opacity)!;
        Assert.Equal(0.1, first, 9);
        Assert.Equal(0.2, second, 9);
        Assert.Equal([0.0, 0.1, 0.2], track.Keys.Select(key => key.Time).ToArray());
        Assert.Equal(1f, track.Keys[2].Value.X);
    }

    [Fact]
    public void TryAddKey_NearTheEnd_GoesHalfWayToTheEndThenBetweenTheLastKeys()
    {
        VisualEffectAsset effect = NewEffect(1.0);
        var mesh = new VisualEffectMeshElement();
        Assert.True(VisualEffectAssetEditing.TryAddTrack(mesh, VisualEffectProperty.Opacity));
        Assert.True(VisualEffectAssetEditing.TryAddKey(effect, mesh, VisualEffectProperty.Opacity, out _, out _));
        Assert.True(VisualEffectAssetEditing.TrySetKeyTime(mesh, VisualEffectProperty.Opacity, 1, 0.95, out _, out _));

        Assert.True(VisualEffectAssetEditing.TryAddKey(effect, mesh, VisualEffectProperty.Opacity, out double time, out _));

        Assert.Equal(0.975, time, 9);
    }

    [Fact]
    public void TryRemoveKey_KeepsAtLeastOneKey()
    {
        var mesh = new VisualEffectMeshElement();
        Assert.True(VisualEffectAssetEditing.TryAddTrack(mesh, VisualEffectProperty.Opacity));

        Assert.False(VisualEffectAssetEditing.TryRemoveKey(mesh, VisualEffectProperty.Opacity, 0, out string error));
        Assert.NotEmpty(error);
        Assert.Equal(1, mesh.FindTrack(VisualEffectProperty.Opacity)!.KeyCount);
    }

    [Fact]
    public void TrySetKeyTime_SortsTheKeys_AndRefusesATimeAnotherKeyHas()
    {
        VisualEffectAsset effect = NewEffect(1.0);
        var mesh = new VisualEffectMeshElement();
        Assert.True(VisualEffectAssetEditing.TryAddTrack(mesh, VisualEffectProperty.Opacity));
        Assert.True(VisualEffectAssetEditing.TryAddKey(effect, mesh, VisualEffectProperty.Opacity, out _, out _));
        Assert.True(VisualEffectAssetEditing.TrySetKeyValue(mesh, VisualEffectProperty.Opacity, 1, new Vector4(0.5f, 0f, 0f, 0f), out _));

        Assert.False(VisualEffectAssetEditing.TrySetKeyTime(mesh, VisualEffectProperty.Opacity, 0, 0.1, out _, out string conflict));
        Assert.Contains("already", conflict);
        Assert.False(VisualEffectAssetEditing.TrySetKeyTime(mesh, VisualEffectProperty.Opacity, 0, double.NaN, out _, out _));
        Assert.True(VisualEffectAssetEditing.TrySetKeyTime(mesh, VisualEffectProperty.Opacity, 0, 0.5, out int newIndex, out _));

        EffectTrack track = mesh.FindTrack(VisualEffectProperty.Opacity)!;
        Assert.Equal(1, newIndex);
        Assert.Equal([0.1, 0.5], track.Keys.Select(key => key.Time).ToArray());
        Assert.Equal([0.5f, 1f], track.Keys.Select(key => key.Value.X).ToArray());
    }

    [Fact]
    public void TrySetKeyValue_RefusesAValueThatIsNotFinite_AndLeavesTheTrack()
    {
        var mesh = new VisualEffectMeshElement();
        Assert.True(VisualEffectAssetEditing.TryAddTrack(mesh, VisualEffectProperty.Opacity));

        Assert.False(VisualEffectAssetEditing.TrySetKeyValue(mesh, VisualEffectProperty.Opacity, 0, new Vector4(float.PositiveInfinity, 0f, 0f, 0f), out _));
        Assert.False(VisualEffectAssetEditing.TrySetKeyValue(mesh, VisualEffectProperty.Opacity, 3, Vector4.Zero, out _));

        Assert.Equal(1f, mesh.FindTrack(VisualEffectProperty.Opacity)!.Keys[0].Value.X);
    }

    [Fact]
    public void ChangingTheInterpolation_KeepsTheKeysTheParameterAndTheBounds()
    {
        VisualEffectAsset effect = NewEffect(1.0);
        var mesh = new VisualEffectMeshElement();
        effect.Parameters.Add(new VisualEffectParameter("power", 2f));
        Assert.True(VisualEffectAssetEditing.TryAddTrack(mesh, VisualEffectProperty.Opacity));
        Assert.True(VisualEffectAssetEditing.TryAddKey(effect, mesh, VisualEffectProperty.Opacity, out _, out _));
        EffectTrack before = mesh.FindTrack(VisualEffectProperty.Opacity)!;
        before.ScaleByParameter = "power";
        before.Min = 0.25f;
        before.Max = 0.75f;

        Assert.True(VisualEffectAssetEditing.TrySetInterpolation(mesh, VisualEffectProperty.Opacity, EffectTrackInterpolation.Ease));

        EffectTrack after = mesh.FindTrack(VisualEffectProperty.Opacity)!;
        Assert.NotSame(before, after);
        Assert.Equal(EffectTrackInterpolation.Ease, after.Interpolation);
        Assert.Equal("power", after.ScaleByParameter);
        Assert.Equal(0.25f, after.Min);
        Assert.Equal(0.75f, after.Max);
        Assert.Equal(before.KeyCount, after.KeyCount);
    }

    [Fact]
    public void ABooleanOrChoiceTrack_CannotChangeItsInterpolation()
    {
        var mesh = new VisualEffectMeshElement();
        Assert.True(VisualEffectAssetEditing.TryAddTrack(mesh, VisualEffectProperty.Visible));
        Assert.True(VisualEffectAssetEditing.TryAddTrack(mesh, VisualEffectProperty.Blend));

        Assert.False(VisualEffectAssetEditing.TrySetInterpolation(mesh, VisualEffectProperty.Visible, EffectTrackInterpolation.Linear));
        Assert.False(VisualEffectAssetEditing.TrySetInterpolation(mesh, VisualEffectProperty.Blend, EffectTrackInterpolation.Ease));
        Assert.False(VisualEffectAssetEditing.TrySetInterpolation(mesh, VisualEffectProperty.Opacity, EffectTrackInterpolation.Ease));
    }

    [Fact]
    public void TheScaleTrack_TurnsIntoAVectorAndBack()
    {
        VisualEffectAsset effect = NewEffect(1.0);
        var mesh = new VisualEffectMeshElement();
        Assert.True(VisualEffectAssetEditing.TryAddTrack(mesh, VisualEffectProperty.Scale));
        Assert.True(VisualEffectAssetEditing.TryAddKey(effect, mesh, VisualEffectProperty.Scale, out _, out _));
        Assert.True(VisualEffectAssetEditing.TrySetKeyValue(mesh, VisualEffectProperty.Scale, 1, new Vector4(3f, 0f, 0f, 0f), out _));

        Assert.True(VisualEffectAssetEditing.TrySetScaleKind(mesh, EffectTrackKind.Vector3));
        Assert.Equal(EffectTrackKind.Vector3, mesh.FindTrack(VisualEffectProperty.Scale)!.Kind);
        Assert.Equal(new Vector3(3f), mesh.FindTrack(VisualEffectProperty.Scale)!.EvaluateVector3(0.1));
        Assert.False(VisualEffectAssetEditing.TrySetScaleKind(mesh, EffectTrackKind.Vector3));

        Assert.True(VisualEffectAssetEditing.TrySetScaleKind(mesh, EffectTrackKind.Number));
        Assert.Equal(3f, mesh.FindTrack(VisualEffectProperty.Scale)!.EvaluateNumber(0.1));
        Assert.False(VisualEffectAssetEditing.TrySetScaleKind(mesh, EffectTrackKind.Color));
    }

    [Fact]
    public void AnEditedEffect_IsValid_WhenItsPartsAreFilledIn()
    {
        VisualEffectAsset effect = NewEffect(1.0);
        var mesh = (VisualEffectMeshElement)VisualEffectAssetEditing.AddElement(effect, VisualEffectElementType.Mesh);
        mesh.ModelAssetId = Guid.NewGuid();
        mesh.Anchor = new EffectAnchorData { Position = Vector3.Zero };
        Assert.True(VisualEffectAssetEditing.TryAddTrack(mesh, VisualEffectProperty.Opacity));
        Assert.True(VisualEffectAssetEditing.TryAddKey(effect, mesh, VisualEffectProperty.Opacity, out _, out _));

        Assert.True(effect.Validate().IsValid);
    }

    [Fact]
    public void CollectRoles_ListsTheRolesOfTheAnchorsAndTheBoundTargets_OnceEach()
    {
        VisualEffectAsset effect = NewEffect();
        effect.Elements.Add(new VisualEffectBoundMeshesElement { Target = "$hero" });
        effect.Elements.Add(new VisualEffectBoundMeshesElement { Target = "Plain" });
        effect.Elements.Add(new VisualEffectMeshElement { Anchor = new EffectAnchorData { Target = "$hero" } });
        var particles = new VisualEffectParticlesElement { Anchor = new EffectAnchorData() };
        particles.Anchor.Targets.Add("$a");
        particles.Anchor.Targets.Add("$b");
        effect.Elements.Add(particles);

        Assert.Equal(["hero", "a", "b"], VisualEffectAssetEditing.CollectRoles(effect));
    }

    [Fact]
    public void CaptureAndRestore_PutAnEffectBack_KeepingItsFileAndCatalogueId()
    {
        VisualEffectAsset effect = NewEffect(2.0);
        effect.FileName = "Effects/impact.vfx";
        effect.AssetId = Guid.NewGuid();
        var mesh = (VisualEffectMeshElement)VisualEffectAssetEditing.AddElement(effect, VisualEffectElementType.Mesh);
        mesh.ModelAssetId = Guid.NewGuid();
        Assert.True(VisualEffectAssetEditing.TryAddTrack(mesh, VisualEffectProperty.Opacity));
        string snapshot = VisualEffectAssetEditing.Capture(effect);
        Assert.True(VisualEffectAssetEditing.TryRemoveElement(effect, 0));
        effect.DurationSeconds = 5.0;

        VisualEffectAsset restored = VisualEffectAssetEditing.Restore(snapshot, effect);

        Assert.Equal(2.0, restored.DurationSeconds);
        Assert.Single(restored.Elements);
        Assert.Equal("Effects/impact.vfx", restored.FileName);
        Assert.Equal(effect.AssetId, restored.AssetId);
        Assert.Equal(snapshot, VisualEffectAssetEditing.Capture(restored));
    }
}
