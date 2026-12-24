using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering.Models;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Effects;

/// <summary>The edits an editor makes to a visual effect (ADR-0351): each is all or nothing, and the effect stays readable and writable.</summary>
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

        Assert.Equal(11, mesh.Tracks.Count);
        Assert.Equal(new Vector4(1f, 1f, 0f, 0f), mesh.FindTrack(VisualEffectProperty.UvScale)!.Evaluate(0));
        Assert.Equal(Vector4.Zero, mesh.FindTrack(VisualEffectProperty.UvOffset)!.Evaluate(0));
        Assert.Equal(EffectTrackKind.Vector2, mesh.FindTrack(VisualEffectProperty.UvOffset)!.Kind);
        Assert.Equal(Vector3.Zero, mesh.FindTrack(VisualEffectProperty.Position)!.EvaluateVector3(0));
        Assert.Equal(EffectTrackKind.Vector3, mesh.FindTrack(VisualEffectProperty.Position)!.Kind);
        Assert.Equal(Vector3.Zero, mesh.FindTrack(VisualEffectProperty.Rotation)!.EvaluateVector3(0));
        Assert.Equal(EffectTrackKind.Vector3, mesh.FindTrack(VisualEffectProperty.Rotation)!.Kind);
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
            [VisualEffectProperty.Scale, VisualEffectProperty.Color, VisualEffectProperty.Visible],
            VisualEffectAssetEditing.GetAddableProperties(new VisualEffectParticlesElement()));
        Assert.DoesNotContain(VisualEffectProperty.Scale, VisualEffectAssetEditing.GetAddableProperties(new VisualEffectBoundMeshesElement()));
        Assert.DoesNotContain(VisualEffectProperty.Color, VisualEffectAssetEditing.GetAddableProperties(new VisualEffectBoundMeshesElement()));
        Assert.Contains(VisualEffectProperty.Layering, VisualEffectAssetEditing.GetAddableProperties(new VisualEffectBoundMeshesElement()));

        // ADR-0396: the position track is offered to meshes only.
        Assert.Contains(VisualEffectProperty.Position, VisualEffectAssetEditing.GetAddableProperties(new VisualEffectMeshElement()));
        Assert.DoesNotContain(VisualEffectProperty.Position, VisualEffectAssetEditing.GetAddableProperties(new VisualEffectBoundMeshesElement()));
        Assert.DoesNotContain(VisualEffectProperty.Position, VisualEffectAssetEditing.GetAddableProperties(new VisualEffectTrailElement()));
        Assert.Contains(VisualEffectProperty.UvOffset, VisualEffectAssetEditing.GetAddableProperties(new VisualEffectMeshElement()));
        Assert.Contains(VisualEffectProperty.UvScale, VisualEffectAssetEditing.GetAddableProperties(new VisualEffectMeshElement()));
        foreach (VisualEffectElement other in new VisualEffectElement[] { new VisualEffectBoundMeshesElement(), new VisualEffectParticlesElement(), new VisualEffectTrailElement() })
        {
            Assert.DoesNotContain(VisualEffectProperty.UvOffset, VisualEffectAssetEditing.GetAddableProperties(other));
            Assert.DoesNotContain(VisualEffectProperty.UvScale, VisualEffectAssetEditing.GetAddableProperties(other));
        }
    }

    [Fact]
    public void ATextureOffsetAndAFlipbook_GoTogether()
    {
        VisualEffectAsset effect = NewEffect(1.0);
        var mesh = new VisualEffectMeshElement();
        effect.Elements.Add(mesh);
        Assert.True(VisualEffectAssetEditing.TryAddTrack(mesh, VisualEffectProperty.UvOffset));
        Assert.True(VisualEffectAssetEditing.TrySetMeshFlipbook(effect, 0, true));

        Assert.True(VisualEffectAssetEditing.TryRemoveTrack(mesh, VisualEffectProperty.UvOffset));
        Assert.Contains(VisualEffectProperty.UvOffset, VisualEffectAssetEditing.GetAddableProperties(mesh));
        Assert.True(VisualEffectAssetEditing.TryAddTrack(mesh, VisualEffectProperty.UvOffset));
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
    public void TrySetKeyCurve_ChangesOnlyThatKey_AndIsRefusedOnATrackReadAsSteps()
    {
        var tracks = new List<VisualEffectPropertyTrack>();
        Assert.True(EffectTrackEditing.TryAddTrack(tracks, VisualEffectProperty.Scale));
        Assert.False(EffectTrackEditing.TryAddTrack(tracks, VisualEffectProperty.Scale));
        Assert.True(EffectTrackEditing.TryAddKey(tracks, VisualEffectProperty.Scale, null, out double time, out _));
        Assert.Equal(VisualEffectAssetEditing.DefaultKeySpacingSeconds, time);

        Assert.True(EffectTrackEditing.TrySetKeyCurve(tracks, VisualEffectProperty.Scale, 0, EffectTrackInterpolation.Accelerate, out _));
        EffectTrack scale = EffectTrackEditing.Find(tracks, VisualEffectProperty.Scale)!;
        Assert.Equal(new EffectTrackInterpolation?[] { EffectTrackInterpolation.Accelerate, null }, scale.Keys.Select(key => key.Interpolation));
        Assert.Equal(EffectTrackInterpolation.Linear, scale.Interpolation);

        Assert.False(EffectTrackEditing.TrySetKeyCurve(tracks, VisualEffectProperty.Scale, 2, null, out string error));
        Assert.Equal("There is no such key.", error);
        Assert.True(EffectTrackEditing.TryAddTrack(tracks, VisualEffectProperty.Visible));
        Assert.False(EffectTrackEditing.TrySetKeyCurve(tracks, VisualEffectProperty.Visible, 0, EffectTrackInterpolation.Linear, out error));
        Assert.Contains("always read as steps", error);
    }

    [Fact]
    public void AnEdit_LeavesACopyOfTheListAsItWas()
    {
        var tracks = new List<VisualEffectPropertyTrack>();
        Assert.True(EffectTrackEditing.TryAddTrack(tracks, VisualEffectProperty.Scale));
        var copy = new List<VisualEffectPropertyTrack>(tracks);

        Assert.True(EffectTrackEditing.TrySetScaleBy(tracks, VisualEffectProperty.Scale, "size"));
        Assert.True(EffectTrackEditing.TrySetMin(tracks, VisualEffectProperty.Scale, 0.5f));
        Assert.True(EffectTrackEditing.TrySetMax(tracks, VisualEffectProperty.Scale, 2f));
        Assert.True(EffectTrackEditing.TrySetKeyValue(tracks, VisualEffectProperty.Scale, 0, new Vector4(3f, 0f, 0f, 0f), out _));

        EffectTrack edited = EffectTrackEditing.Find(tracks, VisualEffectProperty.Scale)!;
        Assert.Equal(("size", 0.5f, 2f, 3f), (edited.ScaleByParameter, edited.Min, edited.Max, edited.Keys[0].Value.X));
        EffectTrack kept = EffectTrackEditing.Find(copy, VisualEffectProperty.Scale)!;
        Assert.Equal((null, null, null, 1f), (kept.ScaleByParameter, kept.Min, kept.Max, kept.Keys[0].Value.X));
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
    public void TheCurveOfAKey_SurvivesEveryEditOfItsTrack()
    {
        VisualEffectAsset effect = NewEffect();
        var mesh = new VisualEffectMeshElement();
        effect.Elements.Add(mesh);
        var track = new EffectTrack(EffectTrackKind.Number, EffectTrackInterpolation.Linear);
        track.AddKey(0.0, new Vector4(1f, 0f, 0f, 0f), EffectTrackInterpolation.Decelerate);
        track.AddNumberKey(0.8, 2f);
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Scale, track));
        EffectTrackInterpolation?[] Curves() => mesh.FindTrack(VisualEffectProperty.Scale)!.Keys.Select(key => key.Interpolation).ToArray();

        // The new key opens the second half of the segment: it keeps the curve of that segment.
        Assert.True(VisualEffectAssetEditing.TryAddKeyAt(effect, mesh, VisualEffectProperty.Scale, 0.4, out _, out _));
        Assert.Equal([EffectTrackInterpolation.Decelerate, EffectTrackInterpolation.Decelerate, null], Curves());
        Assert.True(VisualEffectAssetEditing.TrySetKeyTime(mesh, VisualEffectProperty.Scale, 0, 0.1, out _, out _));
        Assert.True(VisualEffectAssetEditing.TrySetKeyValue(mesh, VisualEffectProperty.Scale, 0, new Vector4(3f, 0f, 0f, 0f), out _));
        Assert.True(VisualEffectAssetEditing.TrySetScaleKind(mesh, EffectTrackKind.Vector3));
        Assert.True(VisualEffectAssetEditing.TrySetInterpolation(mesh, VisualEffectProperty.Scale, EffectTrackInterpolation.Ease));
        Assert.True(VisualEffectAssetEditing.TryRemoveKey(mesh, VisualEffectProperty.Scale, 1, out _));
        Assert.Equal([EffectTrackInterpolation.Decelerate, null], Curves());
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

    // ---- Trail (ADR-0380) ---------------------------------------------------------------------------------------

    [Fact]
    public void AddElement_GroupTint_HasItsTwoRequiredTracks_AndMakesAValidEffectWithoutARole()
    {
        VisualEffectAsset effect = NewEffect();
        var tint = (VisualEffectGroupTintElement)VisualEffectAssetEditing.AddElement(effect, VisualEffectElementType.GroupTint);

        Assert.Equal("scenery", tint.Group);
        Assert.Equal([VisualEffectProperty.TintColor, VisualEffectProperty.TintAmount], tint.Tracks.Select(track => track.Property));
        Assert.True(effect.Validate().IsValid);
        Assert.Empty(VisualEffectAssetEditing.CollectRoles(effect));
    }

    [Fact]
    public void AddElement_ScreenVeil_IsHalfWhite_AndMakesAValidEffectWithoutARole()
    {
        VisualEffectAsset effect = NewEffect();
        var veil = (VisualEffectScreenVeilElement)VisualEffectAssetEditing.AddElement(effect, VisualEffectElementType.ScreenVeil);

        Assert.Equal([VisualEffectProperty.Color, VisualEffectProperty.Opacity], veil.Tracks.Select(track => track.Property));
        Assert.Equal(0.5f, veil.Tracks[1].Track.Keys[0].Value.X);
        Assert.True(effect.Validate().IsValid);
        Assert.Empty(VisualEffectAssetEditing.CollectRoles(effect));
    }

    private static (VisualEffectAsset Effect, VisualEffectTrailElement Trail) NewTrail()
    {
        VisualEffectAsset effect = NewEffect();
        var trail = (VisualEffectTrailElement)VisualEffectAssetEditing.AddElement(effect, VisualEffectElementType.Trail);
        return (effect, trail);
    }

    [Fact]
    public void AddElement_Trail_IsOnTheRootOfTheActor_FromItsOriginToOneMetreAbove()
    {
        (VisualEffectAsset effect, VisualEffectTrailElement trail) = NewTrail();

        Assert.Equal("$actor", trail.Anchor!.Target);
        Assert.Null(trail.Anchor.ChildPath);
        Assert.Null(trail.Anchor.Bone);
        Assert.Equal(EffectBonePoseSample.CurrentLogicalPose, trail.Anchor.BonePoseSample);
        Assert.Equal(Vector3.Zero, trail.Base);
        Assert.Equal(new Vector3(0f, 1f, 0f), trail.Tip);
        Assert.Equal(0.1, trail.SegmentLifetimeSeconds);
        Assert.Equal(VisualEffectTrailElement.DefaultMaxSamples, trail.MaxSamples);
        Assert.Equal(RiggedMaterialBlendMode.Alpha, trail.Blend);
        Assert.Equal(VisualEffectTrailTextureMode.Stretch, trail.TextureMode);
        Assert.Equal(VisualEffectUvRect.Full, trail.UvRect);
        Assert.Null(trail.TextureAssetId);
        Assert.Null(trail.AgeColorStart);
        Assert.True(effect.Validate().IsValid);
        Assert.Equal(5, (int)JObject.Parse(VisualEffectAssetEditing.Capture(effect))["version"]!);
        Assert.Equal(["actor"], VisualEffectAssetEditing.CollectRoles(effect));
    }

    [Fact]
    public void TryEditTrail_MakesEveryEditTheFormatAccepts()
    {
        (VisualEffectAsset effect, VisualEffectTrailElement trail) = NewTrail();
        var texture = Guid.NewGuid();

        void Edit(Action<VisualEffectTrailElement> change)
            => Assert.True(VisualEffectAssetEditing.TryEditTrail(effect, 0, change, out string error), error);

        Edit(t => t.Anchor!.Target = "Hero");
        Edit(t => t.Anchor!.ChildPath = "Rig/Body");
        Edit(t => t.Anchor!.Bone = "Hand");
        Edit(t => t.Anchor!.BonePoseSample = EffectBonePoseSample.StepStart);
        Edit(t => t.Base = new Vector3(0f, 0f, -0.1f));
        Edit(t => t.Tip = new Vector3(0f, 0f, -0.9f));
        Edit(t => t.TextureAssetId = texture);
        Edit(t => t.UvRect = new VisualEffectUvRect(1f, 0f, 0f, 1f));
        Edit(t => t.TextureMode = VisualEffectTrailTextureMode.RepeatPerSegment);
        Edit(t => t.SegmentLifetimeSeconds = 0.25);
        Edit(t => t.MaxSamples = 32);
        Edit(t => t.Blend = RiggedMaterialBlendMode.Additive);
        Edit(t =>
        {
            t.AgeColorStart = new Vector4(1f, 0.5f, 0f, 1f);
            t.AgeColorEnd = new Vector4(1f, 0f, 0f, 0f);
        });

        Assert.Same(trail, effect.Elements[0]);
        Assert.Equal("Hero", trail.Anchor!.Target);
        Assert.Equal("Rig/Body", trail.Anchor.ChildPath);
        Assert.Equal("Hand", trail.Anchor.Bone);
        Assert.Equal(EffectBonePoseSample.StepStart, trail.Anchor.BonePoseSample);
        Assert.Equal(new Vector3(0f, 0f, -0.1f), trail.Base);
        Assert.Equal(new Vector3(0f, 0f, -0.9f), trail.Tip);
        Assert.Equal(texture, trail.TextureAssetId);
        Assert.Equal(new VisualEffectUvRect(1f, 0f, 0f, 1f), trail.UvRect);
        Assert.Equal(VisualEffectTrailTextureMode.RepeatPerSegment, trail.TextureMode);
        Assert.Equal(0.25, trail.SegmentLifetimeSeconds);
        Assert.Equal(32, trail.MaxSamples);
        Assert.Equal(RiggedMaterialBlendMode.Additive, trail.Blend);
        Assert.Equal(new Vector4(1f, 0f, 0f, 0f), trail.AgeColorEnd);
        Assert.True(effect.Validate().IsValid);

        // Turning the gradient off.
        Edit(t =>
        {
            t.AgeColorStart = null;
            t.AgeColorEnd = null;
        });
        Assert.Null(trail.AgeColorStart);
    }

    public static TheoryData<string, Action<VisualEffectTrailElement>, string> RefusedTrailEdits => new()
    {
        { "tip on base", t => t.Tip = t.Base, "must differ from base" },
        { "base not finite", t => t.Base = new Vector3(float.NaN, 0f, 0f), "must be three finite numbers" },
        { "no lifetime", t => t.SegmentLifetimeSeconds = 0.0, "greater than zero" },
        { "one sample", t => t.MaxSamples = 1, "is not from 2 to 256" },
        { "too many samples", t => t.MaxSamples = 257, "is not from 2 to 256" },
        { "subtractive", t => t.Blend = RiggedMaterialBlendMode.Subtractive, "alpha or additive" },
        { "empty texture", t => t.TextureAssetId = Guid.Empty, "must name a texture" },
        { "uv not finite", t => t.UvRect = new VisualEffectUvRect(0f, float.PositiveInfinity, 1f, 1f), "four finite numbers" },
        { "half a gradient", t => t.AgeColorStart = Vector4.One, "needs both start and end" },
        { "no target", t => t.Anchor!.Target = null, "needs the name of an entity or a $role" },
        { "no anchor", t => t.Anchor = null, "needs an anchor with a target" },
        { "step start without bone", t => t.Anchor!.BonePoseSample = EffectBonePoseSample.StepStart, "step_start needs a single target with a named bone" },
        { "offset", t => t.Anchor!.Offset = Vector3.One, "is not supported in the anchor of a trail element" },
        { "fixed position", t => t.Anchor!.Position = Vector3.One, "is not supported in the anchor of a trail element" },
    };

    [Theory]
    [MemberData(nameof(RefusedTrailEdits))]
    public void TryEditTrail_RefusesWhatTheFormatRefuses_AndLeavesTheEffectAsItWas(string edit, Action<VisualEffectTrailElement> change, string reason)
    {
        (VisualEffectAsset effect, VisualEffectTrailElement trail) = NewTrail();
        string before = VisualEffectAssetEditing.Capture(effect);

        Assert.False(VisualEffectAssetEditing.TryEditTrail(effect, 0, change, out string error), edit);

        Assert.Contains(reason, error);
        Assert.StartsWith("elements[0]", error);
        Assert.Same(trail, effect.Elements[0]);
        Assert.Equal(before, VisualEffectAssetEditing.Capture(effect));
        Assert.True(effect.Validate().IsValid);
    }

    [Fact]
    public void TryEditTrail_IsNotRefusedForAProblemTheElementAlreadyHad()
    {
        (VisualEffectAsset effect, VisualEffectTrailElement trail) = NewTrail();
        trail.SegmentLifetimeSeconds = 0.0;

        Assert.True(VisualEffectAssetEditing.TryEditTrail(effect, 0, t => t.Tip = Vector3.UnitX, out string error), error);
        Assert.Equal(Vector3.UnitX, trail.Tip);
        Assert.False(VisualEffectAssetEditing.TryEditTrail(effect, 0, t => t.Tip = t.Base, out _));
        Assert.Equal(Vector3.UnitX, trail.Tip);
    }

    [Fact]
    public void TryEditTrail_RefusesAPlaceWithoutATrail()
    {
        VisualEffectAsset effect = NewEffect();
        VisualEffectAssetEditing.AddElement(effect, VisualEffectElementType.Mesh);

        Assert.False(VisualEffectAssetEditing.TryEditTrail(effect, 0, t => t.MaxSamples = 4, out string error));
        Assert.False(VisualEffectAssetEditing.TryEditTrail(effect, 1, t => t.MaxSamples = 4, out _));
        Assert.Contains("no trail element", error);
    }

    [Fact]
    public void ATrailEdit_IsUndoneByTheSnapshotTakenBeforeIt()
    {
        (VisualEffectAsset effect, VisualEffectTrailElement trail) = NewTrail();
        trail.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Opacity, new EffectTrack(EffectTrackKind.Number, EffectTrackInterpolation.Step)));
        trail.FindTrack(VisualEffectProperty.Opacity)!.AddNumberKey(0.0, 0.5f);
        string snapshot = VisualEffectAssetEditing.Capture(effect);

        Assert.True(VisualEffectAssetEditing.TryEditTrail(effect, 0, t =>
        {
            t.Anchor!.Bone = "Hand";
            t.MaxSamples = 64;
        }, out string error), error);
        Assert.Single(trail.Tracks);

        VisualEffectAsset undone = VisualEffectAssetEditing.Restore(snapshot, effect);
        var restored = Assert.IsType<VisualEffectTrailElement>(Assert.Single(undone.Elements));
        Assert.Null(restored.Anchor!.Bone);
        Assert.Equal(VisualEffectTrailElement.DefaultMaxSamples, restored.MaxSamples);
        Assert.Equal(0.5f, restored.FindTrack(VisualEffectProperty.Opacity)!.Keys[0].Value.X);
        Assert.Equal(snapshot, VisualEffectAssetEditing.Capture(undone));
    }

    [Fact]
    public void A_Mesh_Flipbook_Is_Set_Edited_On_A_Copy_And_Refused_Without_Changing_The_Effect()
    {
        var effect = NewEffect();
        var mesh = (VisualEffectMeshElement)VisualEffectAssetEditing.AddElement(effect, VisualEffectElementType.Mesh);
        Assert.False(VisualEffectAssetEditing.TryEditMeshFlipbook(effect, 0, flipbook => flipbook.Columns = 2, out string error));
        Assert.Contains("no mesh flipbook", error);

        Assert.True(VisualEffectAssetEditing.TrySetMeshFlipbook(effect, 0, enabled: true));
        Assert.False(VisualEffectAssetEditing.TrySetMeshFlipbook(effect, 0, enabled: true));
        VisualEffectMeshFlipbook flipbook = mesh.Flipbook!;
        Assert.Equal(VisualEffectAssetEditing.DefaultMeshFlipbookFramesPerSecond, flipbook.FramesPerSecond);

        Assert.True(VisualEffectAssetEditing.TryEditMeshFlipbook(effect, 0, f =>
        {
            f.Columns = 4;
            f.Rows = 2;
            f.CellsPerPage = 4;
        }, out error), error);
        Assert.Same(flipbook, mesh.Flipbook);
        Assert.Equal((4, 2, (int?)4), (flipbook.Columns, flipbook.Rows, flipbook.CellsPerPage));

        string before = VisualEffectAssetEditing.Capture(effect);
        Assert.False(VisualEffectAssetEditing.TryEditMeshFlipbook(effect, 0, f => f.CellsPerPage = 3, out error));
        Assert.Contains("cells_per_page", error);
        Assert.False(VisualEffectAssetEditing.TryEditMeshFlipbook(effect, 0, f => f.FramesPerSecond = double.NaN, out error));
        Assert.Contains("frames_per_second", error);
        Assert.Equal(before, VisualEffectAssetEditing.Capture(effect));
        Assert.Same(flipbook, mesh.Flipbook);

        Assert.True(VisualEffectAssetEditing.TrySetMeshFlipbook(effect, 0, enabled: false));
        Assert.Null(mesh.Flipbook);
        Assert.False(VisualEffectAssetEditing.TrySetMeshFlipbook(effect, 1, enabled: true));
    }

    // ---- Bone walks (ADR-0385) ----

    private static (VisualEffectAsset Effect, VisualEffectParticlesElement Cited, VisualEffectParticlesElement Other) NewWalkEffect()
    {
        var effect = NewEffect();
        VisualEffectBoneWalk walk = VisualEffectAssetEditing.AddBoneWalk(effect);
        var cited = new VisualEffectParticlesElement { Name = "cited", ParticleAssetId = Guid.NewGuid(), Anchor = new EffectAnchorData { Target = walk.Target, BoneWalk = walk.Name } };
        var other = new VisualEffectParticlesElement { Name = "other", ParticleAssetId = Guid.NewGuid(), Anchor = new EffectAnchorData { Target = "$other", Bone = "Hand" } };
        effect.Elements.Add(cited);
        effect.Elements.Add(other);
        return (effect, cited, other);
    }

    [Fact]
    public void AddBoneWalk_TakesANameNoOtherWalkHas_OnTheTarget_OneBonePerDraw()
    {
        var effect = NewEffect();
        VisualEffectBoneWalk first = VisualEffectAssetEditing.AddBoneWalk(effect);
        Assert.True(VisualEffectAssetEditing.TryRenameBoneWalk(effect, 0, "walk2", out string error), error);
        VisualEffectBoneWalk second = VisualEffectAssetEditing.AddBoneWalk(effect);

        Assert.Equal(("walk2", "$target", VisualEffectBoneWalkLaw.Walk), (first.Name, first.Target, first.Law));
        Assert.Equal((1, (int?)1, 0, (List<string>?)null), (first.StepMin, first.StepMax, first.Initial, first.Bones));
        Assert.Equal("walk3", second.Name);
        Assert.DoesNotContain(effect.Validate().Errors, problem => problem.Path.StartsWith("bone_walks", StringComparison.Ordinal));
    }

    [Fact]
    public void TryRenameBoneWalk_RenamesTheCitations_AndRefusesAnEmptyOrTakenName()
    {
        var (effect, cited, other) = NewWalkEffect();
        VisualEffectAssetEditing.AddBoneWalk(effect);

        Assert.True(VisualEffectAssetEditing.TryRenameBoneWalk(effect, 0, "  sparks  ", out string error), error);
        Assert.Equal("sparks", effect.BoneWalks[0].Name);
        Assert.Equal("sparks", cited.Anchor!.BoneWalk);
        Assert.Null(other.Anchor!.BoneWalk);

        Assert.False(VisualEffectAssetEditing.TryRenameBoneWalk(effect, 0, " ", out error));
        Assert.Contains("needs a name", error);
        Assert.False(VisualEffectAssetEditing.TryRenameBoneWalk(effect, 0, effect.BoneWalks[1].Name, out error));
        Assert.Contains("already named", error);
        Assert.False(VisualEffectAssetEditing.TryRenameBoneWalk(effect, 2, "x", out error));
        Assert.Equal("sparks", cited.Anchor.BoneWalk);
        Assert.Empty(effect.Validate().Errors);
    }

    [Fact]
    public void TryRemoveBoneWalk_IsRefusedWhileAnAnchorCitesTheWalk()
    {
        var (effect, cited, _) = NewWalkEffect();

        Assert.False(VisualEffectAssetEditing.TryRemoveBoneWalk(effect, 0, out string error));
        Assert.Contains("Element 1 cites this bone walk", error);
        Assert.Single(effect.BoneWalks);

        cited.Anchor!.BoneWalk = null;
        Assert.True(VisualEffectAssetEditing.TryRemoveBoneWalk(effect, 0, out error), error);
        Assert.Empty(effect.BoneWalks);
        Assert.False(VisualEffectAssetEditing.TryRemoveBoneWalk(effect, 0, out _));
    }

    [Fact]
    public void TryEditBoneWalk_GivesTheCitingAnchorsTheNewTarget_AndRefusesWhatTheFormatRefuses()
    {
        var (effect, cited, other) = NewWalkEffect();
        VisualEffectBoneWalk walk = effect.BoneWalks[0];

        Assert.True(VisualEffectAssetEditing.TryEditBoneWalk(effect, 0, w =>
        {
            w.Target = "$caster";
            w.ChildPath = "Weapon";
            w.StepMax = 3;
            w.Bones = ["Root", "Hand"];
        }, out string error), error);
        Assert.Same(walk, effect.BoneWalks[0]);
        Assert.Equal(("$caster", "Weapon", (int?)3), (walk.Target, walk.ChildPath, walk.StepMax));
        Assert.Equal(["Root", "Hand"], walk.Bones!);
        Assert.Equal(("$caster", "Weapon"), (cited.Anchor!.Target, cited.Anchor.ChildPath));
        Assert.Equal(("$other", (string?)null), (other.Anchor!.Target, other.Anchor.ChildPath));
        Assert.Empty(effect.Validate().Errors);

        string before = VisualEffectAssetEditing.Capture(effect);
        Assert.False(VisualEffectAssetEditing.TryEditBoneWalk(effect, 0, w =>
        {
            w.Target = "$elsewhere";
            w.StepMax = 0;
        }, out error));
        Assert.Contains("step_max", error);
        Assert.False(VisualEffectAssetEditing.TryEditBoneWalk(effect, 0, w => w.Bones = ["Hand", "Hand"], out error));
        Assert.True(VisualEffectAssetEditing.TryEditBoneWalk(effect, 0, w => w.Name = "renamed", out error), error);
        Assert.Equal(before, VisualEffectAssetEditing.Capture(effect));
        Assert.Equal("$caster", cited.Anchor.Target);
        Assert.False(VisualEffectAssetEditing.TryEditBoneWalk(effect, 1, w => w.StepMax = 2, out _));
    }

    [Fact]
    public void AnchorAxes_AreChosenOnlyWithAnAxesOption_AndAValueTheFormatRefusesIsRefusedWithItsReason()
    {
        var anchor = new EffectAnchorData { Target = "$target" };
        Assert.False(VisualEffectAssetEditing.HasAnchorAxesChoice(anchor));
        Assert.False(VisualEffectAssetEditing.TrySetAnchorAxes(anchor, EffectAnchorAxes.RootYaw, out string error));
        Assert.Contains("inherit_bone_rotation", error);
        Assert.Equal(EffectAnchorAxes.Bone, anchor.Axes);

        anchor.InheritBoneRotation = true;
        Assert.True(VisualEffectAssetEditing.HasAnchorAxesChoice(anchor));
        Assert.True(VisualEffectAssetEditing.TrySetAnchorAxes(anchor, EffectAnchorAxes.RootYaw, out _));
        Assert.False(VisualEffectAssetEditing.TrySetAnchorAxes(anchor, EffectAnchorAxes.Root, out error));
        Assert.Contains("root needs a bone", error);
        Assert.Equal(EffectAnchorAxes.RootYaw, anchor.Axes);

        anchor.Bone = "Hand";
        Assert.True(VisualEffectAssetEditing.TrySetAnchorAxes(anchor, EffectAnchorAxes.Root, out _));
        Assert.False(VisualEffectAssetEditing.HasAnchorAxesChoice(new EffectAnchorData { Position = Vector3.Zero, InheritBoneRotation = true }));
    }

    [Fact]
    public void ResetAnchorAxesIfUnusable_PutsBackTheBoneAxesOnlyWhenAnEditLeftAValueTheFormatRefuses()
    {
        var anchor = new EffectAnchorData { Target = "$target", Bone = "Hand", OffsetInBoneSpace = true, Axes = EffectAnchorAxes.Root };
        Assert.False(VisualEffectAssetEditing.ResetAnchorAxesIfUnusable(anchor));
        Assert.Equal(EffectAnchorAxes.Root, anchor.Axes);

        anchor.Bone = null;
        Assert.True(VisualEffectAssetEditing.ResetAnchorAxesIfUnusable(anchor));
        Assert.Equal(EffectAnchorAxes.Bone, anchor.Axes);

        anchor.Axes = EffectAnchorAxes.RootYaw;
        Assert.False(VisualEffectAssetEditing.ResetAnchorAxesIfUnusable(anchor));
        anchor.OffsetInBoneSpace = false;
        Assert.True(VisualEffectAssetEditing.ResetAnchorAxesIfUnusable(anchor));
        Assert.Equal(EffectAnchorAxes.Bone, anchor.Axes);
    }
}
