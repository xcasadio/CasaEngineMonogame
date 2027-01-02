using System;
using System.Collections.Generic;
using CasaEngine.Editor.Inspector;
using CasaEngine.Framework.Particles.Authoring;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// The rows that edit the keys of a <see cref="FloatCurve"/> or of a <see cref="ColorGradient"/>, shared by the inspectors of the particle
/// effects and of the visual effects. An edit replaces the whole value; the selected key keeps its identity when keys move.
/// </summary>
/// <param name="applyChange">Makes a change of the document, with its label in the history, and whether the rows are built again.</param>
internal sealed class CurveAndGradientEditors(MGWindow window, EffectDocumentSelection selection, Action<Action, string, bool> applyChange)
{
    private MGElement CreateLabeledFloatField(string label, float value, float min, float max, float step, Action<float> onChanged)
    {
        var field = new NumericField(window, label, min, max, step)
        {
            PreferredWidth = 120,
            AcceptsMouseScrollWheel = false,
        };
        field.Value = value;
        field.ValueChanged += (_, nextValue) => onChanged(nextValue);
        return field;
    }

    /// <summary>The keys of a curve under <paramref name="path"/>, one row each, and its presets.</summary>
    public MGElement CreateCurveEditor(string path, string label, FloatCurve curve, Action<FloatCurve> set)
    {
        FloatCurve currentCurve = CloneCurve(curve);
        string prefix = path + "/key";

        void Change(FloatCurve value, bool refresh, Action updateIds = null)
        {
            currentCurve = value;
            applyChange(() =>
            {
                updateIds?.Invoke();
                set(value);
            }, label, refresh);
        }

        void Preset(FloatCurve value)
        {
            int count = currentCurve.Keys.Count;
            Change(value, true, () => ForgetKeys(prefix, count));
        }

        var stack = new MGStackPanel(window, Orientation.Vertical)
        {
            Spacing = 4,
        };

        var toolbar = new MGStackPanel(window, Orientation.Horizontal)
        {
            Spacing = 4,
        };
        toolbar.TryAddChild(CreateCompactButton("Add Key", () =>
        {
            // The new key has time 1, after the existing keys (including any at 1).
            Change(AddCurveKey(currentCurve), true);
        }));
        toolbar.TryAddChild(CreateCompactButton("Constant", () => Preset(FloatCurve.Constant(1.0f))));
        toolbar.TryAddChild(CreateCompactButton("Fade In", () => Preset(FloatCurve.FadeIn())));
        toolbar.TryAddChild(CreateCompactButton("Fade Out", () => Preset(FloatCurve.FadeOut())));
        toolbar.TryAddChild(CreateCompactButton("Bell", () => Preset(FloatCurve.Bell())));
        toolbar.TryAddChild(CreateCompactButton("Pulse", () => Preset(FloatCurve.Pulse())));
        toolbar.TryAddChild(CreateCompactButton("Ease Out", () => Preset(FloatCurve.EaseOut())));
        toolbar.TryAddChild(CreateCompactButton("Pop", () => Preset(FloatCurve.Pop())));
        toolbar.TryAddChild(CreateCompactButton("Reset", () => Preset(FloatCurve.Constant(1.0f))));
        stack.TryAddChild(toolbar);

        for (int keyIndex = 0; keyIndex < curve.Keys.Count; keyIndex++)
        {
            int capturedIndex = keyIndex;
            FloatCurveKey key = curve.Keys[keyIndex];
            var row = new MGStackPanel(window, Orientation.Horizontal)
            {
                Spacing = 4,
            };
            row.TryAddChild(new MGTextBlock(window, $"#{keyIndex + 1}")
            {
                PreferredWidth = 28,
                VerticalAlignment = VerticalAlignment.Center,
            });
            row.TryAddChild(CreateLabeledFloatField("T", key.Time, 0.0f, 1.0f, 0.05f, value =>
            {
                FloatCurveKey currentKey = GetCurveKeyOrFallback(currentCurve, capturedIndex, key);
                int target = MovedKeyIndex(currentCurve.Keys, capturedIndex, value, static entry => entry.Time);
                Change(ReplaceCurveKey(currentCurve, capturedIndex, value, currentKey.Value), true,
                    () => selection.Move(prefix, capturedIndex, target));
            }));
            row.TryAddChild(CreateLabeledFloatField("V", key.Value, -100000.0f, 100000.0f, 0.05f, value =>
            {
                FloatCurveKey currentKey = GetCurveKeyOrFallback(currentCurve, capturedIndex, key);
                Change(ReplaceCurveKey(currentCurve, capturedIndex, currentKey.Time, value), false);
            }));
            MGButton remove = CreateCompactButton("Remove", () =>
            {
                int count = currentCurve.Keys.Count;
                Change(RemoveCurveKey(currentCurve, capturedIndex), true,
                    () => selection.Remove(prefix, count, capturedIndex));
            });
            // A curve needs a key: the writer refuses one without any.
            remove.IsEnabled = curve.Keys.Count > 1;
            row.TryAddChild(remove);
            stack.TryAddChild(row);
        }

        return stack;
    }

