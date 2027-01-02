using CasaEngine.Core.Logging;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering.Shaders;

/// <summary>
/// Wraps a MonoGame <see cref="Effect"/> and caches <see cref="EffectParameter"/> lookups
/// so each parameter is resolved only once, then accessed via the cached reference.
/// </summary>
public class ShaderWrapper
{
    private Effect _effect;

    // The effect of the constructor belongs to whoever loaded it (a content manager, an asset handle). Only an effect
    // received through ReplaceEffect is this wrapper's to dispose.
    private bool _ownsEffect;
    private readonly Dictionary<string, EffectParameter> _paramCache = new();
    private HashSet<string> _refused;

    public Effect Effect => _effect;

    public ShaderWrapper(Effect effect)
    {
        _effect = effect ?? throw new ArgumentNullException(nameof(effect));
    }

    /// <summary>Takes up a new shared instance held through an asset handle: neither it nor the previous one is disposed here.</summary>
    internal void ReplaceSharedEffect(Effect effect)
    {
        ReplaceEffect(effect, disposePreviousEffect: false);
        _ownsEffect = false;
    }

    public void ReplaceEffect(Effect effect, bool disposePreviousEffect = true)
    {
        ArgumentNullException.ThrowIfNull(effect);

        if (ReferenceEquals(_effect, effect))
        {
            _paramCache.Clear(); _refused = null;
            return;
        }

        string? currentTechniqueName = _effect.CurrentTechnique?.Name;
        Effect previousEffect = _effect;

        bool ownedPreviousEffect = _ownsEffect;
        _effect = effect;
        _ownsEffect = true;
        _paramCache.Clear(); _refused = null;

        if (!string.IsNullOrWhiteSpace(currentTechniqueName))
        {
            var replacementTechnique = _effect.Techniques[currentTechniqueName];
            if (replacementTechnique != null)
            {
                _effect.CurrentTechnique = replacementTechnique;
            }
        }

        if (disposePreviousEffect && ownedPreviousEffect)
        {
            previousEffect.Dispose();
        }
    }

    /// <summary>Returns the cached <see cref="EffectParameter"/> or null if not found.</summary>
    public EffectParameter GetParameter(string name)
    {
        if (!_paramCache.TryGetValue(name, out var param))
        {
            param = _effect.Parameters[name]; // null if absent — that's fine
            _paramCache[name] = param;
        }
        return param;
    }

    public bool HasParameter(string name) => GetParameter(name) != null;

    public bool HasTechnique(string techniqueName) => _effect.Techniques[techniqueName] != null;

    private EffectParameter Taking(string name, Func<EffectParameter, bool> takes)
    {
        var parameter = GetParameter(name);
        if (parameter is null || takes(parameter))
        {
            return parameter;
        }

        Refuse(name);
        return null;
    }

    private EffectParameter TakingVector(string name, int columns)
    {
        var parameter = GetParameter(name);
        if (parameter is null || EffectParameterShape.TakesVector(parameter, columns))
        {
            return parameter;
        }

        Refuse(name);
        return null;
    }

    private EffectParameter TakingArray(string name, EffectParameterClass elementClass, int columns, int length)
    {
        var parameter = GetParameter(name);
        if (parameter is null || EffectParameterShape.TakesArray(parameter, elementClass, columns, length))
        {
            return parameter;
        }

        Refuse(name);
        return null;
    }

    private void Refuse(string name)
    {
        _refused ??= new HashSet<string>();
        if (_refused.Add(name))
        {
            Logs.WriteWarning($"Effect '{_effect.Name}': the type declared for '{name}' cannot take the value written to it; it is not written.");
        }
    }

    // --- Typed setters (no-op if the parameter doesn't exist, or is declared with a type that cannot take the value) ---

    public void SetParameter(string name, float value) => Taking(name, EffectParameterShape.TakesFloat)?.SetValue(value);
    public void SetParameter(string name, Vector2 value) => TakingVector(name, 2)?.SetValue(value);
    public void SetParameter(string name, Vector3 value) => TakingVector(name, 3)?.SetValue(value);
    public void SetParameter(string name, Vector4 value) => TakingVector(name, 4)?.SetValue(value);
    public void SetParameter(string name, Vector4[] value)
        => TakingArray(name, EffectParameterClass.Vector, 4, value?.Length ?? 0)?.SetValue(value);
    public void SetParameter(string name, Color value) => TakingVector(name, 4)?.SetValue(value.ToVector4());
    public void SetParameter(string name, Matrix value) => Taking(name, EffectParameterShape.TakesMatrix)?.SetValue(value);
    public void SetParameter(string name, Matrix[] value)
        => TakingArray(name, EffectParameterClass.Matrix, 3, value?.Length ?? 0)?.SetValue(value);
    public void SetParameter(string name, Texture2D value) => Taking(name, EffectParameterShape.TakesTexture)?.SetValue(value);
    public void SetParameter(string name, TextureCube value) => Taking(name, EffectParameterShape.TakesTexture)?.SetValue(value);
    public void SetParameter(string name, bool value) => Taking(name, EffectParameterShape.TakesBoolean)?.SetValue(value);

    public void SetTextureParameter(string name, Texture2D value, RenderStats stats = null)
    {
        var parameter = Taking(name, EffectParameterShape.TakesTexture);
        if (parameter is null)
        {
            return;
        }

        parameter.SetValue(value);

        if (stats is not null)
        {
            stats.TextureBinds++;
        }
    }

    public void SetTextureCubeParameter(string name, TextureCube value, RenderStats stats = null)
    {
        var parameter = Taking(name, EffectParameterShape.TakesTexture);
        if (parameter is null)
        {
            return;
        }

        parameter.SetValue(value);

        if (stats is not null)
        {
            stats.TextureBinds++;
        }
    }

    /// <summary>
    /// Selects a named technique. Falls back to the first technique with a warning if not found.
    /// </summary>
    public void SelectTechnique(string techniqueName)
    {
        var technique = _effect.Techniques[techniqueName];
        if (technique != null)
        {
            _effect.CurrentTechnique = technique;
        }
        else
        {
            Logs.WriteWarning($"[ShaderWrapper] Technique '{techniqueName}' not found in effect '{_effect.Name}'. Falling back to default technique.");
        }
    }

    /// <summary>Applies the current technique's pass at <paramref name="passIndex"/>.</summary>
    public void ApplyPass(int passIndex = 0)
    {
        _effect.CurrentTechnique.Passes[passIndex].Apply();
    }

    /// <summary>Number of passes in the current technique.</summary>
    public int PassCount => _effect.CurrentTechnique.Passes.Count;
}
