using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The colour settings of the display image (ADR-0156) in <c>Tonemap.fx</c> on a real device: a floating-point texture of known
/// values is drawn through the effect into a <c>Color</c> target, the way <c>RenderPipeline.DrawTonemap</c> does, and the output
/// is compared with a model computed on the processor. The flag at 0 gives the same pixels as an effect no uniform of which was
/// posed; the order of the three operations is the one of the original post-processing (offset, brightness, contrast), and the
/// five other orders are told apart. Skipped where no device can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class TonemapColorAdjustmentGpuTests
{
    private const float OneLevel = 1.0f / 255.0f;
    private const string Reinhard = "Tonemap_Reinhard";
    private const string AcesApprox = "Tonemap_AcesApprox";

    // Linear scene values of the three channels of each pixel of the chart, from black to far above 1.
    private static readonly float[] Levels = { 0.0f, 0.02f, 0.05f, 0.1f, 0.2f, 0.35f, 0.5f, 0.8f, 1.2f, 2.0f, 5.0f, 20.0f };

    public static TheoryData<string> Techniques => new() { Reinhard, AcesApprox };

    [GpuTheory]
    [MemberData(nameof(Techniques))]
    public void FlagAtZero_GivesTheSamePixelsAsAnEffectNoNewUniformOfWhichWasPosed(string technique)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var shared = LoadSharedEffect();
            try
            {
                using var fresh = NewContentManager();
                var freshEffect = fresh.Load<Effect>(BuiltInShaderCatalog.TonemapContentName);

                // The effect never touched by the new uniforms (only the exposure is posed, as the pipeline does): the shader defaults.
                var untouched = Draw(freshEffect, technique);

                // The shared effect carries non-neutral values with the flag at 0: the guard must skip them.
                SetAdjustment(shared, 0.0f, 0.5f, 2.0f, new Vector3(0.3f, -0.2f, 0.1f));
                var guarded = Draw(shared, technique);

                Assert.Equal(untouched, guarded);
            }
            finally
            {
                SetAdjustment(shared, 0.0f, 1.0f, 1.0f, Vector3.Zero);
            }
        });
    }

    [GpuTheory]
    [MemberData(nameof(Techniques))]
    public void EachSettingAloneAndTheThreeTogether_FollowTheModel(string technique)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var effect = LoadSharedEffect();
            try
            {
                var cases = new (string Name, float Brightness, float Contrast, Vector3 Offset)[]
                {
                    ("brightness", 0.95f, 1.0f, Vector3.Zero),
                    ("contrast", 1.0f, 1.05f, Vector3.Zero),
                    ("offset", 1.0f, 1.0f, new Vector3(0.027f, -0.0105f, -0.0175f)),
                    ("the three of the original", 0.95f, 1.05f, new Vector3(0.027f, -0.0105f, -0.0175f)),
                };

                foreach (var (name, brightness, contrast, offset) in cases)
                {
                    SetAdjustment(effect, 1.0f, brightness, contrast, offset);
                    Color[] output = Draw(effect, technique);

                    AssertModel(output, technique, "OBC", brightness, contrast, offset, name);
                }
            }
            finally
            {
                SetAdjustment(effect, 0.0f, 1.0f, 1.0f, Vector3.Zero);
            }
        });
    }

    [GpuTheory]
    [MemberData(nameof(Techniques))]
    public void TheOrder_IsOffsetBrightnessContrast_AndTheFiveOthersAreTold(string technique)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var effect = LoadSharedEffect();
            try
            {
                var offset = new Vector3(0.2f);
                const float brightness = 0.5f;
                const float contrast = 1.6f;
                SetAdjustment(effect, 1.0f, brightness, contrast, offset);
                Color[] output = Draw(effect, technique);

                // Offset, brightness, contrast: 0.8 x - 0.14 on every channel.
                AssertModel(output, technique, "OBC", brightness, contrast, offset, "the original order");
                AssertAffine(output, technique, 0.8f, -0.14f);

                // Brightness x contrast is 0.8, not 1, so each other order gives another offset: 10.2, 22.95, 38.25, 40.8 and
                // 48.45 levels of 255 away. Each must differ by more than 4 / 255 on at least one pixel of the chart whose
                // display value is between 0.3 and 1.
                var others = new (string Order, string Description)[]
                {
                    ("BCO", "brightness, contrast, offset"),
                    ("COB", "contrast, offset, brightness"),
                    ("OCB", "offset, contrast, brightness"),
                    ("BOC", "brightness, offset, contrast"),
                    ("CBO", "contrast, brightness, offset"),
                };

                foreach (var (order, description) in others)
                {
                    float largest = 0.0f;
                    for (int pixel = 0; pixel < Levels.Length; pixel++)
                    {
                        for (int channel = 0; channel < 3; channel++)
                        {
                            float x = DisplayValue(technique, ChannelLevel(pixel, channel));
                            if (x < 0.3f || x > 1.0f)
                            {
                                continue;
                            }

                            float other = Math.Clamp(ApplyOrder(x, order, brightness, contrast, Component(offset, channel)), 0.0f, 1.0f);
                            float measured = Channel(output[pixel], channel) / 255.0f;
                            largest = Math.Max(largest, Math.Abs(measured - other));
                        }
                    }

                    Assert.True(largest > 4.0f * OneLevel, $"the output must differ from the order {description} by more than 4 / 255, differs by {largest * 255.0f:F1}");
                }
            }
            finally
            {
                SetAdjustment(effect, 0.0f, 1.0f, 1.0f, Vector3.Zero);
            }
        });
    }

    [GpuTheory]
    [MemberData(nameof(Techniques))]
    public void TheResult_IsClampedToZeroAndOne(string technique)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var effect = LoadSharedEffect();
            try
            {
                SetAdjustment(effect, 1.0f, 1.0f, 1.0f, new Vector3(0.8f));
                Color[] above = Draw(effect, technique);
                AssertModel(above, technique, "OBC", 1.0f, 1.0f, new Vector3(0.8f), "above one");
                Assert.Contains(above, pixel => pixel.R == 255);

                SetAdjustment(effect, 1.0f, 1.0f, 1.0f, new Vector3(-0.9f));
                Color[] below = Draw(effect, technique);
                AssertModel(below, technique, "OBC", 1.0f, 1.0f, new Vector3(-0.9f), "below zero");
                Assert.Contains(below, pixel => pixel.R == 0);

                // A contrast far above one pushes both ends out of the range at once.
                SetAdjustment(effect, 1.0f, 1.0f, 8.0f, Vector3.Zero);
                Color[] contrasted = Draw(effect, technique);
                AssertModel(contrasted, technique, "OBC", 1.0f, 8.0f, Vector3.Zero, "contrast 8");
                Assert.Contains(contrasted, pixel => pixel.R == 255);
                Assert.Contains(contrasted, pixel => pixel.R == 0);
            }
            finally
            {
                SetAdjustment(effect, 0.0f, 1.0f, 1.0f, Vector3.Zero);
            }
        });
    }

    // ---- Model --------------------------------------------------------------------------------------------------------------

    private static float ChannelLevel(int pixel, int channel)
    {
        // Red follows the chart, green runs it backwards and blue is shifted, so every pixel mixes three levels.
        int index = channel switch
        {
            0 => pixel,
            1 => Levels.Length - 1 - pixel,
            _ => (pixel + 4) % Levels.Length,
        };
        return Levels[index];
    }

    /// <summary>The display value of a linear scene value: the operator, then the 1 / 2.2 power law (exposure 1).</summary>
    private static float DisplayValue(string technique, float scene)
    {
        double c = Math.Max(scene, 0.0);
        c = technique == Reinhard
            ? c / (1.0 + c)
            : c * (2.51 * c + 0.03) / (c * (2.43 * c + 0.59) + 0.14);
        return (float)Math.Pow(Math.Clamp(c, 0.0, 1.0), 1.0 / 2.2);
    }

    /// <summary>The three operations in the given order ("O" offset, "B" brightness, "C" contrast), without the final clamp.</summary>
    private static float ApplyOrder(float x, string order, float brightness, float contrast, float offset)
    {
        foreach (char operation in order)
        {
            x = operation switch
            {
                'O' => x + offset,
                'B' => x * brightness,
                _ => (x - 0.5f) * contrast + 0.5f,
            };
        }

        return x;
    }

    private static float Component(Vector3 value, int channel) => channel switch { 0 => value.X, 1 => value.Y, _ => value.Z };

    private static float Channel(Color color, int channel) => channel switch { 0 => color.R, 1 => color.G, _ => color.B };

    private static void AssertModel(Color[] output, string technique, string order, float brightness, float contrast, Vector3 offset, string label)
    {
        for (int pixel = 0; pixel < Levels.Length; pixel++)
        {
            for (int channel = 0; channel < 3; channel++)
            {
                float x = DisplayValue(technique, ChannelLevel(pixel, channel));
                float expected = Math.Clamp(ApplyOrder(x, order, brightness, contrast, Component(offset, channel)), 0.0f, 1.0f);
                float measured = Channel(output[pixel], channel) / 255.0f;
                Assert.True(
                    Math.Abs(measured - expected) <= OneLevel,
                    $"{technique}, {label}, pixel {pixel}, channel {channel}: expected {expected * 255.0f:F2} / 255, got {measured * 255.0f:F0}");
            }
        }
    }

    private static void AssertAffine(Color[] output, string technique, float slope, float intercept)
    {
        int checkedPixels = 0;
        for (int pixel = 0; pixel < Levels.Length; pixel++)
        {
            for (int channel = 0; channel < 3; channel++)
            {
                float x = DisplayValue(technique, ChannelLevel(pixel, channel));
                if (x < 0.3f || x > 1.0f)
                {
                    continue;
                }

                checkedPixels++;
                float measured = Channel(output[pixel], channel) / 255.0f;
                Assert.InRange(Math.Abs(measured - (slope * x + intercept)), 0.0f, OneLevel);
            }
        }

        Assert.True(checkedPixels > 0, "the chart must hold at least one value whose display value is between 0.3 and 1");
    }

    // ---- Drawing ------------------------------------------------------------------------------------------------------------

    private static Effect LoadSharedEffect()
        => GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.TonemapContentName);

    private static ContentManager NewContentManager()
        => new(GpuDeviceHost.Instance.Game.Services, GpuDeviceHost.Instance.Game.Content.RootDirectory);

    private static void SetAdjustment(Effect effect, float active, float brightness, float contrast, Vector3 offset)
    {
        effect.Parameters[ShaderParameterNames.ColorAdjustmentActive].SetValue(active);
        effect.Parameters[ShaderParameterNames.Brightness].SetValue(brightness);
        effect.Parameters[ShaderParameterNames.Contrast].SetValue(contrast);
        effect.Parameters[ShaderParameterNames.ColorOffset].SetValue(offset);
    }

    /// <summary>Draws the chart 1:1 through the technique into a Color target, like DrawTonemap, and reads it back.</summary>
    private static Color[] Draw(Effect effect, string technique)
    {
        var device = GpuDeviceHost.Instance.GraphicsDevice;
        int width = Levels.Length;

        var scene = new Vector4[width];
        for (int pixel = 0; pixel < width; pixel++)
        {
            scene[pixel] = new Vector4(ChannelLevel(pixel, 0), ChannelLevel(pixel, 1), ChannelLevel(pixel, 2), 1.0f);
        }

        using var source = new Texture2D(device, width, 1, false, SurfaceFormat.Vector4);
        source.SetData(scene);
        using var target = new RenderTarget2D(device, width, 1, false, SurfaceFormat.Color, DepthFormat.None);
        using var spriteBatch = new SpriteBatch(device);

        effect.CurrentTechnique = effect.Techniques[technique];
        effect.Parameters[ShaderParameterNames.Exposure].SetValue(1.0f);

        device.SetRenderTarget(target);
        device.Viewport = new Viewport(0, 0, width, 1);
        device.Clear(new Color(255, 0, 255, 255));
        spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone, effect);
        spriteBatch.Draw(source, new Rectangle(0, 0, width, 1), Color.White);
        spriteBatch.End();
        device.SetRenderTarget(null);

        var output = new Color[width];
        target.GetData(output);
        return output;
    }
}
