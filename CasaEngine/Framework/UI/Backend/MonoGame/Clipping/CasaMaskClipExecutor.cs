using System;
using System.Collections.Generic;
using MGUI.Shared.Rendering;
using MGUI.Shared.Rendering.Clipping;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.UI.Backend.MonoGame.Clipping;

internal sealed class CasaMaskClipExecutor
{
    private readonly CasaDrawTransaction _owner;
    private readonly Stack<MaskScope> _freeScopes = new();

    public CasaMaskClipExecutor(CasaDrawTransaction owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        _owner = owner;
    }

    public int TemporaryRenderTargetRentCount { get; private set; }
    public int TemporaryRenderTargetReuseCount { get; private set; }

    /// <summary>Puts the executor in the state its constructor gives it. The render target that a mask clip left open rented is not returned
    /// to the pool, as when the transaction that pushed that clip is dropped: only its <c>MaskScope</c> holds it.</summary>
    public void Rearm()
    {
        TemporaryRenderTargetRentCount = 0;
        TemporaryRenderTargetReuseCount = 0;
    }

    public ClipHandle Push(ClipResolveResult resolution)
    {
        ClipGeometry geometry = resolution.Effective.Shape.Geometry ?? throw new InvalidOperationException(
            $"Clip '{resolution.Effective.DebugName ?? resolution.Effective.Kind.ToString()}' requires clip geometry for mask rendering.");
        Rectangle bounds = resolution.Effective.Shape.Bounds;
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return _owner.ClipSlots.Push(ClipSlotState.None(resolution));
        }

        CasaRenderTargetLease renderTargetLease = _owner.Renderer.RenderTargetPool.Rent(_owner.GraphicsDevice, bounds.Width, bounds.Height, false);
        RenderTarget2D maskTarget = renderTargetLease.Target;
        TemporaryRenderTargetRentCount++;
        if (renderTargetLease.WasReused)
        {
            TemporaryRenderTargetReuseCount++;
        }

        MaskScope scope = _freeScopes.Count > 0 ? _freeScopes.Pop() : new MaskScope(this);
        scope.Target = maskTarget;
        scope.Bounds = bounds;
        scope.DepthStencilDisable = _owner.SetDrawSettingsTemporary(_owner.DeriveSettings(_owner.CurrentSettings.BlendType, DepthStencilType.None));
        scope.RenderTarget = _owner.SetRenderTargetTemporary(maskTarget, Color.Transparent);
        scope.ClipDisable = _owner.PushRectangleClip(null, false);
        scope.Transform = _owner.SetTransformTemporary(_owner.CurrentSettings.Transform * Matrix.CreateTranslation(-bounds.Left, -bounds.Top, 0));

        using (_owner.SetDrawSettingsTemporary(_owner.DeriveSettings(BlendType.Opaque, DepthStencilType.None)))
        {
            for (int i = 0; i + 2 < geometry.Indices.Count; i += 3)
            {
                Vector2 v0 = geometry.Vertices[geometry.Indices[i]];
                Vector2 v1 = geometry.Vertices[geometry.Indices[i + 1]];
                Vector2 v2 = geometry.Vertices[geometry.Indices[i + 2]];
                _owner.FillTriangle(Vector2.Zero, v0, Color.Black, v1, Color.Black, v2, Color.Black);
            }
        }

        scope.MaskedContent = _owner.SetDrawSettingsTemporary(_owner.DeriveSettings(BlendType.DestinationAlphaMask, DepthStencilType.None));

        return _owner.ClipSlots.Push(ClipSlotState.WithCallback(ClipStrategy.Mask, resolution, scope.Restore));
    }

    /// <summary>What a mask clip in force restores, reused from one clip to the next: its delegate is created once, so a push creates no closure.</summary>
    private sealed class MaskScope
    {
        private readonly CasaMaskClipExecutor _executor;

        public MaskScope(CasaMaskClipExecutor executor)
        {
            _executor = executor;
            Restore = End;
        }

        public Action Restore { get; }
        public RenderTarget2D Target;
        public Rectangle Bounds;
        public DrawStateHandle DepthStencilDisable;
        public DrawStateHandle RenderTarget;
        public ClipHandle ClipDisable;
        public DrawStateHandle Transform;
        public DrawStateHandle MaskedContent;

        private void End()
        {
            MaskedContent.Dispose();
            Transform.Dispose();
            RenderTarget.Dispose();
            ClipDisable.Dispose();
            DepthStencilDisable.Dispose();

            CasaDrawTransaction owner = _executor._owner;
            owner.DrawTextureTo(Target, null, Bounds);
            owner.Renderer.RenderTargetPool.Return(Target);
            Target = null;
            _executor._freeScopes.Push(this);
        }
    }
}
