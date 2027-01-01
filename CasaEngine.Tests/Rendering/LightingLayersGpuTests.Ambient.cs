using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The ambient of a model (ADR-0608). The reference is the same scene without it, in a world whose flat ambient is that colour: the
/// environment map keeps its reflections and gives no diffuse light.
/// </summary>
public sealed partial class LightingLayersGpuTests
{
    private static readonly Color?[] Ambients = { null, new Color(200, 60, 20), Color.Black };

    [GpuTheory]
    [MemberData(nameof(Kinds))]
    public void AnAmbientOfItsOwn_ReplacesTheOneOfTheWorld_ForThatModelOnly(Kind kind)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            foreach (bool linear in Booleans)
            foreach (bool environment in Booleans)
            foreach (var layers in new[] { Layer1, Layer2, LightingLayers.None })
            {
                var references = new Color[Ambients.Length][];
                for (int i = 0; i < Ambients.Length; i++)
                {
                    scene.UseEnvironment(linear, environment, Ambients[i]);
                    references[i] = scene.DrawReference(kind, layers);
                }

                Assert.Equal(Ambients.Length, references.Select(image => image[Scene.LeftPixel]).Distinct().Count());

                scene.UseEnvironment(linear, environment);
                scene.SetLights(Layered());
                for (int left = 0; left < Ambients.Length; left++)
                for (int right = 0; right < Ambients.Length; right++)
                {
                    Color[] image = scene.Draw(
                        new Model(kind, false, layers) { Ambient = Ambients[left] },
                        new Model(kind, true, layers) { Ambient = Ambients[right] });
                    string label = $"{kind}, linear={linear}, environment={environment}, {layers}, {Ambients[left]} beside {Ambients[right]}";
                    AssertHalf(references[left], image, rightHalf: false, label);
                    AssertHalf(references[right], image, rightHalf: true, label);
                }
            }
        });
    }

    /// <summary>The next model may change the lights and the ambient at once: what the lights write over the ambient must not stay.</summary>
    [GpuFact]
    public void AnAmbientAndLayersThatChangeTogether_KeepNothingOfTheModelBefore()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            foreach (var kind in Enum.GetValues<Kind>())
            foreach (var path in new[] { Path.Opaque, Path.Translucent, Path.Background })
            {
                var references = new Dictionary<(LightingLayers, Color?), Color[]>();
                foreach (var ambient in Ambients)
                foreach (var layers in new[] { Layer1, Layer2 })
                {
                    scene.UseEnvironment(false, true, ambient);
                    references[(layers, ambient)] = scene.DrawReference(kind, layers, path);
                }

                scene.UseEnvironment(false, true);
                scene.SetLights(Layered());
                foreach (var left in references)
                foreach (var right in references)
                {
                    Color[] image = scene.Draw(
                        new Model(kind, false, left.Key.Item1, path) { Ambient = left.Key.Item2 },
                        new Model(kind, true, right.Key.Item1, path) { Ambient = right.Key.Item2 });
                    AssertHalf(left.Value, image, rightHalf: false, $"{kind}, {path}, {left.Key} beside {right.Key}");
                    AssertHalf(right.Value, image, rightHalf: true, $"{kind}, {path}, {left.Key} beside {right.Key}");
                }
            }
        });
    }

    [GpuTheory]
    [MemberData(nameof(Kinds))]
    public void TenAmbients_SendTheLightsOnce(Kind kind)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            scene.UseEnvironment(false, true);
            scene.SetLights(Layered());

            var stats = new RenderStats();
            scene.Draw(stats, Enumerable.Range(0, 10).Select(i => new Model(kind, i % 2 == 1, Layer2) { Ambient = new Color(i * 20, 0, 0) }).ToArray());
            Assert.Equal((1, 1, 10), (stats.EffectBinds, stats.LightBinds, stats.AmbientBinds));

            // A world that sets nothing sends nothing more.
            stats = new RenderStats();
            scene.Draw(stats, Enumerable.Range(0, 10).Select(i => new Model(kind, i % 2 == 1, Layer1)).ToArray());
            Assert.Equal((1, 1, 0), (stats.EffectBinds, stats.LightBinds, stats.AmbientBinds));
        });
    }
}
