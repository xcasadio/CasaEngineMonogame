using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;
using Xunit;
using DirectionalLight = CasaEngine.Framework.Rendering.DirectionalLight;

namespace CasaEngine.Tests.Rendering;

/// <summary>ADR-0608, without a device: which lights a lighting context gives for the mask of a model.</summary>
public class LightingLayersTests
{
    private const LightingLayers Layer2 = LightingLayers.Layer2;
    private const LightingLayers Layer3 = LightingLayers.Layer3;

    [Fact]
    public void ALightCreatedWithoutAMask_IsOnTheDefaultLayer()
    {
        Assert.Equal(LightingLayers.Layer1, LightingLayers.Default);
        Assert.Equal(LightingLayers.Default, default(DirectionalLight).LightingLayers);
        Assert.Equal(LightingLayers.Default, default(PointLight).LightingLayers);
        Assert.Equal(LightingLayers.Default, default(SpotLight).LightingLayers);
        Assert.Equal(LightingLayers.Default, Sun(1).LightingLayers);

        foreach (var layers in new[] { LightingLayers.None, Layer2, LightingLayers.All, LightingLayers.Default })
        {
            Assert.Equal(layers, new DirectionalLight { LightingLayers = layers }.LightingLayers);
            Assert.Equal(layers, new PointLight { LightingLayers = layers }.LightingLayers);
            Assert.Equal(layers, new SpotLight { LightingLayers = layers }.LightingLayers);
        }
    }

    [Fact]
    public void AMask_ReceivesTheLightsThatShareALayerWithIt()
    {
        var context = Collected();
        context.AddDirectionalLight(Sun(1));
        context.AddDirectionalLight(Sun(2, Layer2));
        context.AddDirectionalLight(Sun(3, LightingLayers.Default | Layer2));
        context.AddDirectionalLight(Sun(4, LightingLayers.None));
        context.AddPointLight(Lamp(1, 1));
        context.AddPointLight(Lamp(2, 2, Layer2));
        context.AddSpotLight(Spot(1, 1));
        context.AddSpotLight(Spot(2, 2, Layer2));

        AssertLights(context, LightingLayers.Default, new[] { 1, 3 }, new[] { 1 });
        AssertLights(context, Layer2, new[] { 2, 3 }, new[] { 2 });
        AssertLights(context, LightingLayers.Default | Layer2, new[] { 1, 2, 3 }, new[] { 1, 2 });
        AssertLights(context, LightingLayers.All, new[] { 1, 2, 3 }, new[] { 1, 2 });
        AssertLights(context, Layer3, Array.Empty<int>(), Array.Empty<int>());
        AssertLights(context, LightingLayers.None, Array.Empty<int>(), Array.Empty<int>());
        Assert.Same(context, context.ForLayers(LightingLayers.Default));
        Assert.Equal(context.AmbientColor, context.ForLayers(LightingLayers.None).AmbientColor);
    }

    [Fact]
    public void FourModelsOfThreeLights_EachReceiveTheirs_PastTheCapOfOneMask()
    {
        var context = Collected();
        var masks = new[] { LightingLayers.Default, Layer2, Layer3, LightingLayers.Layer16 };
        for (int light = 0; light < 3; light++)
        for (int model = 0; model < masks.Length; model++)
        {
            context.AddDirectionalLight(Sun(model * 10 + light, masks[model]));
        }

        for (int model = 0; model < masks.Length; model++)
        {
            Assert.Equal(new[] { model * 10, model * 10 + 1, model * 10 + 2 }, Suns(context.ForLayers(masks[model])));
        }
    }

    [Fact]
    public void TheCapOfEachMask_IsEight_InTheOrderOfTheWorldThenByScore()
    {
        var context = Collected();
        for (int i = 0; i < 12; i++)
        {
            context.AddDirectionalLight(Sun(i, LightingLayers.Default | Layer2));
            // The farther, the lower the score; added out of order.
            int distance = (i * 5) % 12;
            context.AddPointLight(Lamp(distance, distance, i % 2 == 0 ? LightingLayers.Default : Layer2));
            context.AddSpotLight(Spot(distance, distance, i % 2 == 0 ? LightingLayers.Default : Layer2));
        }

        var both = LightingLayers.Default | Layer2;
        foreach (var layers in new[] { LightingLayers.Default, Layer2, both })
        {
            Assert.Equal(Enumerable.Range(0, 8), Suns(context.ForLayers(layers)));
        }

        Assert.Equal(Enumerable.Range(0, 8), Lamps(context.ForLayers(both)));
        Assert.Equal(Enumerable.Range(0, 8), Spots(context.ForLayers(both)));
        Assert.Equal(Enumerable.Range(0, 12).Where(i => (i * 5) % 12 % 2 == 0).Count(), Lamps(context).Length);
        Assert.Equal(Enumerable.Range(0, 12), Lamps(context).Concat(Lamps(context.ForLayers(Layer2))).Order());
        Assert.Equal(Lamps(context).Order(), Lamps(context));
    }

