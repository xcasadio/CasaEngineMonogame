using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// What a script that throws in its draw may leave behind, taken before the draw and put back after the failure (ADR-0516):
/// the render targets, viewport, scissor rectangle, blend, depth-stencil, rasterizer and sampler states of the device, and
/// the sprite batch of the game, ended when the script left it begun. Allocates when created, not when captured.
/// <para/>
/// Not put back: what a sprite batch of the script's own holds, textures, vertex and index buffers, effect parameters, what the
/// script already queued in a renderer, and the content of a discarding render target the script switched away from.
/// </summary>
internal sealed class ScriptDrawState
{
    private const int TargetSlots = 8;
    private const int SamplerSlots = 16;

    private readonly RenderTargetBinding[] _targets = new RenderTargetBinding[TargetSlots];
    private readonly SamplerState[] _samplers = new SamplerState[SamplerSlots];
    private SpriteBatch _spriteBatch;
    private int _targetCount;
    private Viewport _viewport;
    private Rectangle _scissorRectangle;
    private BlendState _blendState;
    private Color _blendFactor;
    private DepthStencilState _depthStencilState;
    private RasterizerState _rasterizerState;

    /// <param name="spriteBatch">The sprite batch of the game; null without a device, and then nothing is taken.</param>
    public void Capture(SpriteBatch spriteBatch)
    {
        _spriteBatch = spriteBatch;
        if (spriteBatch == null)
        {
            return;
        }

        var device = spriteBatch.GraphicsDevice;
        _targetCount = device.RenderTargetCount;
        if (_targetCount > 0)
        {
            device.GetRenderTargets(_targets);
        }

        _viewport = device.Viewport;
        _scissorRectangle = device.ScissorRectangle;
        _blendState = device.BlendState;
        _blendFactor = device.BlendFactor;
        _depthStencilState = device.DepthStencilState;
        _rasterizerState = device.RasterizerState;
        for (int i = 0; i < SamplerSlots; i++)
        {
            _samplers[i] = device.SamplerStates[i];
        }
    }

    public void Restore()
    {
        if (_spriteBatch == null)
        {
            return;
        }

        // First: ending a batch draws what it holds and sets states of its own. No call tells whether a batch is begun.
        try
        {
            _spriteBatch.End();
        }
        catch (InvalidOperationException)
        {
        }

        var device = _spriteBatch.GraphicsDevice;
        RestoreTargets(device);
        device.Viewport = _viewport;
        device.ScissorRectangle = _scissorRectangle;
        device.BlendState = _blendState;
        device.BlendFactor = _blendFactor;
        device.DepthStencilState = _depthStencilState;
        device.RasterizerState = _rasterizerState;
        for (int i = 0; i < SamplerSlots; i++)
        {
            device.SamplerStates[i] = _samplers[i];
        }
    }

    // Binding the back buffer again must not clear the views already drawn to it (ADR-0086).
    private void RestoreTargets(GraphicsDevice device)
    {
        var presentationParameters = device.PresentationParameters;
        var previousUsage = presentationParameters.RenderTargetUsage;
        presentationParameters.RenderTargetUsage = RenderTargetUsage.PreserveContents;
        try
        {
            if (_targetCount == 0)
            {
                device.SetRenderTarget(null);
            }
            else
            {
                var targets = new RenderTargetBinding[_targetCount];
                Array.Copy(_targets, targets, _targetCount);
                device.SetRenderTargets(targets);
            }
        }
        finally
        {
            presentationParameters.RenderTargetUsage = previousUsage;
        }
    }
}
