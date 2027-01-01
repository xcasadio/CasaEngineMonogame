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
        => Draw(device, in frame, stats, null, 0, 0, null);

    /// <summary>
    /// Draws the meshes, merged in one order with the entries of <paramref name="sprites"/> from <paramref name="spriteStart"/> to
    /// <paramref name="spriteEnd"/>, excluded (ADR-0571), and with the effects of <paramref name="particles"/> (ADR-0590), both
    /// sorted by it. A mesh of the overlay queue comes after every sprite and effect. The effects that come after all the meshes
    /// and sprites are left to the flush of <paramref name="particles"/>, after the last sprite of the view: a film covers what is
    /// drawn before it.
    /// </summary>
    internal void Draw(
        GraphicsDevice device, in RenderFrame frame, RenderStats stats, SpriteRendererComponent sprites, int spriteStart, int spriteEnd,
        ParticleRendererComponent particles)
    {
        if (frame.DebugState is { HideTransparent: true })
        {
            Clear();
        }

        AddEffects(particles, in frame, stats);
        if (_entries.Count == 0)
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
            int count = GetSharedCount(sprites, spriteStart, spriteEnd);
            for (int i = 0; i < count; i++)
            {
                var entry = _entries[i];
                int runStart = sprite;
                while (sprite < spriteEnd && IsSpriteBefore(sprites, sprite, in entry))
                {
                    sprite++;
                }

                // The sprites leave their effect and their buffers bound: the next mesh binds its own again.
                if (sprite > runStart && sprites.FlushRun(in frame, runStart, sprite))
                {
                    previousSource = null;
                }

                if (entry.Effects is not null)
                {
                    // The effects that follow each other are drawn together: those of the same state take one call.
                    while (i + 1 < count && _entries[i + 1].Effects is not null
                        && (sprite == spriteEnd || !IsSpriteBefore(sprites, sprite, _entries[i + 1])))
                    {
                        i++;
                    }

                    entry.Effects.DrawGroups(in frame, stats, _entries[i].Index + 1);
                    previousSource = null;
                    continue;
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

    private void AddEffects(ParticleRendererComponent particles, in RenderFrame frame, RenderStats stats)
    {
        int count = particles?.PrepareGroups(in frame, stats) ?? 0;
        for (int i = 0; i < count; i++)
        {
            ref readonly var effect = ref particles.GetGroup(i);
            _entries.Add(new Entry(null, null, i, effect.ViewDepth, false, i, 0, 0, particles, effect.DrawOrder));
        }
    }

    private static bool IsSpriteBefore(SpriteRendererComponent sprites, int sprite, in Entry entry)
        => entry.Overlay || sprites.IsDrawnBefore(sprite, entry.DrawOrder, entry.Depth, firstWhenEqual: entry.Effects is not null);

    // The entries up to the last mesh, and the effects drawn before the last sprite of the run.
    private int GetSharedCount(SpriteRendererComponent sprites, int spriteStart, int spriteEnd)
    {
        int lastSprite = sprites?.GetLastInPass(spriteStart, spriteEnd) ?? -1;
        int count = _entries.Count;
        while (count > 0 && _entries[count - 1].Effects is not null
            && (lastSprite < 0 || IsSpriteBefore(sprites, lastSprite, _entries[count - 1])))
        {
            count--;
        }

        return count;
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
        int SourceOrder,
        ParticleRendererComponent Effects = null,
        int DrawOrder = 0);

    // A mesh has the draw order 0. At the same depth it comes before an effect.
    private static int CompareEntries(Entry left, Entry right)
    {
        if (left.Effects is null && right.Effects is null)
        {
            return CompareOrder(
                left.Overlay, left.Depth, left.SubmissionOrder, left.ItemOrder, left.SourceOrder,
                right.Overlay, right.Depth, right.SubmissionOrder, right.ItemOrder, right.SourceOrder);
        }

        int order = left.Overlay.CompareTo(right.Overlay);
        if (order == 0)
        {
            order = left.DrawOrder.CompareTo(right.DrawOrder);
        }

        if (order == 0)
        {
            order = left.Depth.CompareTo(right.Depth);
        }

        if (order == 0)
        {
            order = (left.Effects is not null).CompareTo(right.Effects is not null);
        }

        return order != 0 ? order : left.Index.CompareTo(right.Index);
    }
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