    /// <summary>The choice of before the layers, restated: the first eight, or the eight best scores, the first added first when equal.</summary>
    [Fact]
    public void TheDefaultMask_ChoosesAsBefore_PastTheCapToo()
    {
        var random = new Random(608);
        for (int round = 0; round < 50; round++)
        {
            var context = Collected();
            var lamps = Enumerable.Range(0, random.Next(1, 100)).Select(id => (Id: id, Distance: random.Next(0, 30))).ToArray();
            foreach (var lamp in lamps)
            {
                context.AddDirectionalLight(Sun(lamp.Id));
                context.AddPointLight(Lamp(lamp.Id, lamp.Distance));
                context.AddSpotLight(Spot(lamp.Id, lamp.Distance));
            }

            var expected = lamps.OrderBy(lamp => lamp.Distance).Take(8).Select(lamp => lamp.Id).ToArray();
            Assert.Equal(lamps.Take(8).Select(lamp => lamp.Id), Suns(context));
            Assert.Equal(expected, Lamps(context));
            Assert.Equal(expected, Spots(context));
        }
    }

    [Fact]
    public void ALightThatLeavesTheDefaultLights_IsStillThereForTheOtherMasks()
    {
        var context = Collected();
        context.AddPointLight(Lamp(99, 50, LightingLayers.Default | Layer2));
        for (int i = 0; i < 8; i++)
        {
            context.AddPointLight(Lamp(i, i));
        }

        Assert.DoesNotContain(99, Lamps(context));
        Assert.Equal(new[] { 99 }, Lamps(context.ForLayers(Layer2)));
    }

    [Fact]
    public void PastTheCandidates_TheFirstSunsAndTheBestLampsAreKept()
    {
        var context = Collected();
        int count = LightingContext.MaxCandidateLights + 20;
        for (int i = 0; i < count; i++)
        {
            context.AddDirectionalLight(Sun(i, i < LightingContext.MaxCandidateLights - 1 ? Layer3 : Layer2));
            // The last ones added are the closest.
            context.AddPointLight(Lamp(i, count - i, Layer2));
        }

        Assert.Equal(new[] { LightingContext.MaxCandidateLights - 1 }, Suns(context.ForLayers(Layer2)));
        Assert.Equal(Enumerable.Range(0, 8).Select(i => count - 1 - i), Lamps(context.ForLayers(Layer2)));
    }

    [Fact]
    public void TheFirstLightThatCasts_IsFoundWhateverItsLayerAndItsRank()
    {
        var context = Collected();
        for (int i = 0; i < 10; i++)
        {
            context.AddDirectionalLight(Sun(i));
        }

        Assert.False(context.TryFindShadowCaster(out _, out int rank));
        Assert.Equal(-1, rank);

        var none = Collected();
        none.CopyFrom(context);
        context.AddDirectionalLight(Sun(10, Layer2, castShadows: true));
        context.AddDirectionalLight(Sun(11, castShadows: true));
        Assert.True(context.TryFindShadowCaster(out DirectionalLight light, out rank));
        Assert.Equal(10, Id(light.SpecularColor));
        Assert.Equal(10, rank);
        Assert.Equal(-1, context.FindDirectionalLight(rank));
        Assert.Equal(0, context.ForLayers(Layer2).FindDirectionalLight(rank));
        Assert.Equal(-1, context.ForLayers(Layer3).FindDirectionalLight(rank));

        // A light on no layer lights nothing, and still casts.
        none.AddDirectionalLight(Sun(12, LightingLayers.None, castShadows: true));
        Assert.True(none.TryFindShadowCaster(out light, out _));
        Assert.Equal(12, Id(light.SpecularColor));
    }

