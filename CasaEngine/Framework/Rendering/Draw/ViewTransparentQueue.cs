using System.Runtime.CompilerServices;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Materials.Runtime;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering.Draw;

internal sealed class ViewTransparentQueue
{
    private static readonly Comparison<Entry> EntryComparison = CompareEntries;
    private readonly List<Entry> _entries = new();
    private readonly List<RenderItem> _staticItems = new();
    private readonly List<SkinnedMeshRendererComponent.TransparentMesh> _skinnedItems = new();
    private readonly List<SkinnedMeshRendererComponent> _skinnedSources = new();
    private readonly List<(SkinnedMeshRendererComponent Source, SkinnedMeshRendererComponent.SkinnedMeshInfo Info)> _skinnedSubmissions = new();
    private int _nextSource;

    // The meshes already warned about, shared by the views: a mesh that stays wrong is named once, not each frame.
    private static readonly ConditionalWeakTable<object, object> WarnedMeshes = new();

    internal bool RetainSkinnedShadowCasters { get; set; }

    internal int RegisterStaticSource() => _nextSource++;

    internal int RegisterSkinnedSource(SkinnedMeshRendererComponent source)
    {
        _skinnedSources.Add(source);
        return _nextSource++;
    }

    internal void RetainSkinnedSubmissions(SkinnedMeshRendererComponent source, List<SkinnedMeshRendererComponent.SkinnedMeshInfo> submissions)
    {
        // Transparent primitives share submission state, and later passes may still need the same shadow casters.
        foreach (var info in submissions)
        {
            _skinnedSubmissions.Add((source, info));
        }
    }

    internal void AddStatic(
        StaticMeshRendererComponent source, in RenderItem item, float depth, bool overlay, long submissionOrder, int itemOrder, int sourceOrder)
    {
        if (!float.IsFinite(depth))
        {
            WarnSkipped(item.Mesh, item.Mesh?.Name, item.Material);
            return;
        }

        _entries.Add(new Entry(source, null, _staticItems.Count, depth, overlay, submissionOrder, itemOrder, sourceOrder));
        _staticItems.Add(item);
    }

    internal void AddSkinned(
        SkinnedMeshRendererComponent source, in SkinnedMeshRendererComponent.TransparentMesh item,
        float depth, bool overlay, long submissionOrder, int itemOrder, int sourceOrder)
    {
        if (!float.IsFinite(depth))
        {
            WarnSkipped(item.Mesh, item.Mesh?.NodeRefContainingAnimatedTransform?.Name,
                (MaterialBase)item.Info?.PbrMaterial ?? item.Info?.Material);
            return;
        }

        _entries.Add(new Entry(null, source, _skinnedItems.Count, depth, overlay, submissionOrder, itemOrder, sourceOrder));
        _skinnedItems.Add(item);
    }

    // A position that is not a number would break the sort of the view: the mesh is left out and the others are drawn.
    private static void WarnSkipped(object mesh, string meshName, MaterialBase material)
    {
        if (WarnedMeshes.TryAdd(mesh ?? WarnedMeshes, WarnedMeshes))
        {
            Logs.WriteWarning($"The transparent mesh '{meshName}' with material '{material?.Name}' has a position that is not finite; it is not drawn.");
        }
    }

    internal int Count => _entries.Count;

    internal void Draw(GraphicsDevice device, in RenderFrame frame, RenderStats stats)
        => Draw(device, in frame, stats, null, 0, 0);