    /// <summary>The colour and alpha keys of a gradient under <paramref name="path"/>, one row each, and its presets.</summary>
    public MGElement CreateGradientEditor(string path, string label, ColorGradient gradient, Action<ColorGradient> set, bool atBirth)
    {
        ColorGradient currentGradient = CloneGradient(gradient);
        string colorPrefix = path + "/color";
        string alphaPrefix = path + "/alpha";

        void Change(ColorGradient value, bool refresh, Action updateIds = null)
        {
            currentGradient = value;
            applyChange(() =>
            {
                updateIds?.Invoke();
                set(value);
            }, label, refresh);
        }

        void Preset(ColorGradient value)
        {
            var previous = currentGradient;
            Change(value, true, () => ForgetGradientKeys(path, previous));
        }

        var stack = new MGStackPanel(window, Orientation.Vertical)
        {
            Spacing = 4,
        };

        var presetRow = new MGStackPanel(window, Orientation.Horizontal)
        {
            Spacing = 4,
        };
        presetRow.TryAddChild(CreateCompactButton("White", () => Preset(ColorGradient.White)));
        // A start gradient is read at time 0 only: these three are transparent there and would hide every particle.
        if (!atBirth)
        {
            presetRow.TryAddChild(CreateCompactButton("Fire", () => Preset(ColorGradient.Fire())));
            presetRow.TryAddChild(CreateCompactButton("Smoke", () => Preset(ColorGradient.Smoke())));
            presetRow.TryAddChild(CreateCompactButton("Magic", () => Preset(ColorGradient.MagicBlue())));
        }

        presetRow.TryAddChild(CreateCompactButton("Spark", () => Preset(ColorGradient.Spark())));
        presetRow.TryAddChild(CreateCompactButton("Ember", () => Preset(ColorGradient.Ember())));
        presetRow.TryAddChild(CreateCompactButton("Reset", () => Preset(ColorGradient.White)));
        stack.TryAddChild(presetRow);

        var colorToolbar = new MGStackPanel(window, Orientation.Horizontal)
        {
            Spacing = 4,
        };
        colorToolbar.TryAddChild(new MGTextBlock(window, "Color Keys")
        {
            PreferredWidth = 84,
            VerticalAlignment = VerticalAlignment.Center,
            Opacity = 0.8f,
        });
        colorToolbar.TryAddChild(CreateCompactButton("Add Color", () =>
        {
            Change(AddGradientColorKey(currentGradient), true);
        }));
        stack.TryAddChild(colorToolbar);

        for (int keyIndex = 0; keyIndex < gradient.ColorKeys.Count; keyIndex++)
        {
            int capturedIndex = keyIndex;
            ColorGradientKey key = gradient.ColorKeys[keyIndex];
            var row = new MGStackPanel(window, Orientation.Horizontal)
            {
                Spacing = 4,
            };
            row.TryAddChild(new MGTextBlock(window, $"#{keyIndex + 1}")
            {
                PreferredWidth = 28,
                VerticalAlignment = VerticalAlignment.Center,
            });
            row.TryAddChild(CreateLabeledFloatField("T", key.Time, 0.0f, 1.0f, 0.05f, value =>
            {
                ColorGradientKey currentKey = GetColorKeyOrFallback(currentGradient, capturedIndex, key);
                int target = MovedKeyIndex(currentGradient.ColorKeys, capturedIndex, value, static entry => entry.Time);
                Change(ReplaceGradientColorKey(currentGradient, capturedIndex, value, currentKey.Color, currentKey.Intensity), true,
                    () => selection.Move(colorPrefix, capturedIndex, target));
            }));
            // ADR-0397: the HDR picker shows the colour times the intensity of the key, and splits an edited value back by its
            // largest channel.
            Vector3ColorEditor colorEditor = new(window, ParticleAssetInspectorPanel.HdrValue(key));
            colorEditor.ValueChanged += (_, updatedValue) =>
            {
                ColorGradientKey currentKey = GetColorKeyOrFallback(currentGradient, capturedIndex, key);
                ParticleAssetInspectorPanel.SplitHdr(updatedValue, currentKey.Color.A, out Color color, out float intensity);
                Change(ReplaceGradientColorKey(currentGradient, capturedIndex, currentKey.Time, color, intensity), false);
            };
            row.TryAddChild(colorEditor);
            row.TryAddChild(CreateCompactButton("Remove", () =>
            {
                int count = currentGradient.ColorKeys.Count;
                Change(RemoveGradientColorKey(currentGradient, capturedIndex), true,
                    () => selection.Remove(colorPrefix, count, capturedIndex));
            }));
            stack.TryAddChild(row);
        }

        var alphaToolbar = new MGStackPanel(window, Orientation.Horizontal)
        {
            Spacing = 4,
        };
        alphaToolbar.TryAddChild(new MGTextBlock(window, "Alpha Keys")
        {
            PreferredWidth = 84,
            VerticalAlignment = VerticalAlignment.Center,
            Opacity = 0.8f,
        });
        alphaToolbar.TryAddChild(CreateCompactButton("Add Alpha", () =>
        {
            Change(AddGradientAlphaKey(currentGradient), true);
        }));
        stack.TryAddChild(alphaToolbar);

        for (int keyIndex = 0; keyIndex < gradient.AlphaKeys.Count; keyIndex++)
        {
            int capturedIndex = keyIndex;
            AlphaGradientKey key = gradient.AlphaKeys[keyIndex];
            var row = new MGStackPanel(window, Orientation.Horizontal)
            {
                Spacing = 4,
            };
            row.TryAddChild(new MGTextBlock(window, $"#{keyIndex + 1}")
            {
                PreferredWidth = 28,
                VerticalAlignment = VerticalAlignment.Center,
            });
            row.TryAddChild(CreateLabeledFloatField("T", key.Time, 0.0f, 1.0f, 0.05f, value =>
            {
                AlphaGradientKey currentKey = GetAlphaKeyOrFallback(currentGradient, capturedIndex, key);
                int target = MovedKeyIndex(currentGradient.AlphaKeys, capturedIndex, value, static entry => entry.Time);
                Change(ReplaceGradientAlphaKey(currentGradient, capturedIndex, value, currentKey.Alpha), true,
                    () => selection.Move(alphaPrefix, capturedIndex, target));
            }));
            row.TryAddChild(CreateLabeledFloatField("A", key.Alpha, 0.0f, 1.0f, 0.05f, value =>
            {
                AlphaGradientKey currentKey = GetAlphaKeyOrFallback(currentGradient, capturedIndex, key);
                Change(ReplaceGradientAlphaKey(currentGradient, capturedIndex, currentKey.Time, value), false);
            }));
            row.TryAddChild(CreateCompactButton("Remove", () =>
            {
                int count = currentGradient.AlphaKeys.Count;
                Change(RemoveGradientAlphaKey(currentGradient, capturedIndex), true,
                    () => selection.Remove(alphaPrefix, count, capturedIndex));
            }));
            stack.TryAddChild(row);
        }

        return stack;
    }