    [Fact]
    public void TheRankOfTheShadowLight_IsTranslatedForEachMask()
    {
        var context = Collected();
        context.AddDirectionalLight(Sun(0, Layer2));
        context.AddDirectionalLight(Sun(1));
        context.AddDirectionalLight(Sun(2, Layer3));
        context.AddDirectionalLight(Sun(3, LightingLayers.All, castShadows: true));

        Assert.True(context.TryFindShadowCaster(out _, out int rank));
        Assert.Equal(3, rank);
        Assert.Equal(1, context.FindDirectionalLight(rank));
        Assert.Equal(1, context.ForLayers(Layer2).FindDirectionalLight(rank));
        Assert.Equal(3, context.ForLayers(LightingLayers.All).FindDirectionalLight(rank));
        Assert.Equal(0, context.ForLayers(LightingLayers.Layer4).FindDirectionalLight(rank));
    }

    [Fact]
    public void ACopy_GivesTheSameLightsForEveryMask()
    {
        var context = Collected();
        for (int i = 0; i < 12; i++)
        {
            context.AddDirectionalLight(Sun(i, i % 3 == 0 ? Layer2 : LightingLayers.Default));
            context.AddPointLight(Lamp(i, i, i % 3 == 0 ? Layer2 : LightingLayers.Default));
            context.AddSpotLight(Spot(i, i, i % 3 == 0 ? Layer2 : LightingLayers.Default));
        }

        var copy = new LightingContext();
        copy.AddPointLight(Lamp(50, 1, Layer3));
        Assert.Equal(new[] { 50 }, Lamps(copy.ForLayers(Layer3)));
        copy.CopyFrom(context);

        foreach (var layers in new[] { LightingLayers.Default, Layer2, Layer3, LightingLayers.All })
        {
            Assert.Equal(Suns(context.ForLayers(layers)), Suns(copy.ForLayers(layers)));
            Assert.Equal(Lamps(context.ForLayers(layers)), Lamps(copy.ForLayers(layers)));
            Assert.Equal(Spots(context.ForLayers(layers)), Spots(copy.ForLayers(layers)));
        }

        copy.ClearLights();
        Assert.Empty(Suns(copy.ForLayers(LightingLayers.All)));
        Assert.Empty(Lamps(copy.ForLayers(LightingLayers.All)));
        Assert.Empty(Spots(copy.ForLayers(LightingLayers.All)));
    }

    [Fact]
    public void ArraysFilledByHand_AreReadByEveryMask()
    {
        var context = new LightingContext { AmbientColor = Vector3.One };
        context.DirectionalLights[0] = Sun(1);
        context.DirectionalLights[1] = Sun(2, Layer2);
        context.ActiveDirectionalLightCount = 2;
        context.PointLights[0] = Lamp(3, 1, LightingLayers.All);
        context.ActivePointLightCount = 1;
        context.SpotLights[0] = Spot(4, 1, Layer2);
        context.ActiveSpotLightCount = 1;

        // The default mask reads the arrays as they are, whatever the code put there.
        Assert.Equal(new[] { 1, 2 }, Suns(context.ForLayers(LightingLayers.Default)));
        Assert.Equal(new[] { 2 }, Suns(context.ForLayers(Layer2)));
        Assert.Equal(new[] { 3 }, Lamps(context.ForLayers(Layer2)));
        Assert.Equal(new[] { 4 }, Spots(context.ForLayers(Layer2)));
        Assert.Equal(Vector3.One, context.ForLayers(Layer2).AmbientColor);

        // The next frame sees what was changed by hand since.
        context.DirectionalLights[1] = Sun(5, Layer2, castShadows: true);
        context.AmbientColor = Vector3.Zero;
        context.BeginDraws();
        Assert.Equal(new[] { 5 }, Suns(context.ForLayers(Layer2)));
        Assert.Equal(Vector3.Zero, context.ForLayers(Layer2).AmbientColor);
        Assert.True(context.TryFindShadowCaster(out _, out int rank));
        Assert.Equal(1, context.FindDirectionalLight(rank));
    }

