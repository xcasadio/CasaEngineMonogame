using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering.Draw;

/// <summary>
/// The rasterizer states of the materials that carry a depth bias (ADR-0329, D13). A state copies its source state (a preset
/// of <see cref="MaterialBase.RasterizerStateNames"/> or any other state) and adds the bias. States are created once per
/// (source, bias, slope scale) triple and shared, so that equal materials keep one reference for the reference comparison of
/// <see cref="RenderStateCache"/>. The cache lives for the process: MonoGame binds a custom state to the first graphics device
/// that uses it, like the other custom states of the engine. The size of one unit of <see cref="RasterizerState.DepthBias"/>
/// depends on the backend and the depth format (ADR-0329, D28).
/// </summary>
public static class DepthBiasRasterizerStateCache
{
    private static readonly object Lock = new();
    private static readonly Dictionary<Key, RasterizerState> States = new();

    /// <summary>Number of biased states created so far. For tests.</summary>
    internal static int Count
    {
        get
        {
            lock (Lock)
            {
                return States.Count;
            }
        }
    }

    /// <summary>
    /// The state of <paramref name="source"/> with the bias added; <paramref name="source"/> itself when both terms are 0.
    /// Null <paramref name="source"/> reads as <see cref="RasterizerState.CullCounterClockwise"/>, the renderer default.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A term is not a finite number.</exception>
    public static RasterizerState Get(RasterizerState source, float depthBias, float slopeScaleDepthBias)
    {
        if (!float.IsFinite(depthBias))
        {
            throw new ArgumentOutOfRangeException(nameof(depthBias), depthBias, "A depth bias must be a finite number.");
        }

        if (!float.IsFinite(slopeScaleDepthBias))
        {
            throw new ArgumentOutOfRangeException(nameof(slopeScaleDepthBias), slopeScaleDepthBias, "A slope scale depth bias must be a finite number.");
        }

        source ??= RasterizerState.CullCounterClockwise;
        if (depthBias == 0f && slopeScaleDepthBias == 0f)
        {
            return source;
        }

        var key = new Key(source, depthBias, slopeScaleDepthBias);
        lock (Lock)
        {
            if (!States.TryGetValue(key, out var state))
            {
                state = new RasterizerState
                {
                    Name = (source.Name ?? "RasterizerState") + ".DepthBias",
                    CullMode = source.CullMode,
                    FillMode = source.FillMode,
                    MultiSampleAntiAlias = source.MultiSampleAntiAlias,
                    ScissorTestEnable = source.ScissorTestEnable,
                    DepthClipEnable = source.DepthClipEnable,
                    DepthBias = source.DepthBias + depthBias,
                    SlopeScaleDepthBias = source.SlopeScaleDepthBias + slopeScaleDepthBias,
                };
                States.Add(key, state);
            }

            return state;
        }
    }

    private readonly struct Key : IEquatable<Key>
    {
        private readonly RasterizerState _source;
        private readonly float _depthBias;
        private readonly float _slopeScaleDepthBias;

        public Key(RasterizerState source, float depthBias, float slopeScaleDepthBias)
        {
            _source = source;
            _depthBias = depthBias;
            _slopeScaleDepthBias = slopeScaleDepthBias;
        }

        public bool Equals(Key other)
            => ReferenceEquals(_source, other._source)
                && _depthBias.Equals(other._depthBias)
                && _slopeScaleDepthBias.Equals(other._slopeScaleDepthBias);

        public override bool Equals(object obj) => obj is Key other && Equals(other);

        public override int GetHashCode()
            => HashCode.Combine(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(_source), _depthBias, _slopeScaleDepthBias);
    }
}
