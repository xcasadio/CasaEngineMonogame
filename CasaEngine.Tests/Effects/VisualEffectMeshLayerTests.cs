using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities.Components;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>The render layer of an effect mesh, set on the model of the element for its whole life (ADR-0415).</summary>
public sealed partial class VisualEffectRuntimeTests
{
    [Fact]
    public void TheLayerAndThePriority_AreThoseOfTheModelOfTheElement()
    {
        var fixture = new Fixture();
        VisualEffectMeshElement sky = Mesh(fixture, 0.0, null, Number(EffectTrackInterpolation.Linear, (0.0, 0f), (1.0, 1f)));
        sky.RenderLayer = MeshRenderLayer.Background;
        VisualEffectMeshElement tunnel = Mesh(fixture, 0.0, null);
        tunnel.RenderLayer = MeshRenderLayer.Background;
        tunnel.BackgroundPriority = 3;
        VisualEffectMeshElement plain = Mesh(fixture, 0.0, null);
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(2.0, sky, tunnel, plain)) > 0, director.LastEffectFailure);

        StaticModelComponent[] models = fixture.Elements().Select(static entity => (StaticModelComponent)entity.RootComponent!).ToArray();
        Assert.Equal((MeshRenderLayer.Background, 0), (models[0].RenderLayer, models[0].BackgroundPriority));
        Assert.Equal((MeshRenderLayer.Background, 3), (models[1].RenderLayer, models[1].BackgroundPriority));
        Assert.Equal((MeshRenderLayer.Default, 0), (models[2].RenderLayer, models[2].BackgroundPriority));

        // The fade is the opacity track of the element.
        Assert.Equal(0f, models[0].EffectDraw.Opacity);
        for (int step = 0; step < Rate / 2; step++)
        {
            director.Step();
        }

        Assert.Equal(0.5f, models[0].EffectDraw.Opacity);
        Assert.Equal(MeshRenderLayer.Background, models[0].RenderLayer);
    }
}