    [Fact]
    public void AnArrayChangedByHandAfterTheLightsWereAdded_KeepsItsEffect()
    {
        var context = Collected();
        context.AddDirectionalLight(Sun(1, Layer2));
        context.AddDirectionalLight(Sun(2));
        context.DirectionalLights[0] = Sun(3, LightingLayers.All, castShadows: true);

        Assert.Equal(new[] { 3 }, Suns(context));
        Assert.Equal(new[] { 1, 3 }, Suns(context.ForLayers(Layer2)));
        Assert.True(context.TryFindShadowCaster(out _, out int rank));
        Assert.Equal(0, context.FindDirectionalLight(rank));
        Assert.Equal(1, context.ForLayers(Layer2).FindDirectionalLight(rank));
    }

    [Fact]
    public void AMask_IsChosenOnceForACollection_AndAgainWhenTheLightsChange()
    {
        var context = Collected();
        context.AddDirectionalLight(Sun(1, Layer2));
        var selection = context.ForLayers(Layer2);
        ulong stamp = selection.SelectionStamp;

        context.BeginDraws();
        Assert.Same(selection, context.ForLayers(Layer2));
        Assert.Equal(stamp, context.ForLayers(Layer2).SelectionStamp);

        context.AddDirectionalLight(Sun(2, Layer2));
        Assert.Equal(new[] { 1, 2 }, Suns(context.ForLayers(Layer2)));
        Assert.NotEqual(stamp, context.ForLayers(Layer2).SelectionStamp);
    }

    [Fact]
    public void MasksThatChangeAtEachFrame_DoNotAccumulate_AndAllocateNothingOnceMet()
    {
        var context = Collected();
        void Frame(int frame)
        {
            context.BeginCollection(Vector3.Zero, Vector3.Zero);
            for (int i = 0; i < 20; i++)
            {
                var layers = (LightingLayers)(1u << (i % 16));
                context.AddDirectionalLight(Sun(i, layers));
                context.AddPointLight(Lamp(i, i, layers));
                context.AddSpotLight(Spot(i, i, layers));
            }

            for (int i = 0; i < 5; i++)
            {
                context.ForLayers((LightingLayers)(2u + (uint)(frame * 5 + i) % 60000u));
            }
        }

        for (int frame = 0; frame < 10; frame++)
        {
            Frame(frame);
        }

        Assert.Equal(5, context.SelectionPoolSize);
        long start = AllocationWindow.Start();
        for (int frame = 10; frame < 300; frame++)
        {
            Frame(frame);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - start);
        Assert.Equal(5, context.SelectionPoolSize);
    }

    private static LightingContext Collected()
    {
        var context = new LightingContext();
        context.BeginCollection(Vector3.Zero, new Vector3(0.1f, 0.2f, 0.3f));
        return context;
    }

    // The identifier is in the red of the specular colour, whose negative green leaves it no weight: the distance alone gives the score.
    private static Vector3 Colour(int id) => new(id, -1000.0f, 0.0f);
    private static int Id(Vector3 colour) => (int)colour.X;

    private static DirectionalLight Sun(int id, LightingLayers layers = LightingLayers.Default, bool castShadows = false)
        => new(Vector3.Down, Vector3.Up, Colour(id), 1.0f, castShadows) { LightingLayers = layers };

    private static PointLight Lamp(int id, int distance, LightingLayers layers = LightingLayers.Default)
        => new(new Vector3(distance * 10.0f, 0.0f, 0.0f), Vector3.Up, Colour(id), 10.0f) { LightingLayers = layers };

    private static SpotLight Spot(int id, int distance, LightingLayers layers = LightingLayers.Default)
        => new(new Vector3(distance * 10.0f, 0.0f, 0.0f), Vector3.Down, Vector3.Up, Colour(id), 10.0f, 0.3f, 0.6f) { LightingLayers = layers };

    private static int[] Suns(LightingContext context)
        => context.DirectionalLights.Take(context.ActiveDirectionalLightCount).Select(light => Id(light.SpecularColor)).ToArray();

    private static int[] Lamps(LightingContext context)
        => context.PointLights.Take(context.ActivePointLightCount).Select(light => Id(light.SpecularColor)).ToArray();

    private static int[] Spots(LightingContext context)
        => context.SpotLights.Take(context.ActiveSpotLightCount).Select(light => Id(light.SpecularColor)).ToArray();

    private static void AssertLights(LightingContext context, LightingLayers layers, int[] suns, int[] locals)
    {
        var selection = context.ForLayers(layers);
        Assert.Equal(suns, Suns(selection));
        Assert.Equal(locals, Lamps(selection));
        Assert.Equal(locals, Spots(selection));
    }
}