    /// <summary>
    /// Draws the meshes, merged with the entries of <paramref name="sprites"/> from <paramref name="spriteStart"/> to
    /// <paramref name="spriteEnd"/>, excluded, in one order (ADR-0571): both are sorted by it. A mesh of the overlay queue comes
    /// after every sprite.
    /// </summary>
    internal void Draw(
        GraphicsDevice device, in RenderFrame frame, RenderStats stats, SpriteRendererComponent sprites, int spriteStart, int spriteEnd)
    {
        if (_entries.Count == 0 || frame.DebugState is { HideTransparent: true })
        {
            Clear();
            sprites?.FlushRun(in frame, spriteStart, spriteEnd);
            return;
        }

        BlendState savedBlend = device.BlendState;
        DepthStencilState savedDepth = device.DepthStencilState;
        RasterizerState savedRasterizer = device.RasterizerState;
        SamplerState savedSampler0 = device.SamplerStates[0];
        SamplerState savedSampler1 = device.SamplerStates[1];
        try
        {
            _entries.Sort(EntryComparison);
            object previousSource = null;
            int sprite = spriteStart;
            for (int i = 0; i < _entries.Count; i++)
            {
                var entry = _entries[i];
                int runStart = sprite;
                while (sprite < spriteEnd && (entry.Overlay || sprites.IsDrawnBeforeMesh(sprite, entry.Depth)))
                {
                    sprite++;
                }

                // The sprites leave their effect and their buffers bound: the next mesh binds its own again.
                if (sprite > runStart && sprites.FlushRun(in frame, runStart, sprite))
                {
                    previousSource = null;
                }

                object source = (object)entry.StaticSource ?? entry.SkinnedSource;
                if (!ReferenceEquals(previousSource, source))
                {
                    if (entry.StaticSource is not null)
                    {
                        entry.StaticSource.ResetTransparentState();
                    }
                    else
                    {
                        entry.SkinnedSource.ResetTransparentState();
                    }

                    previousSource = source;
                }

                if (entry.StaticSource is not null)
                {
                    var item = _staticItems[entry.Index];
                    entry.StaticSource.DrawTransparent(in item, in frame, stats);
                }
                else
                {
                    var item = _skinnedItems[entry.Index];
                    entry.SkinnedSource.DrawTransparent(in item, in frame, stats);
                }
            }

            sprites?.FlushRun(in frame, sprite, spriteEnd);
        }
        finally
        {
            device.BlendState = savedBlend;
            device.DepthStencilState = savedDepth;
            device.RasterizerState = savedRasterizer;
            device.SamplerStates[0] = savedSampler0;
            device.SamplerStates[1] = savedSampler1;
            Clear();
        }
    }

    internal void Clear()
    {
        for (int i = 0; i < _skinnedSources.Count; i++)
        {
            _skinnedSources[i].ClearTransparentMeshes();
        }

        _skinnedSources.Clear();
        _entries.Clear();
        _staticItems.Clear();
        _skinnedItems.Clear();
        foreach (var submission in _skinnedSubmissions)
        {
            submission.Source.RecycleSubmission(submission.Info);
        }
        _skinnedSubmissions.Clear();
        _nextSource = 0;
        RetainSkinnedShadowCasters = false;
    }

    internal static float GetViewDepth(Vector3 center, Matrix world, Matrix view)
        => Vector3.Transform(center, world * view).Z;

    internal static int CompareOrder(
        bool leftOverlay, float leftDepth, long leftSubmission, int leftItem, int leftSource,
        bool rightOverlay, float rightDepth, long rightSubmission, int rightItem, int rightSource)
    {
        int layer = leftOverlay.CompareTo(rightOverlay);
        if (layer != 0)
        {
            return layer;
        }

        int depth = leftDepth.CompareTo(rightDepth);
        if (depth != 0)
        {
            return depth;
        }

        int submission = leftSubmission.CompareTo(rightSubmission);
        if (submission != 0)
        {
            return submission;
        }

        int item = leftItem.CompareTo(rightItem);
        return item != 0 ? item : leftSource.CompareTo(rightSource);
    }

    private readonly record struct Entry(
        StaticMeshRendererComponent StaticSource,
        SkinnedMeshRendererComponent SkinnedSource,
        int Index,
        float Depth,
        bool Overlay,
        long SubmissionOrder,
        int ItemOrder,
        int SourceOrder);

    private static int CompareEntries(Entry left, Entry right)
        => CompareOrder(
            left.Overlay, left.Depth, left.SubmissionOrder, left.ItemOrder, left.SourceOrder,
            right.Overlay, right.Depth, right.SubmissionOrder, right.ItemOrder, right.SourceOrder);
}

internal sealed class RenderSubmissionOrder
{
    private long _next;

    internal long Next() => ++_next;

    internal static RenderSubmissionOrder ForGame(Game game)
    {
        var order = (RenderSubmissionOrder)game.Services.GetService(typeof(RenderSubmissionOrder));
        if (order is null)
        {
            order = new RenderSubmissionOrder();
            game.Services.AddService(typeof(RenderSubmissionOrder), order);
        }
        return order;
    }
}