    private static int MovedKeyIndex<T>(IReadOnlyList<T> keys, int index, float time, Func<T, float> getTime)
    {
        int target = 0;
        // The curve and gradient builders keep insertion order when times are equal.
        for (int other = 0; other < keys.Count; other++)
        {
            float otherTime = getTime(keys[other]);
            if (other != index && (otherTime < time || otherTime == time && other < index))
            {
                target++;
            }
        }

        return target;
    }

    public void ForgetGradientKeys(string path, ColorGradient gradient)
    {
        ForgetKeys(path + "/color", gradient?.ColorKeys.Count ?? 0);
        ForgetKeys(path + "/alpha", gradient?.AlphaKeys.Count ?? 0);
    }

    public void ForgetKeys(string prefix, int count)
    {
        for (int index = 0; index < count; index++)
        {
            selection.RemoveBranch(prefix + index);
        }
    }

    private MGButton CreateCompactButton(string label, Action onClick)
    {
        var button = new MGButton(window, _ => onClick())
        {
            PreferredWidth = 72,
        };
        button.SetContent(new MGTextBlock(window, label)
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        return button;
    }

    private static FloatCurve CloneCurve(FloatCurve curve)
    {
        var clone = new FloatCurve();
        for (int keyIndex = 0; keyIndex < curve.Keys.Count; keyIndex++)
        {
            clone.AddKey(curve.Keys[keyIndex]);
        }

        return clone;
    }

    private static FloatCurve AddCurveKey(FloatCurve curve)
    {
        var result = CloneCurve(curve);
        result.AddKey(1.0f, curve.Keys.Count == 0 ? 1.0f : curve.Keys[curve.Keys.Count - 1].Value);
        return result;
    }

    private static FloatCurve ReplaceCurveKey(FloatCurve curve, int keyIndex, float time, float value)
    {
        var result = new FloatCurve();
        for (int index = 0; index < curve.Keys.Count; index++)
        {
            FloatCurveKey key = curve.Keys[index];
            result.AddKey(index == keyIndex ? new FloatCurveKey(time, value) : key);
        }

        return result;
    }

    private static FloatCurve RemoveCurveKey(FloatCurve curve, int keyIndex)
    {
        var result = new FloatCurve();
        for (int index = 0; index < curve.Keys.Count; index++)
        {
            if (index != keyIndex)
            {
                result.AddKey(curve.Keys[index]);
            }
        }

        return result;
    }

    private static FloatCurveKey GetCurveKeyOrFallback(FloatCurve curve, int keyIndex, FloatCurveKey fallback)
        => keyIndex >= 0 && keyIndex < curve.Keys.Count ? curve.Keys[keyIndex] : fallback;

    private static ColorGradient CloneGradient(ColorGradient gradient)
    {
        var clone = new ColorGradient();
        for (int keyIndex = 0; keyIndex < gradient.ColorKeys.Count; keyIndex++)
        {
            clone.AddColorKey(gradient.ColorKeys[keyIndex]);
        }

        for (int keyIndex = 0; keyIndex < gradient.AlphaKeys.Count; keyIndex++)
        {
            clone.AddAlphaKey(gradient.AlphaKeys[keyIndex]);
        }

        return clone;
    }

    private static ColorGradient AddGradientColorKey(ColorGradient gradient)
    {
        var result = CloneGradient(gradient);
        // The added key copies the last one, its intensity included (ADR-0397).
        ColorGradientKey last = gradient.ColorKeys.Count == 0 ? new ColorGradientKey(1.0f, Color.White) : gradient.ColorKeys[gradient.ColorKeys.Count - 1];
        result.AddColorKey(1.0f, last.Color, last.Intensity);
        return result;
    }

    private static ColorGradient AddGradientAlphaKey(ColorGradient gradient)
    {
        var result = CloneGradient(gradient);
        float alpha = gradient.AlphaKeys.Count == 0 ? 1.0f : gradient.AlphaKeys[gradient.AlphaKeys.Count - 1].Alpha;
        result.AddAlphaKey(1.0f, alpha);
        return result;
    }

    private static ColorGradient ReplaceGradientColorKey(ColorGradient gradient, int keyIndex, float time, Color color, float intensity)
    {
        var result = new ColorGradient();
        for (int index = 0; index < gradient.ColorKeys.Count; index++)
        {
            ColorGradientKey key = gradient.ColorKeys[index];
            result.AddColorKey(index == keyIndex ? new ColorGradientKey(time, color, intensity) : key);
        }

        for (int index = 0; index < gradient.AlphaKeys.Count; index++)
        {
            result.AddAlphaKey(gradient.AlphaKeys[index]);
        }

        return result;
    }

    private static ColorGradient ReplaceGradientAlphaKey(ColorGradient gradient, int keyIndex, float time, float alpha)
    {
        var result = new ColorGradient();
        for (int index = 0; index < gradient.ColorKeys.Count; index++)
        {
            result.AddColorKey(gradient.ColorKeys[index]);
        }

        for (int index = 0; index < gradient.AlphaKeys.Count; index++)
        {
            AlphaGradientKey key = gradient.AlphaKeys[index];
            result.AddAlphaKey(index == keyIndex ? new AlphaGradientKey(time, alpha) : key);
        }

        return result;
    }

    private static ColorGradient RemoveGradientColorKey(ColorGradient gradient, int keyIndex)
    {
        var result = new ColorGradient();
        for (int index = 0; index < gradient.ColorKeys.Count; index++)
        {
            if (index != keyIndex)
            {
                result.AddColorKey(gradient.ColorKeys[index]);
            }
        }

        for (int index = 0; index < gradient.AlphaKeys.Count; index++)
        {
            result.AddAlphaKey(gradient.AlphaKeys[index]);
        }

        return result;
    }

    private static ColorGradient RemoveGradientAlphaKey(ColorGradient gradient, int keyIndex)
    {
        var result = new ColorGradient();
        for (int index = 0; index < gradient.ColorKeys.Count; index++)
        {
            result.AddColorKey(gradient.ColorKeys[index]);
        }

        for (int index = 0; index < gradient.AlphaKeys.Count; index++)
        {
            if (index != keyIndex)
            {
                result.AddAlphaKey(gradient.AlphaKeys[index]);
            }
        }

        return result;
    }

    private static ColorGradientKey GetColorKeyOrFallback(ColorGradient gradient, int keyIndex, ColorGradientKey fallback)
        => keyIndex >= 0 && keyIndex < gradient.ColorKeys.Count ? gradient.ColorKeys[keyIndex] : fallback;

    private static AlphaGradientKey GetAlphaKeyOrFallback(ColorGradient gradient, int keyIndex, AlphaGradientKey fallback)
        => keyIndex >= 0 && keyIndex < gradient.AlphaKeys.Count ? gradient.AlphaKeys[keyIndex] : fallback;
}
