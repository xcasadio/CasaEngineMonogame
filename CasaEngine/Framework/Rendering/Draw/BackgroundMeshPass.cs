using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Rendering.Shaders;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering.Draw;

internal sealed class BackgroundMeshPass : IDisposable
{
    private static readonly VertexPositionColor[] ResetTriangle =
    [
        new(new Vector3(-1, -1, 1), Color.White),
        new(new Vector3(3, -1, 1), Color.White),
        new(new Vector3(-1, 3, 1), Color.White),
    ];

    private static readonly Comparison<Entry> DrawOrder = CompareEntries;
    private readonly List<Entry> _entries = new();
    private readonly List<RenderItem> _staticItems = new();
    private readonly List<SkinnedMeshRendererComponent.BackgroundMesh> _skinnedItems = new();
    private readonly List<(SkinnedMeshRendererComponent Source, SkinnedMeshRendererComponent.SkinnedMeshInfo Info)> _skinnedSubmissions = new();
    private readonly Dictionary<int, RenderTargetBinding[]> _targetBindings = new();
    private readonly BlendState _noColor = new()
    {
        ColorWriteChannels = ColorWriteChannels.None,
        ColorWriteChannels1 = ColorWriteChannels.None,
        ColorWriteChannels2 = ColorWriteChannels.None,
        ColorWriteChannels3 = ColorWriteChannels.None,
    };
    private readonly DepthStencilState _resetDepth = new() { DepthBufferFunction = CompareFunction.Always };
    private readonly RasterizerState _resetRasterizer = new() { CullMode = CullMode.None, ScissorTestEnable = true };
    private readonly Dictionary<RasterizerState, RasterizerState> _scissorStates = new(ReferenceEqualityComparer.Instance);
    private readonly Effect _resetEffect;
    private bool _useScissor;

    internal BackgroundMeshPass(Effect resetEffect)
    {
        _resetEffect = resetEffect.Clone();
        _resetEffect.Parameters[ShaderParameterNames.WorldViewProj].SetValue(Matrix.Identity);
        _resetEffect.Parameters[ShaderParameterNames.ColorMultiplier].SetValue(Vector4.One);
        _resetEffect.Parameters[ShaderParameterNames.ColorPipelineIsLinear].SetValue(0f);
    }

    internal void ValidateSurface(GraphicsDevice device, bool clearDepth)
    {
        if (!clearDepth)
        {
            throw new InvalidOperationException("The background mesh layer requires a view that clears its depth buffer.");
        }

        DepthFormat format;
        int targetCount = device.RenderTargetCount;
        if (targetCount == 0)
        {
            format = device.PresentationParameters.DepthStencilFormat;
        }
        else
        {
            if (!_targetBindings.TryGetValue(targetCount, out var targets))
            {
                targets = new RenderTargetBinding[targetCount];
                _targetBindings.Add(targetCount, targets);
            }
            device.GetRenderTargets(targets);
            format = targets[0].RenderTarget switch
            {
                RenderTarget2D target => target.DepthStencilFormat,
                RenderTargetCube target => target.DepthStencilFormat,
                _ => DepthFormat.None,
            };
            Array.Clear(targets);
        }

        if (format == DepthFormat.None)
        {
            throw new InvalidOperationException("The background mesh layer requires an active depth attachment.");
        }
    }

    internal void AddStatic(StaticMeshRendererComponent renderer, in RenderItem item, in RenderFrame frame)
    {
        bool blended = item.Queue >= RenderQueue.Transparent;
        float depth = blended ? ViewTransparentQueue.GetViewDepth(item.Mesh.GetDrawCenter(item.SubMesh), item.World, frame.View) : 0f;
        Add(new Entry(renderer, null, _staticItems.Count,
            new DrawKey(item.BackgroundPriority, blended, depth, item.SubmissionOrder, item.SubmissionIndex)));
        _staticItems.Add(item);
    }

    internal void AddSkinned(SkinnedMeshRendererComponent renderer, in SkinnedMeshRendererComponent.BackgroundMesh item)
    {
        Add(new Entry(null, renderer, _skinnedItems.Count,
            new DrawKey(item.Info.BackgroundPriority, item.Blended, item.Depth, item.Info.SubmissionOrder, item.PrimitiveIndex)));
        _skinnedItems.Add(item);
    }

    internal void RetainSkinnedSubmissions(SkinnedMeshRendererComponent source, List<SkinnedMeshRendererComponent.SkinnedMeshInfo> submissions)
    {
        // A submission may produce several primitives or none.
        foreach (var info in submissions)
        {
            _skinnedSubmissions.Add((source, info));
        }
    }

    private void Add(Entry entry)
    {
        if (!float.IsFinite(entry.Order.Depth))
        {
            throw new InvalidOperationException("A blended background mesh has a non-finite view-space depth.");
        }

        _entries.Add(entry);
    }

