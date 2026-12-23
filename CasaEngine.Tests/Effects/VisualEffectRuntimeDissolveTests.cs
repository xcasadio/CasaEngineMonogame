using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Cutscenes;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>The dissolve tracks of a bound meshes element played on the clock of the game (ADR-0385).</summary>
public sealed partial class VisualEffectRuntimeTests
{
    private static VisualEffectBoundMeshesElement DissolveElement(bool keepAtEnd = false, float noiseCells = SkinnedDissolve.DefaultNoiseCells)
    {
        var bound = new VisualEffectBoundMeshesElement { Target = "Hero", KeepAtEnd = keepAtEnd, DissolveNoiseCells = noiseCells };
        bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.DissolveAmount, Number(EffectTrackInterpolation.Linear, (0.0, 0f), (1.0, 1f))));
        bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.DissolveEdgeColor, Color(new Vector4(2f, 0.86f, 0.4f, 0f))));
        bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.DissolveEdgeWidth, Number(EffectTrackInterpolation.Linear, (0.0, 0.2f), (1.0, 0.0f))));
        return bound;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DissolveTracks_AreReadAtTheExactStep_AndRestoredAtTheEndUnlessKept(bool keepAtEnd)
    {
        var fixture = new Fixture();
        SkinnedMeshComponent body = fixture.AddActor("Hero");
        body.DissolveEdgeColor = new Vector3(0.5f, 0.5f, 0.5f);
        body.DissolveNoiseCells = 3f;
        body.DissolveSeed = 99u;
        SkinnedDissolve before = body.Dissolve;
        CutsceneDirector director = fixture.Director();
        VisualEffectAsset effect = Effect(1.0, DissolveElement(keepAtEnd, noiseCells: 12f));
        effect.Seed = 40u;
        director.PlayEffect(effect);

        Assert.Equal(0f, body.DissolveAmount, 4);
        Assert.Equal(new Vector3(2f, 0.86f, 0.4f), body.DissolveEdgeColor);
        Assert.Equal(0.2f, body.DissolveEdgeWidth, 4);
        Assert.Equal(12f, body.DissolveNoiseCells);
        Assert.Equal(40u, body.DissolveSeed);

        var amounts = new List<float>();
        var widths = new List<float>();
        for (int step = 0; step < 3; step++)
        {
            director.Step();
            amounts.Add(body.DissolveAmount);
            widths.Add(body.DissolveEdgeWidth);
        }

        Assert.Equal(new[] { 0.25f, 0.5f, 0.75f }, amounts);
        Assert.Equal(new[] { 0.15f, 0.1f, 0.05f }, widths.Select(width => MathF.Round(width, 4)));

        director.Step();

        if (keepAtEnd)
        {
            Assert.Equal(0.75f, body.DissolveAmount, 4);
            Assert.Equal(12f, body.DissolveNoiseCells);
            Assert.Equal(40u, body.DissolveSeed);
        }
        else
        {
            Assert.Equal(before, body.Dissolve);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StopEffect_RestoresTheDissolveUnlessKeepAtEnd(bool keepAtEnd)
    {
        var fixture = new Fixture();
        SkinnedMeshComponent body = fixture.AddActor("Hero");
        SkinnedDissolve before = body.Dissolve;
        CutsceneDirector director = fixture.Director();
        int id = director.PlayEffect(Effect(1.0, DissolveElement(keepAtEnd)));
        director.Step();
        director.Step();
        Assert.Equal(0.5f, body.DissolveAmount, 4);

        director.StopEffect(id);

        if (keepAtEnd)
        {
            Assert.Equal(0.5f, body.DissolveAmount, 4);
        }
        else
        {
            Assert.Equal(before, body.Dissolve);
        }
    }

    [Fact]
    public void TwoPlaysOfTheSameSeed_GiveTheSameDissolve_AndTheElementIndexChangesTheSeed()
    {
        SkinnedDissolve[] Play(uint seed)
        {
            var fixture = new Fixture();
            SkinnedMeshComponent body = fixture.AddActor("Hero");
            VisualEffectAsset effect = Effect(1.0, Mesh(fixture, 0.0, null), DissolveElement(keepAtEnd: true));
            effect.Seed = seed;
            CutsceneDirector director = fixture.Director();
            director.PlayEffect(effect);
            var seen = new SkinnedDissolve[4];
            for (int step = 0; step < seen.Length; step++)
            {
                seen[step] = body.Dissolve;
                director.Step();
            }

            return seen;
        }

        SkinnedDissolve[] first = Play(7u);
        Assert.Equal(first, Play(7u));
        Assert.All(first, value => Assert.Equal(8u, value.Seed));
        Assert.NotEqual(first[0].Seed, Play(8u)[0].Seed);
    }

    [Fact]
    public void ABoundElementWithoutADissolveTrack_LeavesTheDissolveOfTheMeshAlone()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent body = fixture.AddActor("Hero");
        body.DissolveAmount = 0.3f;
        body.DissolveNoiseCells = 5f;
        body.DissolveSeed = 3u;
        SkinnedDissolve before = body.Dissolve;
        var bound = new VisualEffectBoundMeshesElement { Target = "Hero", DissolveNoiseCells = 20f };
        bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.TintAmount, Number(EffectTrackInterpolation.Step, (0.0, 0.5f))));
        CutsceneDirector director = fixture.Director();
        director.PlayEffect(Effect(1.0, bound));

        Assert.Equal(before, body.Dissolve);
        for (int step = 0; step < 5; step++)
        {
            director.Step();
            Assert.Equal(before, body.Dissolve);
        }
    }

    [Fact]
    public void ADissolveTrack_ScaledByAParameter_IsClampedByTheMesh()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent body = fixture.AddActor("Hero");
        var bound = new VisualEffectBoundMeshesElement { Target = "Hero", KeepAtEnd = true };
        EffectTrack amount = Number(EffectTrackInterpolation.Step, (0.0, 0.75f));
        amount.ScaleByParameter = "strength";
        bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.DissolveAmount, amount));
        VisualEffectAsset effect = Effect(1.0, bound);
        effect.Parameters.Add(new VisualEffectParameter("strength", 1f));
        CutsceneDirector director = fixture.Director();
        director.PlayEffect(effect, parameters: new Dictionary<string, float> { ["strength"] = 2f });

        Assert.Equal(1f, body.DissolveAmount);
    }

    [Fact]
    public void TheEdgeWidth_IsScaledByItsOwnParameter_NotByTheOneOfTheAmount()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent body = fixture.AddActor("Hero");
        var bound = new VisualEffectBoundMeshesElement { Target = "Hero", KeepAtEnd = true };
        EffectTrack amount = Number(EffectTrackInterpolation.Step, (0.0, 0.25f));
        amount.ScaleByParameter = "strength";
        EffectTrack width = Number(EffectTrackInterpolation.Step, (0.0, 0.2f));
        width.ScaleByParameter = "thickness";
        bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.DissolveAmount, amount));
        bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.DissolveEdgeWidth, width));
        VisualEffectAsset effect = Effect(1.0, bound);
        effect.Parameters.Add(new VisualEffectParameter("strength", 1f));
        effect.Parameters.Add(new VisualEffectParameter("thickness", 1f));
        CutsceneDirector director = fixture.Director();
        director.PlayEffect(effect, parameters: new Dictionary<string, float> { ["strength"] = 2f, ["thickness"] = 0.5f });

        Assert.Equal(0.5f, body.DissolveAmount, 4);
        Assert.Equal(0.1f, body.DissolveEdgeWidth, 4);
    }

    [Fact]
    public void ABoundElementWithoutADissolveTrack_LeavesTheDissolveOfTheMeshAlone_AlsoAtTheEnd()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent body = fixture.AddActor("Hero");
        body.DissolveAmount = 0.3f;
        body.DissolveEdgeColor = new Vector3(0.5f, 0.25f, 0.125f);
        body.DissolveEdgeWidth = 0.07f;
        body.DissolveNoiseCells = 5f;
        body.DissolveSeed = 3u;
        SkinnedDissolve before = body.Dissolve;
        var bound = new VisualEffectBoundMeshesElement { Target = "Hero" };
        bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.TintAmount, Number(EffectTrackInterpolation.Step, (0.0, 0.5f))));
        CutsceneDirector director = fixture.Director();
        director.PlayEffect(Effect(1.0, bound));

        director.Step();
        body.DissolveAmount = 0.8f;
        body.DissolveSeed = 11u;
        SkinnedDissolve changedByTheGame = body.Dissolve;
        for (int step = 0; step < 6; step++)
        {
            director.Step();
        }

        Assert.NotEqual(before, changedByTheGame);
        Assert.Equal(changedByTheGame, body.Dissolve);
    }

    [Fact]
    public void AdvancingADissolve_AllocatesNothing()
    {
        var fixture = new Fixture();
        var body = new SkinnedMeshComponent { SkinnedMesh = PlaySoundAtEntityCutsceneActionTests.CreateSkinnedMesh() };
        fixture.EnterRoot("Hero", body);
        var bound = new VisualEffectBoundMeshesElement { Target = "Hero" };
        bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.DissolveAmount, Number(EffectTrackInterpolation.Linear, (0.0, 0f), (100.0, 1f))));
        bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.DissolveEdgeColor, Color(new Vector4(1f, 0.43f, 0.2f, 0f))));
        bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.DissolveEdgeWidth, Number(EffectTrackInterpolation.Ease, (0.0, 0.09f), (100.0, 0.2f))));
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(100.0, bound)) > 0, director.LastEffectFailure);
        for (int step = 0; step < 4; step++)
        {
            director.AdvanceEffects(StepSeconds);
        }

        long before = AllocationWindow.Start();
        for (int step = 0; step < 8; step++)
        {
            director.AdvanceEffects(StepSeconds);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, allocated);
        Assert.True(body.DissolveAmount > 0f);
    }
}