    internal void Draw(GraphicsDevice device, in RenderFrame frame, RenderStats stats)
    {
        if (_entries.Count == 0 || frame.DebugState is { HideSky: true })
        {
            return;
        }

        var viewport = device.Viewport;
        var scissor = device.ScissorRectangle;
        _useScissor = device.RasterizerState.ScissorTestEnable;
        var rectangle = _useScissor ? Rectangle.Intersect(viewport.Bounds, scissor) : viewport.Bounds;
        if (rectangle.Width <= 0 || rectangle.Height <= 0)
        {
            return;
        }

        var blend = device.BlendState;
        var blendFactor = device.BlendFactor;
        var depth = device.DepthStencilState;
        var rasterizer = device.RasterizerState;
        var sampler0 = device.SamplerStates[0];
        var sampler1 = device.SamplerStates[1];
        var sampler2 = device.SamplerStates[2];
        try
        {
            _entries.Sort(DrawOrder);
            // Direct and shared flushes can be called after other writers, outside the initial clear of RenderPipeline.
            ResetDepth(device, viewport, rectangle, stats);
            var meshScissor = _useScissor ? rectangle : scissor;
            device.ScissorRectangle = meshScissor;
            int priority = _entries[0].Order.Priority;
            object previousSource = null;
            try
            {
                for (int i = 0; i < _entries.Count; i++)
                {
                    var entry = _entries[i];
                    bool newGroup = entry.Order.Priority != priority;
                    if (newGroup)
                    {
                        ResetDepth(device, viewport, rectangle, stats);
                        device.ScissorRectangle = meshScissor;
                        priority = entry.Order.Priority;
                    }

                    object source = (object)entry.Static ?? entry.Skinned;
                    // The depth reset invalidates renderer state even when the next group uses the same source.
                    if (newGroup || !ReferenceEquals(previousSource, source))
                    {
                        (previousSource as SkinnedMeshRendererComponent)?.ResetCoverageAndTint();
                        if (entry.Static is not null)
                        {
                            entry.Static.ResetTransparentState();
                        }
                        else
                        {
                            entry.Skinned.ResetTransparentState();
                        }
                        previousSource = source;
                    }

                    if (entry.Static is not null)
                    {
                        var item = _staticItems[entry.Index];
                        entry.Static.DrawBackground(in item, this, in frame, stats);
                    }
                    else
                    {
                        var item = _skinnedItems[entry.Index];
                        entry.Skinned.DrawBackground(in item, this, in frame, stats);
                    }
                }
            }
            finally
            {
                try
                {
                    (previousSource as SkinnedMeshRendererComponent)?.ResetCoverageAndTint();
                }
                finally
                {
                    ResetDepth(device, viewport, rectangle, stats);
                }
            }
        }
        finally
        {
            device.Viewport = viewport;
            device.ScissorRectangle = scissor;
            device.BlendState = blend;
            device.BlendFactor = blendFactor;
            device.DepthStencilState = depth;
            device.RasterizerState = rasterizer;
            device.SamplerStates[0] = sampler0;
            device.SamplerStates[1] = sampler1;
            device.SamplerStates[2] = sampler2;
        }
    }

    internal void Clear()
    {
        _entries.Clear();
        _staticItems.Clear();
        _skinnedItems.Clear();
        foreach (var submission in _skinnedSubmissions)
        {
            submission.Source.RecycleSubmission(submission.Info);
        }
        _skinnedSubmissions.Clear();
    }

    internal RasterizerState GetRasterizer(RasterizerState state)
    {
        if (!_useScissor || state.ScissorTestEnable)
        {
            return state;
        }

        if (!_scissorStates.TryGetValue(state, out var clipped))
        {
            clipped = new RasterizerState
            {
                CullMode = state.CullMode,
                FillMode = state.FillMode,
                DepthBias = state.DepthBias,
                SlopeScaleDepthBias = state.SlopeScaleDepthBias,
                MultiSampleAntiAlias = state.MultiSampleAntiAlias,
                DepthClipEnable = state.DepthClipEnable,
                ScissorTestEnable = true,
            };
            _scissorStates.Add(state, clipped);
        }

        return clipped;
    }

    private void ResetDepth(GraphicsDevice device, Viewport viewport, Rectangle rectangle, RenderStats stats)
    {
        var resetViewport = viewport;
        resetViewport.MinDepth = 0f;
        resetViewport.MaxDepth = 1f;
        device.Viewport = resetViewport;
        device.ScissorRectangle = rectangle;
        _resetEffect.CurrentTechnique.Passes[0].Apply();
        device.BlendState = _noColor;
        device.DepthStencilState = _resetDepth;
        device.RasterizerState = _resetRasterizer;
        device.DrawUserPrimitives(PrimitiveType.TriangleList, ResetTriangle, 0, 1);
        device.Viewport = viewport;
        stats.DrawCalls++;
    }

    public void Dispose()
    {
        _resetEffect.Dispose();
        _noColor.Dispose();
        _resetDepth.Dispose();
        _resetRasterizer.Dispose();
        foreach (var state in _scissorStates.Values)
        {
            state.Dispose();
        }
    }

    private readonly record struct Entry(
        StaticMeshRendererComponent Static, SkinnedMeshRendererComponent Skinned, int Index, DrawKey Order);

    internal readonly record struct DrawKey(int Priority, bool Blended, float Depth, long SubmissionOrder, int PrimitiveIndex)
    {
        internal int CompareTo(DrawKey other)
        {
            int group = Priority.CompareTo(other.Priority);
            return group != 0 ? group : ViewTransparentQueue.CompareOrder(Blended, Depth, SubmissionOrder, PrimitiveIndex, 0,
                other.Blended, other.Depth, other.SubmissionOrder, other.PrimitiveIndex, 0);
        }
    }

    private static int CompareEntries(Entry left, Entry right) => left.Order.CompareTo(right.Order);
}
