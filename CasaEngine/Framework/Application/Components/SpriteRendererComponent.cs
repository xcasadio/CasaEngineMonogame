using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

using CasaEngine.Core.Logging;
using CasaEngine.Framework.Common;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Engine.Geometry;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Captures;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.ParallaxLayers;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Rendering.Shaders;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Application.Components;

public class SpriteRendererComponent : DrawableGameComponent, IViewFlushableRenderer, IIsolatedSubmissions
{
    /// <summary>
    /// Which entries of the queue a flush draws (ADR-0333). <see cref="All"/> everywhere but in a view drawn in two resolutions,
    /// whose 2D pass draws the entries that write depth and whose native pass draws the others.
    /// </summary>
    internal enum EntryPass
    {
        /// <summary>Every entry; the queue is cleared after the flush. The only pass outside a view in two resolutions.</summary>
        All,

        /// <summary>The entries that write depth (neither translucent, ADR-0170, nor <c>IgnoresDepth</c>, ADR-0034); the queue is kept.</summary>
        DepthWriting,

        /// <summary>The translucent and <c>IgnoresDepth</c> entries; the queue is cleared after the flush.</summary>
        Blended,
    }

    /// <summary>Name of the technique of the sprite effects that writes the window depth of the kept texels (ADR-0333).</summary>
    internal const string DepthTechniqueName = "Depth";

    private struct SpriteDisplayData
    {
        public VertexPositionTexture TopLeft;
        public VertexPositionTexture TopRight;
        public VertexPositionTexture BottomLeft;
        public VertexPositionTexture BottomRight;
        public Color Color;
        public Texture2D Texture;
        public Matrix WorldMatrix;
        public Rectangle ScissorRectangle;
        public RenderSortKey2D SortKey;
        public bool HasSortKey;
        public SpriteBlendMode BlendMode;

        // Raw-alpha window of the texels this entry draws, (AlphaMin ; AlphaMax] (ADR-0051).
        public float AlphaMin;
        public float AlphaMax;

        // ADR-0034: a full-screen overlay (screen fade/tint) must cover every pixel
        // regardless of what has already been drawn at that pixel's depth. Default false so every
        // other caller of DrawSprite keeps testing/writing depth exactly as before this field existed.
        public bool IgnoresDepth;

        // ADR-0068: an entry of a free PSX quad (DrawPsxQuad). NoCull draws it without face culling (a mirrored quad winds the
        // other way); PsxQuad draws it with the PsxQuad effect instead of the sprite effect. Both are false for every sprite
        // entry, so a pooled entry never keeps them from a previous use.
        public bool NoCull;
        public bool PsxQuad;

        // ADR-0131: the data-chosen order of an entry without a sort key at equal z (the smaller is drawn first), given by the
        // call (0 when it carries none), and the rank of the entry in the queue of the frame. Both are assigned on every entry:
        // the pool hands entries back without resetting them.
        public int DrawOrder;
        public int Submission;

        // ADR-0170: an entry that blends over what lies behind it. It is drawn after every other entry of its sort key, by draw
        // order then the farthest in the view first (ADR-0571), testing depth without writing it. Assigned on every entry, like
        // DrawOrder. ViewDepth is only read, and computed before the sort, for such an entry.
        public bool Translucent;
        public float ViewDepth;

        // ADR-0171: factor of the red, green and blue channels of Color when it is posed on the shader, from 0 to 2. 1 for
        // every caller that gives none. Assigned on every entry, like DrawOrder.
        public float ColorScale;

        // ADR-0301: the owner of an entry drawn with the screen texel snap (the component that asked for it, so a sprite without
        // a screen grid is reported once), null for every other entry; and the source rectangle of the entry, in texels. Both
        // are assigned on every entry, like DrawOrder.
        public object ScreenTexelOwner;

        // ADR-0301: the quad of the entry before its world transform, for the grid of an entry owned by a scene component.
        public Matrix QuadMatrix;
        public Rectangle SourceInTexture;

        // ADR-0343: the mask of an entry drawn through a screen transition mask, null for every other entry, with its advance,
        // soft edge and inversion. Assigned on every entry, like DrawOrder.
        public ScreenTransitionMask TransitionMask;
        public float MaskCoverage;
        public float MaskSoftness;
        public bool MaskInvert;

        // ADR-0452: an entry drawn facing the camera of the view. At the flush its drawn matrix is QuadMatrix times the scale
        // (the lengths of the axes of its world transform, negated on X or Y for a mirror), the world rotation of the camera of the view and the translation of
        // its world transform; WorldMatrix keeps the plain product for the sort key and the debug drawing. Assigned on every
        // entry, like DrawOrder.
        public bool FaceCamera;
        public Vector3 FaceCameraScale;
        public Vector3 FaceCameraPosition;

        // ADR-0612: the quad of an entry repeated over the view, by its index in _layerRepeats; -1 for every other entry. The
        // other fields stay those of the placed copy, which the sort reads. Assigned on every entry, like DrawOrder.
        public int LayerRepeatIndex;

        // ADR-0612: how far from its ScreenTexelOwner a parallax layer is drawn, in the world; zero for every other entry.
        // WorldMatrix holds it already. Assigned on every entry, like DrawOrder.
        public Vector3 LayerShift;
    }

    private const int NbSprites = 10000;

    /// <summary>Lower bound of the neutral raw-alpha window: nothing is rejected by it.</summary>
    internal const float NeutralAlphaMin = -1f;

    /// <summary>Upper bound of the neutral raw-alpha window: nothing is rejected by it.</summary>
    internal const float NeutralAlphaMax = 2f;

    // ADR-0051: the two raw-alpha windows of a sprite that carries a PSX semi-transparency mode. The sheets hold only the
    // alpha values 0 (transparent), 128 (STP texel) and 255 (opaque), so these windows are disjoint and each keeps one class.
    private const float OpaqueTexelsAlphaMin = 0.75f;
    private const float OpaqueTexelsAlphaMax = 1f;
    private const float StpTexelsAlphaMin = 0.25f;
    private const float StpTexelsAlphaMax = 0.75f;

    // The PSX GPU's mode 3 draws the front colour at a quarter: the binary has no tint per entity, so this colour replaces
    // the component's colour on the STP draw of a mode 3 sprite (add 64/255 of the texel).
    private static readonly Color Mode3FrontColor = new(64, 64, 64, 255);

    // ADR-0068: DrawPsxQuad adds this to the texture coordinates of the four corners, in texels: half a texel (the PS1 reads the texel
    // floor(u + 1/2)) plus 1/4096 of a texel, so an exact tie is resolved upward whatever the rounding of the interpolation.
    private const float PsxQuadTexelShift = 0.5f + 1f / 4096f;

    /// <summary>Content name of the effect that draws the free PSX quads (ADR-0068), loaded on the first such entry.</summary>
    internal const string PsxQuadContentName = "Shaders\\PsxQuad";

    /// <summary>Content name of the effect that draws the sprites with the screen texel snap (ADR-0301), loaded on the first such entry.</summary>
    internal const string ScreenTexelSpriteContentName = "Shaders\\ScreenTexelSprite";

    /// <summary>Content name of the effect that draws the repeated layers (ADR-0612), loaded on the first such entry.</summary>
    internal const string LayerSpriteContentName = "Shaders\\LayerSprite";

    /// <summary>Test seam (ADR-0051): when set, receives the raw-alpha window instead of the effect parameter.</summary>
    internal Action<float, float> AlphaWindowWriter;
    private VertexPositionTexture[] _vertices = new VertexPositionTexture[NbSprites * 4];
    private List<SpriteDisplayData> _spriteDatas = new(NbSprites);

    // The pending submissions while an off-screen capture draws (ADR-0568); an empty list otherwise.
    private List<SpriteDisplayData> _asideSpriteDatas = new();

    // ADR-0612: the repeated layers of the queue, apart from the entries so that the sort does not move them.
    private List<LayerRepeat> _layerRepeats = new();
    private List<LayerRepeat> _asideLayerRepeats = new();
    private bool _submissionsIsolated;
    private readonly Stack<SpriteDisplayData> _freeSpriteDatas = new(NbSprites);
    private VertexBuffer _vertexBuffer;
    private IndexBuffer _indexBuffer;
    private Effect _effect;
    private Effect _alphaWindowEffect;
    private Effect _psxQuadEffect;
    private Effect _screenTexelEffect;
    private Effect _layerSpriteEffect;
    private Effect _screenTransitionMaskEffect;

    // ADR-0301: the owners already reported for a sprite without a screen grid; filled once per owner, never per frame.
    private readonly HashSet<object> _screenTexelWarnedOwners = new(ReferenceEqualityComparer.Instance);
    private bool _linearColor;

    // ADR-0333: the number of entries the vertex buffer was filled with, -1 once the queue is cleared; a view drawn in two
    // resolutions flushes the same queue more than once, and the queue is sorted and uploaded only once.
    private int _filledEntryCount = -1;

    // ADR-0570: the number of entries drawn before the translucent meshes of the view, computed with the vertex buffer.
    private int _opaqueEntryEnd;

    // ADR-0333: reported once when a sprite effect has no depth technique (a shader of a project, ADR-0070 reload).
    private bool _missingDepthTechniqueReported;
    private EffectParameter _alphaWindowParameter;
    private readonly CasaEngineGame _game;

    public bool IsDrawSpriteOriginEnabled = false;
    public bool IsDrawSpriteBorderEnabled = false;
    public bool IsDrawSpriteSheetEnabled = false;
    public bool IsDrawCollisionsEnabled = false;
    public int SpriteSheetTransparency = 124;
    private Line3dRendererComponent _line3dRendererComponent;
    private readonly DepthStencilState _depthStencilState;
    private readonly DepthStencilState _translucentDepthStencilState;
    private readonly BlendState _blendState;
    private readonly Vector3 _vertexTopLeft;
    private readonly Vector3 _vertexTopRight;
    private readonly Vector3 _vertexBottomRight;
    private readonly Vector3 _vertexBottomLeft;
    private static readonly Comparison<SpriteDisplayData> SpriteDisplayDataComparison = CompareSpriteDisplayData;

    // Cached once, never allocated per run/frame - see GetBlendState's doc. Exact PSX fusion formulas
    // (screen fade/tint overlay, additive/subtractive backdrop layers): color channel saturates via
    // One/One, alpha uses Add/Zero/One so the destination alpha is never touched.
    private static readonly BlendState AdditiveBlendState = new()
    {
        ColorBlendFunction = BlendFunction.Add,
        ColorSourceBlend = Blend.One,
        ColorDestinationBlend = Blend.One,
        AlphaBlendFunction = BlendFunction.Add,
        AlphaSourceBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.One
    };

    // ReverseSubtract computes dst - src, which is what the PSX GPU's subtractive mode does.
    // BlendFunction.Subtract would instead compute src - dst - wrong channel order.
    private static readonly BlendState SubtractiveBlendState = new()
    {
        ColorBlendFunction = BlendFunction.ReverseSubtract,
        ColorSourceBlend = Blend.One,
        ColorDestinationBlend = Blend.One,
        AlphaBlendFunction = BlendFunction.Add,
        AlphaSourceBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.One
    };

    public SpriteRendererComponent(Game game) : base(game)
    {
        if (game == null)
        {
            throw new ArgumentNullException(nameof(game));
        }

        _game = Game as CasaEngineGame;
        game.Components.Add(this);

        UpdateOrder = (int)ComponentUpdateOrder.Line3dComponent;
        DrawOrder = (int)ComponentDrawOrder.Line3dComponent;

        _depthStencilState = new DepthStencilState
        {
            DepthBufferEnable = true,
            DepthBufferWriteEnable = true,
            DepthBufferFunction = CompareFunction.LessEqual,
        };

        _translucentDepthStencilState = new DepthStencilState
        {
            DepthBufferEnable = true,
            DepthBufferWriteEnable = false,
            DepthBufferFunction = CompareFunction.LessEqual,
        };

        _blendState = new BlendState
        {
            ColorBlendFunction = BlendFunction.Add,
            AlphaBlendFunction = BlendFunction.Max,
            ColorSourceBlend = Blend.One,
            AlphaSourceBlend = Blend.SourceColor,
            ColorDestinationBlend = Blend.Zero,
            AlphaDestinationBlend = Blend.DestinationAlpha
        };

        _vertexTopLeft = new Vector3(-0.5f, 0.5f, 0);
        _vertexTopRight = new Vector3(0.5f, 0.5f, 0);
        _vertexBottomRight = new Vector3(0.5f, -0.5f, 0);
        _vertexBottomLeft = new Vector3(-0.5f, -0.5f, 0);
    }

    protected override void LoadContent()
    {
        _vertexBuffer = new VertexBuffer(GraphicsDevice, typeof(VertexPositionTexture), NbSprites * 4, BufferUsage.None);
        _indexBuffer = new IndexBuffer(GraphicsDevice, typeof(short), 6, BufferUsage.None);
        _indexBuffer.SetData(new short[] { 0, 1, 2, 0, 2, 3 });
        LoadEffect(_game.Content);

        _line3dRendererComponent = _game.GetGameComponent<Line3dRendererComponent>();
    }

    // A copy of its own: a hot reload disposes the effect it replaces, and the content manager hands the loaded one to others.
    internal void LoadEffect(Microsoft.Xna.Framework.Content.ContentManager content)
    {
        _effect = content.Load<Effect>(BuiltInShaderCatalog.SpriteBatchContentName).Clone();
    }

    public bool TryReloadBuiltInShader(string contentName, Effect effect)
    {
        ArgumentNullException.ThrowIfNull(effect);

        if (!string.Equals(
                BuiltInShaderCatalog.NormalizeContentName(contentName),
                BuiltInShaderCatalog.SpriteBatchContentName,
                StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        _effect.Dispose();
        _effect = effect;
        PoseAlphaWindow(NeutralAlphaMin, NeutralAlphaMax);
        return true;
    }

    /// <summary>
    /// The entries the next <see cref="Flush"/> draws (ADR-0333): set by the pipeline of a view drawn in two resolutions around
    /// its flushes, <see cref="EntryPass.All"/> otherwise.
    /// </summary>
    internal EntryPass Pass { get; set; } = EntryPass.All;

    /// <inheritdoc/>
    public void Flush(in RenderFrame frame, RenderStats stats = null)
    {
        FlushCore(in frame, Pass, depthOnly: false);
    }

    /// <summary>
    /// Draws the window depth of the entries that write depth into the bound floating-point target (ADR-0333 D2), with the
    /// <see cref="DepthTechniqueName"/> technique of each sprite effect: the same texels as their colour draw (alpha window,
    /// screen texel snap, free quads), opaque blend, less-or-equal depth test with writes. The queue is kept.
    /// </summary>
    internal void FlushDepth(in RenderFrame frame)
    {
        FlushCore(in frame, EntryPass.DepthWriting, depthOnly: true);
    }

    /// <summary>
    /// Draws the entries that come before the translucent meshes of the view (ADR-0570): the sorted queue up to its last opaque
    /// entry, never past an entry that ignores depth. In the native pass of a view in two resolutions they are drawn already
    /// (ADR-0333). The queue is kept.
    /// </summary>
    /// <returns>The first entry not drawn, where the entries sorted with the translucent meshes start (ADR-0571).</returns>
    internal int FlushOpaque(in RenderFrame frame)
    {
        if (_spriteDatas.Count == 0)
        {
            return 0;
        }

        FillBuffer(frame.View);
        if (Pass != EntryPass.All)
        {
            return 0;
        }

        if (_opaqueEntryEnd > 0)
        {
            DrawEntries(in frame, EntryPass.All, depthOnly: false, 0, _opaqueEntryEnd);
        }

        return _opaqueEntryEnd;
    }

    /// <summary>
    /// The end of the entries sorted with the translucent meshes and the particle effects (ADR-0571, ADR-0590): the translucent entries from
    /// <paramref name="start"/>, given by <see cref="FlushOpaque"/>, up to the first entry of the pass that is not translucent or
    /// ignores depth. What follows keeps its place after the meshes.
    /// </summary>
    internal int GetSharedRunEnd(int start)
    {
        var entries = CollectionsMarshal.AsSpan(_spriteDatas);
        var end = start;
        while (end < entries.Length && ((entries[end].Translucent && !entries[end].IgnoresDepth) || !IsInPass(in entries[end], Pass)))
        {
            end++;
        }

        return end;
    }

    /// <summary>The last entry of the pass in [<paramref name="start"/> ; <paramref name="end"/>[, or -1.</summary>
    internal int GetLastInPass(int start, int end)
    {
        var entries = CollectionsMarshal.AsSpan(_spriteDatas);
        var last = end - 1;
        while (last >= start && !IsInPass(in entries[last], Pass))
        {
            last--;
        }

        return last >= start ? last : -1;
    }

    /// <summary>
    /// True when a translucent entry is drawn before a translucent mesh or a particle effect, which have the default sort key
    /// (ADR-0571, ADR-0590): the smaller key, then the smaller draw order, then the farther in the view. At equal values
    /// <paramref name="firstWhenEqual"/> decides: a mesh comes before a sprite, and a sprite before an effect.
    /// An entry out of the pass draws nothing: it never holds the other object back.
    /// </summary>
    internal bool IsDrawnBefore(int index, int drawOrder, float viewDepth, bool firstWhenEqual)
    {
        ref readonly var entry = ref CollectionsMarshal.AsSpan(_spriteDatas)[index];
        if (!IsInPass(in entry, Pass))
        {
            return true;
        }

        var order = entry.HasSortKey ? entry.SortKey.CompareTo(RenderSortKey2D.Default) : 0;
        if (order == 0)
        {
            order = entry.DrawOrder.CompareTo(drawOrder);
        }

        if (order == 0)
        {
            order = entry.ViewDepth.CompareTo(viewDepth);
        }

        return order < 0 || (order == 0 && firstWhenEqual);
    }

    /// <summary>Draws the entries of the pass from <paramref name="start"/> to <paramref name="end"/>, excluded; the queue is kept.</summary>
    /// <returns>False when the pass has none of them: nothing is drawn and no state of the device changes.</returns>
    internal bool FlushRun(in RenderFrame frame, int start, int end)
    {
        while (start < end && !IsInPass(_spriteDatas[start], Pass))
        {
            start++;
        }

        if (start >= end)
        {
            return false;
        }

        DrawEntries(in frame, Pass, depthOnly: false, start, end);
        return true;
    }

    /// <summary>Draws the entries of the pass from <paramref name="start"/>, then clears the queue (ADR-0570).</summary>
    internal void FlushFrom(in RenderFrame frame, int start)
    {
        if (start < _spriteDatas.Count)
        {
            FillBuffer(frame.View);
            FlushRun(in frame, start, _spriteDatas.Count);
        }

        Clear();
    }

    private void FlushCore(in RenderFrame frame, EntryPass pass, bool depthOnly)
    {
        if (_spriteDatas.Count == 0)
        {
            return;
        }

        FillBuffer(frame.View);
        DrawEntries(in frame, pass, depthOnly, 0, _spriteDatas.Count);

        if (pass != EntryPass.DepthWriting)
        {
            Clear();
        }
    }

    private void FillBuffer(in Matrix view)
    {
        if (_filledEntryCount != _spriteDatas.Count)
        {
            UpdateBuffer(in view);
        }
    }

    // Draws the entries of the pass in [start ; end[ of the sorted queue, and puts the states of the device back.
    private void DrawEntries(in RenderFrame frame, EntryPass pass, bool depthOnly, int start, int end)
    {
        // D4 (screen-effect-above-ui-tasks.md): Draw (below) sets its own DepthStencilState,
        // RasterizerState, SamplerStates[0] and BlendState unconditionally and never restores them -
        // only the scissor rectangle is already saved/restored by Draw itself. When Flush is called
        // from the post-UI overlay hook (DefaultUICompositionService.Compose, right after
        // Desktop.Draw() left the device in whatever state MGUI's own drawing used), leaving these
        // states set would leak into whatever runs next. Reading them back is four cheap reference
        // getters, no allocation, so this runs unconditionally for every caller of Flush.
        var graphicsDevice = _effect.GraphicsDevice;
        var previousDepthStencilState = graphicsDevice.DepthStencilState;
        var previousRasterizerState = graphicsDevice.RasterizerState;
        var previousSampler0 = graphicsDevice.SamplerStates[0];
        var previousBlendState = graphicsDevice.BlendState;

        _linearColor = frame.Environment.LinearColorActive;
        DrawPass(frame.View, frame.Projection, frame.Camera, pass, depthOnly, start, end);

        graphicsDevice.DepthStencilState = previousDepthStencilState;
        graphicsDevice.RasterizerState = previousRasterizerState;
        graphicsDevice.SamplerStates[0] = previousSampler0;
        graphicsDevice.BlendState = previousBlendState;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsInPass(in SpriteDisplayData entry, EntryPass pass)
    {
        bool blended = entry.IgnoresDepth || entry.Translucent;
        return pass == EntryPass.All || (pass == EntryPass.Blended) == blended;
    }

    // ADR-0333: the depth technique of an effect, or null (reported once) when the effect has none.
    private EffectTechnique GetDepthTechnique(Effect effect)
    {
        var technique = effect.Techniques[DepthTechniqueName];
        if (technique == null && !_missingDepthTechniqueReported)
        {
            _missingDepthTechniqueReported = true;
            Logs.WriteWarning($"[Sprite] A sprite effect has no '{DepthTechniqueName}' technique: its entries do not hide the 3D of a view drawn in two resolutions (ADR-0333).");
        }

        return technique;
    }

    private void Draw(Matrix view, Matrix projection, CameraComponent camera)
    {
        DrawPass(view, projection, camera, EntryPass.All, depthOnly: false, 0, _spriteDatas.Count);
    }

    private void DrawPass(Matrix view, Matrix projection, CameraComponent camera, EntryPass pass, bool depthOnly, int start, int end)
    {
        // The effect keeps its parameters from one draw to the next: start from the neutral window, whatever the last
        // draw that used the effect left behind.
        PoseAlphaWindow(NeutralAlphaMin, NeutralAlphaMax);

        // The sprites of the scene decode their display colours only in a view that really draws through the HDR target
        // (ADR-0106); the constant lives on the shared effects, so it is posed on every flush.
        PoseColorPipeline(_effect, _linearColor);
        var currentAlphaMin = NeutralAlphaMin;
        var currentAlphaMax = NeutralAlphaMax;

        var graphicsDevice = _effect.GraphicsDevice;

        // DepthStencilState is the normal depth-tested/written state by default for the sorted-sprite
        // pass. It is safe to keep fixed for depth-testing sprites even though they may now blend
        // rather than draw opaque: every sorted participant (TileMap sorted overlay + Y-sorted
        // entities) shares a coplanar Z and draws in painter order under LessEqual, so an alpha sprite
        // writing depth cannot clip a later same-Z draw. A sprite flagged IgnoresDepth (a full-screen
        // overlay, ADR-0034) switches the device to DepthStencilState.None for its run,
        // through the same per-run mechanism used below for BlendState.
        graphicsDevice.DepthStencilState = _depthStencilState;
        graphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;
        graphicsDevice.SamplerStates[0] = SamplerState.PointClamp;

        graphicsDevice.SetVertexBuffer(_vertexBuffer);
        graphicsDevice.Indices = _indexBuffer;

        var scissorRectangle = graphicsDevice.ScissorRectangle;

        _effect.Parameters["ViewProj"].SetValue(view * projection);

        // ADR-0333: the depth draw uses the depth technique of every effect, restored at the end.
        var previousTechnique = _effect.CurrentTechnique;
        var depthTechnique = depthOnly ? GetDepthTechnique(_effect) : null;
        if (depthTechnique != null)
        {
            _effect.CurrentTechnique = depthTechnique;
        }

        EffectTechnique previousQuadTechnique = null;
        EffectTechnique previousTexelTechnique = null;
        EffectTechnique previousLayerTechnique = null;

        // The sorted list is ordered by SortKey/Z only and must never be reordered for blend state:
        // BlendState is applied per contiguous RUN of sprites sharing the same blend mode, so a state
        // change never costs more than one BlendState set per run, and correctness of the key order
        // always prevails over minimizing state changes.
        var currentBlendMode = SpriteBlendMode.Opaque;
        graphicsDevice.BlendState = depthOnly ? BlendState.Opaque : _blendState;

        // Same per-run pattern as BlendState above: the sorted list is ordered by SortKey/Z only, so
        // a depth-state change costs no more than one DepthStencilState set per contiguous run of
        // sprites sharing the same IgnoresDepth flag (ADR-0034).
        var currentIgnoresDepth = false;
        var currentTranslucent = false;

        // ADR-0068: the series of free-quad entries are drawn without face culling (a mirrored quad winds the other way) and with
        // the PsxQuad effect; the frame parameters of that effect are set once, on the first quad entry.
        var currentNoCull = false;
        var psxQuadFramePosed = false;

        // ADR-0301: the frame parameters of the screen texel effect are set once, on the first entry that uses it.
        var viewProjection = view * projection;
        var screenTexelFramePosed = false;

        // ADR-0612: the same for the effect of the repeated layers.
        var layerFramePosed = false;

        // ADR-0343: the same for the screen transition mask effect.
        var transitionMaskFramePosed = false;

        // ADR-0452: the world rotation of the camera of this view, for the entries drawn facing it.
        var cameraRotation = GetCameraRotation(in view);

        for (var i = start; i < end; i++)
        {
            var spriteDisplayData = _spriteDatas[i];
            if (!IsInPass(in spriteDisplayData, pass))
            {
                continue;
            }

            // The matrix every path below poses as World.
            var drawWorld = GetDrawnWorld(in spriteDisplayData, in cameraRotation);

            // The depth draw keeps the opaque blend of the start: a floating-point target is not blended.
            if (!depthOnly && spriteDisplayData.BlendMode != currentBlendMode)
            {
                currentBlendMode = spriteDisplayData.BlendMode;
                graphicsDevice.BlendState = GetBlendState(currentBlendMode);
            }

            if (spriteDisplayData.IgnoresDepth != currentIgnoresDepth || spriteDisplayData.Translucent != currentTranslucent)
            {
                currentIgnoresDepth = spriteDisplayData.IgnoresDepth;
                currentTranslucent = spriteDisplayData.Translucent;
                graphicsDevice.DepthStencilState = currentIgnoresDepth ? DepthStencilState.None
                    : currentTranslucent ? _translucentDepthStencilState : _depthStencilState;
            }

            if (spriteDisplayData.NoCull != currentNoCull)
            {
                currentNoCull = spriteDisplayData.NoCull;
                graphicsDevice.RasterizerState = currentNoCull ? RasterizerState.CullNone : RasterizerState.CullCounterClockwise;
            }

            if (spriteDisplayData.TransitionMask != null)
            {
                // A veil ignores depth, so it is never in the depth draw; the guard keeps it out of any other.
                if (depthOnly)
                {
                    continue;
                }

                var maskEffect = GetScreenTransitionMaskEffect();
                if (!transitionMaskFramePosed)
                {
                    maskEffect.Parameters["ViewProj"].SetValue(viewProjection);
                    PoseColorPipeline(maskEffect, _linearColor);
                    transitionMaskFramePosed = true;
                }

                DrawScreenTransitionMaskEntry(maskEffect, in spriteDisplayData, in drawWorld, i, graphicsDevice);
                continue;
            }

            if (spriteDisplayData.LayerRepeatIndex >= 0)
            {
                var layerEffect = GetLayerSpriteEffect();
                if (depthOnly && previousLayerTechnique == null)
                {
                    previousLayerTechnique = layerEffect.CurrentTechnique;
                    layerEffect.CurrentTechnique = GetDepthTechnique(layerEffect) ?? previousLayerTechnique;
                }

                if (depthOnly && layerEffect.CurrentTechnique == previousLayerTechnique)
                {
                    continue;
                }

                if (!layerFramePosed)
                {
                    layerEffect.Parameters["ViewProj"].SetValue(viewProjection);
                    layerEffect.Parameters["ViewportSize"].SetValue(new Vector2(graphicsDevice.Viewport.Width, graphicsDevice.Viewport.Height));
                    PoseColorPipeline(layerEffect, _linearColor);
                    layerFramePosed = true;
                }

                // A texel size of 0 is no screen grid: the place is the interpolated one.
                var layerGridOrigin = Vector2.Zero;
                var layerGridTexelSize = Vector2.Zero;
                if (spriteDisplayData.ScreenTexelOwner != null
                    && !TryComputeScreenGrid(in spriteDisplayData, in drawWorld, camera, in view, in projection, in viewProjection,
                        graphicsDevice.Viewport, out layerGridOrigin, out layerGridTexelSize))
                {
                    WarnNoScreenGrid(spriteDisplayData.ScreenTexelOwner);
                }

                DrawLayerEntry(layerEffect, in spriteDisplayData, layerGridOrigin, layerGridTexelSize, i, graphicsDevice);
                continue;
            }

            if (spriteDisplayData.ScreenTexelOwner != null
                && TryComputeScreenGrid(in spriteDisplayData, in drawWorld, camera, in view, in projection, in viewProjection,
                    graphicsDevice.Viewport, out var gridOrigin, out var gridTexelSize))
            {
                var texelEffect = GetScreenTexelEffect();
                if (depthOnly && previousTexelTechnique == null)
                {
                    previousTexelTechnique = texelEffect.CurrentTechnique;
                    texelEffect.CurrentTechnique = GetDepthTechnique(texelEffect) ?? previousTexelTechnique;
                }

                if (depthOnly && texelEffect.CurrentTechnique == previousTexelTechnique)
                {
                    continue;
                }

                if (!screenTexelFramePosed)
                {
                    texelEffect.Parameters["ViewProj"].SetValue(viewProjection);
                    texelEffect.Parameters["ViewportSize"].SetValue(new Vector2(graphicsDevice.Viewport.Width, graphicsDevice.Viewport.Height));
                    PoseColorPipeline(texelEffect, _linearColor);
                    screenTexelFramePosed = true;
                }

                DrawScreenTexelEntry(texelEffect, in spriteDisplayData, in drawWorld, gridOrigin, gridTexelSize, i, graphicsDevice);
                continue;
            }

            if (spriteDisplayData.ScreenTexelOwner != null)
            {
                WarnNoScreenGrid(spriteDisplayData.ScreenTexelOwner);
            }

            if (spriteDisplayData.PsxQuad)
            {
                var quadEffect = GetPsxQuadEffect();
                if (depthOnly && previousQuadTechnique == null)
                {
                    previousQuadTechnique = quadEffect.CurrentTechnique;
                    quadEffect.CurrentTechnique = GetDepthTechnique(quadEffect) ?? previousQuadTechnique;
                }

                if (depthOnly && quadEffect.CurrentTechnique == previousQuadTechnique)
                {
                    continue;
                }

                if (!psxQuadFramePosed)
                {
                    PosePsxQuadFrame(quadEffect, view * projection, projection, graphicsDevice);
                    PoseColorPipeline(quadEffect, _linearColor);
                    psxQuadFramePosed = true;
                }

                DrawPsxQuadEntry(quadEffect, in spriteDisplayData, in drawWorld, i, graphicsDevice);
                continue;
            }

            if (depthOnly && depthTechnique == null)
            {
                continue;
            }

            if (spriteDisplayData.AlphaMin != currentAlphaMin || spriteDisplayData.AlphaMax != currentAlphaMax)
            {
                currentAlphaMin = spriteDisplayData.AlphaMin;
                currentAlphaMax = spriteDisplayData.AlphaMax;
                PoseAlphaWindow(currentAlphaMin, currentAlphaMax);
            }

            _effect.Parameters["Texture"].SetValue(spriteDisplayData.Texture);
            _effect.Parameters["Color"].SetValue(ToShaderColor(spriteDisplayData.Color, spriteDisplayData.ColorScale));
            _effect.Parameters["World"].SetValue(drawWorld);
            graphicsDevice.ScissorRectangle = spriteDisplayData.ScissorRectangle;

            for (var j = 0; j < _effect.CurrentTechnique.Passes.Count; j++)
            {
                _effect.CurrentTechnique.Passes[j].Apply();
                graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, i * 4, 0, 2);
            }
        }

        graphicsDevice.ScissorRectangle = scissorRectangle;

        _effect.CurrentTechnique = previousTechnique;
        if (previousQuadTechnique != null)
        {
            _psxQuadEffect.CurrentTechnique = previousQuadTechnique;
        }

        if (previousTexelTechnique != null)
        {
            _screenTexelEffect.CurrentTechnique = previousTexelTechnique;
        }

        if (previousLayerTechnique != null)
        {
            _layerSpriteEffect.CurrentTechnique = previousLayerTechnique;
        }

        // Whatever is drawn next with the shared effect starts from the neutral window.
        if (currentAlphaMin != NeutralAlphaMin || currentAlphaMax != NeutralAlphaMax)
        {
            PoseAlphaWindow(NeutralAlphaMin, NeutralAlphaMax);
        }
    }

    private static void PoseColorPipeline(Effect effect, bool linearColor)
    {
        effect.Parameters[ShaderParameterNames.ColorPipelineIsLinear]?.SetValue(linearColor ? 1.0f : 0.0f);
    }

    /// <summary>
    /// Sets the raw-alpha window of the sprite effect (ADR-0051). The shader of a project may predate the parameter
    /// (<see cref="TryReloadBuiltInShader"/>): then there is nothing to set.
    /// </summary>
    private void PoseAlphaWindow(float alphaMin, float alphaMax)
    {
        if (AlphaWindowWriter != null)
        {
            AlphaWindowWriter(alphaMin, alphaMax);
            return;
        }

        if (!ReferenceEquals(_alphaWindowEffect, _effect))
        {
            _alphaWindowEffect = _effect;
            _alphaWindowParameter = _effect.Parameters["AlphaWindow"];
        }

        _alphaWindowParameter?.SetValue(new Vector2(alphaMin, alphaMax));
    }

    /// <summary>
    /// Resolves a <see cref="SpriteBlendMode"/> to the <see cref="BlendState"/> instance to apply.
    /// Both branches return a cached instance (the component's own fixed opaque state, or MonoGame's
    /// static <see cref="BlendState.NonPremultiplied"/>) so the sorted draw loop never allocates a
    /// <see cref="BlendState"/> per sprite or per run.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private BlendState GetBlendState(SpriteBlendMode blendMode)
    {
        return blendMode switch
        {
            SpriteBlendMode.AlphaBlend => BlendState.NonPremultiplied,
            SpriteBlendMode.Additive => AdditiveBlendState,
            SpriteBlendMode.Subtractive => SubtractiveBlendState,
            _ => _blendState
        };
    }

    /// <summary>
    /// Set by a component around its own draw when its quads wind the other way (a mirrored tile map or sprite, or a tile
    /// map painted into its offscreen surface from behind): what it submits meanwhile, queued or in static batches, is not
    /// culled.
    /// </summary>
    internal bool SubmissionTwoSided { get; set; }

    public bool DrawStaticBatch(
        Texture2D texture,
        VertexBuffer vertexBuffer,
        IndexBuffer indexBuffer,
        int primitiveCount,
        in Matrix world,
        in RenderFrame frame)
    {
        if (_effect == null
            || texture == null
            || vertexBuffer == null
            || indexBuffer == null
            || primitiveCount <= 0)
        {
            return false;
        }

        PoseAlphaWindow(NeutralAlphaMin, NeutralAlphaMax);
        PoseColorPipeline(_effect, frame.Environment.LinearColorActive);

        var graphicsDevice = _effect.GraphicsDevice;
        var previousDepthStencilState = graphicsDevice.DepthStencilState;
        var previousRasterizerState = graphicsDevice.RasterizerState;
        var previousBlendState = graphicsDevice.BlendState;
        var previousSamplerState = graphicsDevice.SamplerStates[0];
        var previousScissorRectangle = graphicsDevice.ScissorRectangle;
        var previousIndexBuffer = graphicsDevice.Indices;

        try
        {
            graphicsDevice.DepthStencilState = _depthStencilState;
            graphicsDevice.RasterizerState = SubmissionTwoSided ? RasterizerState.CullNone : RasterizerState.CullCounterClockwise;
            graphicsDevice.BlendState = _blendState;
            graphicsDevice.SamplerStates[0] = SamplerState.PointClamp;
            graphicsDevice.SetVertexBuffer(vertexBuffer);
            graphicsDevice.Indices = indexBuffer;

            _effect.Parameters["ViewProj"].SetValue(frame.ViewProjection);
            _effect.Parameters["Texture"].SetValue(texture);
            _effect.Parameters["Color"].SetValue(Color.White.ToVector4());
            _effect.Parameters["World"].SetValue(world);

            for (var passIndex = 0; passIndex < _effect.CurrentTechnique.Passes.Count; passIndex++)
            {
                _effect.CurrentTechnique.Passes[passIndex].Apply();
                graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, primitiveCount);
            }
        }
        finally
        {
            graphicsDevice.SetVertexBuffer(null);
            graphicsDevice.Indices = previousIndexBuffer;
            graphicsDevice.DepthStencilState = previousDepthStencilState;
            graphicsDevice.RasterizerState = previousRasterizerState;
            graphicsDevice.BlendState = previousBlendState;
            graphicsDevice.SamplerStates[0] = previousSamplerState;
            graphicsDevice.ScissorRectangle = previousScissorRectangle;
        }

        return true;
    }

    private void DrawDebug(Vector3 position, Vector2 scale, Vector2 origin, Texture2D texture2d, Rectangle sourceInTexture)
    {
        if (IsDrawSpriteOriginEnabled)
        {
            _line3dRendererComponent.DrawCross(
                new Vector2(position.X + (origin.X - sourceInTexture.Width / 2f) * scale.X,
                    position.Y - (origin.Y - sourceInTexture.Height / 2f) * scale.Y),
                position.Z, 6, Color.Red);
        }

        if (IsDrawSpriteBorderEnabled)
        {
            var temp = new Rectangle
            {
                X = (int)(position.X - (sourceInTexture.Width / 2f) * scale.X),
                Y = (int)(position.Y - (sourceInTexture.Height / 2f) * scale.Y),
                Width = (int)(sourceInTexture.Width * scale.X),
                Height = (int)(sourceInTexture.Height * scale.Y)
            };
            _line3dRendererComponent.DrawRectangle(ref temp, Color.BlueViolet, position.Z);
        }

        if (IsDrawSpriteSheetEnabled)
        {
            var texturePosition = new Vector2(
                position.X - (sourceInTexture.X + sourceInTexture.Width / 2f) * scale.X,
                position.Y + (sourceInTexture.Y + sourceInTexture.Height / 2f) * scale.Y);

            DrawSprite(texture2d, texture2d.Bounds, Point.Zero, texturePosition, 0.0f, scale,
                Color.FromNonPremultiplied(255, 255, 255, SpriteSheetTransparency),
                position.Z, SpriteEffects.None, GraphicsDevice.ScissorRectangle, false);
        }
    }

    private void UpdateBuffer(in Matrix view)
    {
        var vertexCount = FillVertices(in view);

        // The queue can hold more than NbSprites entries (ADR-0051): the vertex buffer follows the staging array.
        if (_vertices.Length > _vertexBuffer.VertexCount)
        {
            _vertexBuffer.Dispose();
            _vertexBuffer = new VertexBuffer(GraphicsDevice, typeof(VertexPositionTexture), _vertices.Length, BufferUsage.None);
        }

        _vertexBuffer.SetData(_vertices, 0, vertexCount);
        _filledEntryCount = _spriteDatas.Count;
    }

    /// <summary>
    /// Sorts the queue for a view and writes the four vertices of every entry into the staging array, which grows when the queue
    /// outgrows it (ADR-0051), and finds where the translucent meshes cut the queue (ADR-0570). Returns the number of vertices
    /// written. The step of <see cref="UpdateBuffer"/> that needs no graphics device.
    /// </summary>
    internal int FillVertices(in Matrix view)
    {
        var nbVertices = 4;

        ComputeViewDepths(in view);
        _spriteDatas.Sort(SpriteDisplayDataComparison);

        var vertexCount = _spriteDatas.Count * nbVertices;
        if (vertexCount > _vertices.Length)
        {
            Array.Resize(ref _vertices, Math.Max(vertexCount, _vertices.Length * 2));
        }

        _opaqueEntryEnd = 0;
        var ignoresDepthMet = false;
        for (var i = 0; i < _spriteDatas.Count; i++)
        {
            var index = i * nbVertices;
            var spriteDisplayData = _spriteDatas[i];

            // ADR-0570: an entry that ignores depth covers what is drawn before it, translucent meshes included.
            ignoresDepthMet |= spriteDisplayData.IgnoresDepth;
            if (!ignoresDepthMet && spriteDisplayData.BlendMode == SpriteBlendMode.Opaque && !spriteDisplayData.Translucent)
            {
                _opaqueEntryEnd = i + 1;
            }

            _vertices[index + 0].Position = spriteDisplayData.TopLeft.Position;
            _vertices[index + 0].TextureCoordinate = spriteDisplayData.TopLeft.TextureCoordinate;
            _vertices[index + 1].Position = spriteDisplayData.TopRight.Position;
            _vertices[index + 1].TextureCoordinate = spriteDisplayData.TopRight.TextureCoordinate;
            _vertices[index + 2].Position = spriteDisplayData.BottomRight.Position;
            _vertices[index + 2].TextureCoordinate = spriteDisplayData.BottomRight.TextureCoordinate;
            _vertices[index + 3].Position = spriteDisplayData.BottomLeft.Position;
            _vertices[index + 3].TextureCoordinate = spriteDisplayData.BottomLeft.TextureCoordinate;
        }

        return _spriteDatas.Count * 4;
    }

    private static int CompareSpriteDisplayData(SpriteDisplayData x, SpriteDisplayData y)
    {
        var first = new SpriteDrawSort(
            x.HasSortKey, x.SortKey, x.Translucent, x.DrawOrder, x.ViewDepth, x.WorldMatrix.Translation.Z);
        var second = new SpriteDrawSort(
            y.HasSortKey, y.SortKey, y.Translucent, y.DrawOrder, y.ViewDepth, y.WorldMatrix.Translation.Z);
        int order = SpriteDrawSort.Compare(in first, in second);

        // The earlier submission first, so the order never depends on the (unstable) sort.
        return order != 0 ? order : x.Submission.CompareTo(y.Submission);
    }

    // The depth in the view of the centre of each translucent entry as it is drawn, the measure of the translucent meshes.
    private void ComputeViewDepths(in Matrix view)
    {
        var cameraRotation = GetCameraRotation(in view);
        foreach (ref var entry in CollectionsMarshal.AsSpan(_spriteDatas))
        {
            if (entry.Translucent)
            {
                var centre = GetDrawnWorld(in entry, in cameraRotation).Translation;
                entry.ViewDepth = Vector3.Transform(centre, view).Z;
            }
        }
    }

    // The matrix an entry is drawn with: the plain one, or the one that faces the camera of the view (ADR-0452).
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Matrix GetDrawnWorld(in SpriteDisplayData entry, in Matrix cameraRotation)
    {
        return entry.FaceCamera
            ? GetFaceCameraWorld(in entry.QuadMatrix, entry.FaceCameraScale, in cameraRotation, entry.FaceCameraPosition)
            : entry.WorldMatrix;
    }


    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void DrawSprite(Sprite sprite, Vector2 pos, float rot, Vector2 scale, Color color, float zOrder, SpriteEffects effects = SpriteEffects.None)
    {
        DrawSprite(sprite, pos, rot, scale, color, zOrder, drawDebug: true, effects, GraphicsDevice.ScissorRectangle);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void DrawSprite(Sprite sprite, Vector2 pos, float rot, Vector2 scale, Color color, float zOrder, bool drawDebug, SpriteEffects effects = SpriteEffects.None)
    {
        DrawSprite(sprite, pos, rot, scale, color, zOrder, drawDebug, effects, GraphicsDevice.ScissorRectangle);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void DrawSprite(Sprite sprite, Vector2 pos, float rot, Vector2 scale, Color color, float zOrder, in RenderSortKey2D sortKey, SpriteEffects effects = SpriteEffects.None)
    {
        DrawSprite(sprite, pos, rot, scale, color, zOrder, sortKey, drawDebug: true, effects, GraphicsDevice.ScissorRectangle);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void DrawSprite(Sprite sprite, Vector2 pos, float rot, Vector2 scale, Color color, float zOrder, in RenderSortKey2D sortKey, bool drawDebug, SpriteEffects effects = SpriteEffects.None)
    {
        DrawSprite(sprite, pos, rot, scale, color, zOrder, sortKey, drawDebug, effects, GraphicsDevice.ScissorRectangle);
    }

    /// <summary>
    /// Queues a sprite with an explicit <see cref="SpriteBlendMode"/> and no sort key: the entry keeps the
    /// z-order placement of an opaque sprite instead of joining the key-sorted entries (the comparator compares
    /// keys as soon as one of two entries has one).
    /// </summary>
    public void DrawSprite(Sprite sprite, Vector2 pos, float rot, Vector2 scale, Color color, float zOrder, SpriteBlendMode blendMode)
    {
        DrawSprite(sprite, pos, rot, scale, color, zOrder, blendMode, GraphicsDevice.ScissorRectangle);
    }

    /// <summary>
    /// The overload with an explicit blend mode and no sort key, with a <paramref name="drawOrder"/> (ADR-0131): at equal z the
    /// smaller draw order is drawn first. Without a sort key only; a keyed entry ignores it.
    /// </summary>
    public void DrawSprite(Sprite sprite, Vector2 pos, float rot, Vector2 scale, Color color, float zOrder, SpriteBlendMode blendMode, int drawOrder)
    {
        DrawSprite(sprite, pos, rot, scale, color, zOrder, blendMode, GraphicsDevice.ScissorRectangle, drawOrder);
    }

    internal void DrawSprite(Sprite sprite, Vector2 pos, float rot, Vector2 scale, Color color, float zOrder, SpriteBlendMode blendMode, Rectangle scissorRectangle)
    {
        DrawSprite(sprite, pos, rot, scale, color, zOrder, blendMode, scissorRectangle, 0);
    }

    internal void DrawSprite(Sprite sprite, Vector2 pos, float rot, Vector2 scale, Color color, float zOrder, SpriteBlendMode blendMode, Rectangle scissorRectangle, int drawOrder)
    {
        DrawSprite(sprite.Texture.Resource, sprite.SpriteData.PositionInTexture, sprite.SpriteData.Origin, pos, rot, scale, color, zOrder, SpriteEffects.None,
            scissorRectangle, drawDebug: true, hasSortKey: false, RenderSortKey2D.Default, hasWorldTransform: false, worldTransform: default, blendMode: blendMode,
            drawOrder: drawOrder);

        if (IsDrawCollisionsEnabled)
        {
            foreach (var collision2d in sprite.SpriteData.CollisionShapes)
            {
                DrawCollision(collision2d, pos, zOrder, sprite.SpriteData.Origin, scale);
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void DrawSprite(Sprite sprite, Vector2 pos, float rot, Vector2 scale, Color color, float zOrder, SpriteEffects effects, Rectangle scissorRectangle)
    {
        DrawSprite(sprite, pos, rot, scale, color, zOrder, drawDebug: true, effects, scissorRectangle);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void DrawSprite(Sprite sprite, Vector2 pos, float rot, Vector2 scale, Color color, float zOrder, bool drawDebug, SpriteEffects effects, Rectangle scissorRectangle)
    {
        DrawSprite(sprite, pos, rot, scale, color, zOrder, drawDebug, effects, scissorRectangle, 0);
    }

    /// <summary>
    /// The default path of a sprite without a sort key, with a <paramref name="drawOrder"/> (ADR-0131): at equal z the smaller
    /// draw order is drawn first. Without a sort key only; a keyed entry ignores it.
    /// </summary>
    public void DrawSprite(Sprite sprite, Vector2 pos, float rot, Vector2 scale, Color color, float zOrder, bool drawDebug, SpriteEffects effects, Rectangle scissorRectangle, int drawOrder)
    {
        DrawSprite(sprite.Texture.Resource, sprite.SpriteData.PositionInTexture, sprite.SpriteData.Origin, pos, rot, scale, color, zOrder, effects, scissorRectangle, drawDebug,
            hasSortKey: false, RenderSortKey2D.Default, drawOrder: drawOrder);

        if (drawDebug && IsDrawCollisionsEnabled)
        {
            foreach (var collision2d in sprite.SpriteData.CollisionShapes)
            {
                DrawCollision(collision2d, pos, zOrder, sprite.SpriteData.Origin, scale);
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void DrawSprite(Sprite sprite, Vector2 pos, float rot, Vector2 scale, Color color, float zOrder, in RenderSortKey2D sortKey, SpriteEffects effects, Rectangle scissorRectangle)
    {
        DrawSprite(sprite, pos, rot, scale, color, zOrder, sortKey, drawDebug: true, effects, scissorRectangle);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void DrawSprite(Sprite sprite, Vector2 pos, float rot, Vector2 scale, Color color, float zOrder, in RenderSortKey2D sortKey, bool drawDebug, SpriteEffects effects, Rectangle scissorRectangle)
    {
        DrawSprite(sprite.Texture.Resource, sprite.SpriteData.PositionInTexture, sprite.SpriteData.Origin, pos, rot, scale, color, zOrder, effects, scissorRectangle, drawDebug, true, sortKey);

        if (drawDebug && IsDrawCollisionsEnabled)
        {
            foreach (var collision2d in sprite.SpriteData.CollisionShapes)
            {
                DrawCollision(collision2d, pos, zOrder, sprite.SpriteData.Origin, scale);
            }
        }
    }

    /// <summary>
    /// Same as <see cref="DrawSprite(Sprite,Vector2,float,Vector2,Color,float,in RenderSortKey2D,bool,SpriteEffects,Rectangle)"/>
    /// but with an explicit <see cref="SpriteBlendMode"/> for the sorted draw loop's per-run blend state.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void DrawSprite(Sprite sprite, Vector2 pos, float rot, Vector2 scale, Color color, float zOrder, in RenderSortKey2D sortKey, bool drawDebug, SpriteEffects effects, Rectangle scissorRectangle, SpriteBlendMode blendMode)
    {
        DrawSprite(sprite.Texture.Resource, sprite.SpriteData.PositionInTexture, sprite.SpriteData.Origin, pos, rot, scale, color, zOrder, effects,
            scissorRectangle, drawDebug, true, sortKey, hasWorldTransform: false, worldTransform: default, blendMode: blendMode);

        if (drawDebug && IsDrawCollisionsEnabled)
        {
            foreach (var collision2d in sprite.SpriteData.CollisionShapes)
            {
                DrawCollision(collision2d, pos, zOrder, sprite.SpriteData.Origin, scale);
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void DrawSprite(Sprite sprite, Vector2 pos, float rot, Vector2 scale, Color color, float zOrder, in RenderSortKey2D sortKey, SpriteEffects effects, SpritePsxSemiTransparency psxSemiTransparency)
    {
        DrawSprite(sprite, pos, rot, scale, color, zOrder, in sortKey, true, effects, GraphicsDevice.ScissorRectangle, psxSemiTransparency);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void DrawSprite(Sprite sprite, Vector2 pos, float rot, Vector2 scale, Color color, float zOrder, in RenderSortKey2D sortKey, bool drawDebug, SpriteEffects effects, Rectangle scissorRectangle, SpritePsxSemiTransparency psxSemiTransparency)
    {
        if (psxSemiTransparency == SpritePsxSemiTransparency.None)
        {
            DrawSprite(sprite, pos, rot, scale, color, zOrder, in sortKey, drawDebug, effects, scissorRectangle);
            return;
        }

        // ADR-0051: two entries of the same sort key, one per raw-alpha window, so each pixel of the sprite is drawn by
        // exactly one of them: the opaque texels with the opaque state, then the STP texels with the state of the mode.
        var texture = sprite.Texture.Resource;
        var spriteData = sprite.SpriteData;
        var stpColor = psxSemiTransparency == SpritePsxSemiTransparency.Mode3 ? Mode3FrontColor : color;

        DrawSprite(texture, spriteData.PositionInTexture, spriteData.Origin, pos, rot, scale, color, zOrder, effects,
            scissorRectangle, drawDebug, true, sortKey, hasWorldTransform: false, worldTransform: default,
            blendMode: SpriteBlendMode.Opaque, alphaMin: OpaqueTexelsAlphaMin, alphaMax: OpaqueTexelsAlphaMax);
        DrawSprite(texture, spriteData.PositionInTexture, spriteData.Origin, pos, rot, scale, stpColor, zOrder, effects,
            scissorRectangle, false, true, sortKey, hasWorldTransform: false, worldTransform: default,
            blendMode: GetPsxBlendMode(psxSemiTransparency), alphaMin: StpTexelsAlphaMin, alphaMax: StpTexelsAlphaMax);

        if (drawDebug && IsDrawCollisionsEnabled)
        {
            foreach (var collision2d in spriteData.CollisionShapes)
            {
                DrawCollision(collision2d, pos, zOrder, spriteData.Origin, scale);
            }
        }
    }

    /// <summary>
    /// Queues a free PSX quad (ADR-0068): the four vertices of a PS1 textured quad, in the order of the PS1 data (top-left,
    /// top-right, bottom-left, bottom-right of the texture rectangle), anywhere in the world (units = PS1 pixels, y up), so a
    /// scaled, mirrored, sheared or arbitrary quad is drawn as the PS1 draws it. <paramref name="sourceInTexture"/> is the raw
    /// texture window of the PS1 data in texels (<c>u, v, w, h</c>): the texture coordinates are its corners, never flipped (the
    /// mirror is in the corners), and a mirrored axis names its window one texel back, as the producer gives it. The quad is
    /// drawn with the screen-resolution rule of ADR-0068 (exact at factor 1), and an upright one with the texel of each PS1 pixel
    /// at any factor (ADR-0455); the mode queues two entries of the same key on two disjoint raw-alpha windows (ADR-0051), like a sprite.
    /// </summary>
    public void DrawPsxQuad(Texture2D texture, Rectangle sourceInTexture, Vector2 topLeft, Vector2 topRight, Vector2 bottomLeft,
        Vector2 bottomRight, Color color, float z, in RenderSortKey2D sortKey, SpritePsxSemiTransparency psxSemiTransparency,
        Rectangle scissorRectangle)
    {
        DrawPsxQuadCore(texture, sourceInTexture, topLeft, topRight, bottomLeft, bottomRight, color, z, true, in sortKey,
            psxSemiTransparency, scissorRectangle);
    }

    /// <summary>The overload with a sort key, on the device scissor.</summary>
    public void DrawPsxQuad(Texture2D texture, Rectangle sourceInTexture, Vector2 topLeft, Vector2 topRight, Vector2 bottomLeft,
        Vector2 bottomRight, Color color, float z, in RenderSortKey2D sortKey, SpritePsxSemiTransparency psxSemiTransparency)
    {
        DrawPsxQuadCore(texture, sourceInTexture, topLeft, topRight, bottomLeft, bottomRight, color, z, true, in sortKey,
            psxSemiTransparency, GraphicsDevice.ScissorRectangle);
    }

    /// <summary>The path by <paramref name="z"/> (no sort key): the same quad as the overload with a sort key.</summary>
    public void DrawPsxQuad(Texture2D texture, Rectangle sourceInTexture, Vector2 topLeft, Vector2 topRight, Vector2 bottomLeft,
        Vector2 bottomRight, Color color, float z, SpritePsxSemiTransparency psxSemiTransparency, Rectangle scissorRectangle)
    {
        DrawPsxQuadCore(texture, sourceInTexture, topLeft, topRight, bottomLeft, bottomRight, color, z, false,
            RenderSortKey2D.Default, psxSemiTransparency, scissorRectangle);
    }

    /// <summary>The path by <paramref name="z"/> (no sort key), on the device scissor.</summary>
    public void DrawPsxQuad(Texture2D texture, Rectangle sourceInTexture, Vector2 topLeft, Vector2 topRight, Vector2 bottomLeft,
        Vector2 bottomRight, Color color, float z, SpritePsxSemiTransparency psxSemiTransparency)
    {
        DrawPsxQuadCore(texture, sourceInTexture, topLeft, topRight, bottomLeft, bottomRight, color, z, false,
            RenderSortKey2D.Default, psxSemiTransparency, GraphicsDevice.ScissorRectangle);
    }

    private void DrawPsxQuadCore(Texture2D texture, Rectangle sourceInTexture, Vector2 topLeft, Vector2 topRight, Vector2 bottomLeft,
        Vector2 bottomRight, Color color, float z, bool hasSortKey, in RenderSortKey2D sortKey,
        SpritePsxSemiTransparency psxSemiTransparency, Rectangle scissorRectangle)
    {
        ArgumentNullException.ThrowIfNull(texture);

        if (texture.IsDisposed)
        {
            throw new ArgumentException($"{nameof(texture)} is disposed");
        }

        if (psxSemiTransparency == SpritePsxSemiTransparency.None)
        {
            QueuePsxQuad(texture, sourceInTexture, topLeft, topRight, bottomLeft, bottomRight, color, z, hasSortKey, in sortKey,
                scissorRectangle, SpriteBlendMode.Opaque, NeutralAlphaMin, NeutralAlphaMax);
            return;
        }

        // ADR-0051: the opaque texels, then the STP texels with the state of the mode, the same corners and key.
        var stpColor = psxSemiTransparency == SpritePsxSemiTransparency.Mode3 ? Mode3FrontColor : color;
        QueuePsxQuad(texture, sourceInTexture, topLeft, topRight, bottomLeft, bottomRight, color, z, hasSortKey, in sortKey,
            scissorRectangle, SpriteBlendMode.Opaque, OpaqueTexelsAlphaMin, OpaqueTexelsAlphaMax);
        QueuePsxQuad(texture, sourceInTexture, topLeft, topRight, bottomLeft, bottomRight, stpColor, z, hasSortKey, in sortKey,
            scissorRectangle, GetPsxBlendMode(psxSemiTransparency), StpTexelsAlphaMin, StpTexelsAlphaMax);
    }

    /// <summary>
    /// Writes one entry of a free quad. It does not use the core of the sprite (unit square and scale matrix): every field of
    /// the entry is assigned, so an entry reused from the pool keeps nothing of its previous use. The corners go into the
    /// vertex slots TR, BR, BL, TL so the index buffer {0, 1, 2, 0, 2, 3} draws the triangles (TR, BR, BL) and (TR, BL, TL):
    /// the TR-BL diagonal of the PS1 split.
    /// </summary>
    private void QueuePsxQuad(Texture2D texture, Rectangle sourceInTexture, Vector2 topLeft, Vector2 topRight, Vector2 bottomLeft,
        Vector2 bottomRight, Color color, float z, bool hasSortKey, in RenderSortKey2D sortKey, Rectangle scissorRectangle,
        SpriteBlendMode blendMode, float alphaMin, float alphaMax)
    {
        var center = (topLeft + topRight + bottomLeft + bottomRight) * 0.25f;

        var left = (sourceInTexture.Left + PsxQuadTexelShift) / texture.Width;
        var right = (sourceInTexture.Right + PsxQuadTexelShift) / texture.Width;
        var top = (sourceInTexture.Top + PsxQuadTexelShift) / texture.Height;
        var bottom = (sourceInTexture.Bottom + PsxQuadTexelShift) / texture.Height;

        GetSpriteDisplayData(out var spriteDisplayData);
        spriteDisplayData.TopLeft = new VertexPositionTexture(new Vector3(topRight - center, 0f), new Vector2(right, top));
        spriteDisplayData.TopRight = new VertexPositionTexture(new Vector3(bottomRight - center, 0f), new Vector2(right, bottom));
        spriteDisplayData.BottomRight = new VertexPositionTexture(new Vector3(bottomLeft - center, 0f), new Vector2(left, bottom));
        spriteDisplayData.BottomLeft = new VertexPositionTexture(new Vector3(topLeft - center, 0f), new Vector2(left, top));
        spriteDisplayData.Color = color;
        spriteDisplayData.Texture = texture;
        spriteDisplayData.WorldMatrix = Matrix.CreateTranslation(center.X, center.Y, z);
        spriteDisplayData.ScissorRectangle = scissorRectangle;
        spriteDisplayData.SortKey = sortKey;
        spriteDisplayData.HasSortKey = hasSortKey;
        spriteDisplayData.BlendMode = blendMode;
        spriteDisplayData.AlphaMin = alphaMin;
        spriteDisplayData.AlphaMax = alphaMax;
        spriteDisplayData.IgnoresDepth = false;
        spriteDisplayData.NoCull = true;
        spriteDisplayData.PsxQuad = true;
        spriteDisplayData.LayerRepeatIndex = -1;
        spriteDisplayData.LayerShift = Vector3.Zero;
        spriteDisplayData.FaceCamera = false;
        spriteDisplayData.ScreenTexelOwner = null;
        spriteDisplayData.TransitionMask = null;
        spriteDisplayData.SourceInTexture = sourceInTexture;
        spriteDisplayData.DrawOrder = 0;
        spriteDisplayData.Translucent = false;
        spriteDisplayData.ColorScale = 1f;
        spriteDisplayData.Submission = _spriteDatas.Count;
        _spriteDatas.Add(spriteDisplayData);
    }

    private Effect GetPsxQuadEffect()
    {
        return _psxQuadEffect ??= _game.Content.Load<Effect>(PsxQuadContentName);
    }

    /// <summary>
    /// The screen grid of a snapped entry (ADR-0301). An entry owned by a scene component is computed along its whole chain,
    /// and the camera's, in double precision, so that layers far from the origin of the world agree; any other owner from the
    /// world matrix of the entry. An entry drawn facing the camera (ADR-0452) is computed from its drawn matrix
    /// <paramref name="drawWorld"/>: the chain of its component does not carry the rotation it is drawn with. The grid of a
    /// repeated layer (ADR-0612) is the one of the copy its places are measured from.
    /// </summary>
    private bool TryComputeScreenGrid(in SpriteDisplayData entry, in Matrix drawWorld, CameraComponent camera, in Matrix view,
        in Matrix projection, in Matrix viewProjection, Viewport viewport, out Vector2 gridOrigin, out Vector2 gridTexelSize)
    {
        var copyShift = entry.LayerRepeatIndex >= 0 ? _layerRepeats[entry.LayerRepeatIndex].CopyShift : Vector3.Zero;
        if (entry.ScreenTexelOwner is SceneComponent owner && !entry.FaceCamera)
        {
            return ScreenTexelGrid.TryCompute(owner, in entry.QuadMatrix, entry.LayerShift + copyShift, camera, in view, in projection, viewport.Width, viewport.Height,
                entry.SourceInTexture.Width, entry.SourceInTexture.Height, out gridOrigin, out gridTexelSize);
        }

        var world = drawWorld;
        world.Translation += copyShift;
        return ScreenTexelGrid.TryCompute(in world, in viewProjection, viewport.Width, viewport.Height,
            entry.SourceInTexture.Width, entry.SourceInTexture.Height, out gridOrigin, out gridTexelSize);
    }

    /// <summary>The world rotation of the camera of <paramref name="view"/> (ADR-0452): the inverse of the view, without translation.</summary>
    internal static Matrix GetCameraRotation(in Matrix view)
    {
        var rotation = Matrix.Invert(view);
        rotation.Translation = Vector3.Zero;
        return rotation;
    }

    /// <summary>
    /// The drawn matrix of an entry that faces the camera (ADR-0452): its quad, scaled by <paramref name="scale"/>, turned by
    /// the world rotation of the camera, placed at <paramref name="position"/>. Godot's billboard keeps the scale the same way.
    /// </summary>
    internal static Matrix GetFaceCameraWorld(in Matrix quad, Vector3 scale, in Matrix cameraRotation, Vector3 position)
    {
        var world = Matrix.CreateScale(scale) * cameraRotation;
        world.Translation = position;
        return quad * world;
    }

    private Effect GetScreenTransitionMaskEffect()
    {
        if (_screenTransitionMaskEffect == null)
        {
            _screenTransitionMaskEffect = _game.Content.Load<Effect>(BuiltInShaderCatalog.ScreenTransitionMaskContentName);
            _screenTransitionMaskEffect.CurrentTechnique = _screenTransitionMaskEffect.Techniques[BuiltInShaderCatalog.ScreenTransitionMaskSpriteTechnique];
        }

        return _screenTransitionMaskEffect;
    }

    /// <summary>
    /// Draws one entry through its screen transition mask (ADR-0343). Same blend, depth, culling and scissor as the plain
    /// entry; the mask is read with linear filtering, so that a mask smaller than the view gives a smooth edge, and the
    /// point sampling of the sprites is set back after the draw. The blends that ignore alpha scale the colour by the cover.
    /// </summary>
    private static void DrawScreenTransitionMaskEntry(Effect effect, in SpriteDisplayData entry, in Matrix world, int index,
        GraphicsDevice graphicsDevice)
    {
        effect.Parameters["Texture"].SetValue(entry.Texture);
        effect.Parameters["Color"].SetValue(ToShaderColor(entry.Color, entry.ColorScale));
        effect.Parameters["World"].SetValue(world);
        effect.Parameters["Coverage"].SetValue(entry.MaskCoverage);
        effect.Parameters["Softness"].SetValue(entry.MaskSoftness);
        effect.Parameters["Invert"].SetValue(entry.MaskInvert ? 1f : 0f);
        effect.Parameters["ColorCover"].SetValue(ScalesColorByCover(entry.BlendMode) ? 1f : 0f);
        graphicsDevice.ScissorRectangle = entry.ScissorRectangle;
        graphicsDevice.SamplerStates[0] = SamplerState.LinearClamp;

        for (var j = 0; j < effect.CurrentTechnique.Passes.Count; j++)
        {
            effect.CurrentTechnique.Passes[j].Apply();
            graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, index * 4, 0, 2);
        }

        graphicsDevice.SamplerStates[0] = SamplerState.PointClamp;
    }

    /// <summary>
    /// True for the blend modes that ignore the alpha of what they draw (ADR-0343): a screen transition mask scales their
    /// colour by the cover, where it scales only the alpha of the others.
    /// </summary>
    public static bool ScalesColorByCover(SpriteBlendMode blendMode)
    {
        return blendMode == SpriteBlendMode.Additive || blendMode == SpriteBlendMode.Subtractive;
    }

    private Effect GetScreenTexelEffect()
    {
        return _screenTexelEffect ??= _game.Content.Load<Effect>(ScreenTexelSpriteContentName);
    }

    /// <summary>
    /// Draws one entry with the screen texel snap (ADR-0301): the effect picks the texel of each pixel from the grid of the
    /// entry on the screen. Same blend, depth, culling and scissor as the plain entry; only the effect differs.
    /// </summary>
    private static void DrawScreenTexelEntry(Effect effect, in SpriteDisplayData entry, in Matrix world, Vector2 gridOrigin,
        Vector2 gridTexelSize, int index, GraphicsDevice graphicsDevice)
    {
        var source = entry.SourceInTexture;
        effect.Parameters["Texture"].SetValue(entry.Texture);
        effect.Parameters["TextureSize"].SetValue(new Vector2(entry.Texture.Width, entry.Texture.Height));
        effect.Parameters["SourceRectangle"].SetValue(new Vector4(source.X, source.Y, source.Width, source.Height));
        effect.Parameters["GridOrigin"].SetValue(gridOrigin);
        effect.Parameters["GridTexelSize"].SetValue(gridTexelSize);
        effect.Parameters["Color"].SetValue(ToShaderColor(entry.Color, entry.ColorScale));
        effect.Parameters["World"].SetValue(world);
        effect.Parameters["AlphaWindow"].SetValue(new Vector2(entry.AlphaMin, entry.AlphaMax));
        graphicsDevice.ScissorRectangle = entry.ScissorRectangle;

        for (var j = 0; j < effect.CurrentTechnique.Passes.Count; j++)
        {
            effect.CurrentTechnique.Passes[j].Apply();
            graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, index * 4, 0, 2);
        }
    }

    private Effect GetLayerSpriteEffect()
    {
        return _layerSpriteEffect ??= _game.Content.Load<Effect>(LayerSpriteContentName);
    }

    /// <summary>
    /// Tells how far the sprite queued last is from its component, in the world, for its screen grid (ADR-0612); the world
    /// transform it was queued with holds that movement already.
    /// </summary>
    internal void SetLastSpriteLayerShift(Vector3 shift) => CollectionsMarshal.AsSpan(_spriteDatas)[^1].LayerShift = shift;

    /// <summary>
    /// Repeats the sprite queued last over the quad of <paramref name="repeat"/> (ADR-0612): one entry, whatever the number of
    /// copies. The entry keeps its place in the order, that of its placed copy.
    /// </summary>
    internal void RepeatLastSprite(in LayerRepeat repeat)
    {
        ref var entry = ref CollectionsMarshal.AsSpan(_spriteDatas)[^1];
        entry.LayerRepeatIndex = _layerRepeats.Count;
        entry.TopLeft.TextureCoordinate = repeat.From;
        entry.TopRight.TextureCoordinate = new Vector2(repeat.To.X, repeat.From.Y);
        entry.BottomRight.TextureCoordinate = repeat.To;
        entry.BottomLeft.TextureCoordinate = new Vector2(repeat.From.X, repeat.To.Y);
        _layerRepeats.Add(repeat);
    }

    /// <summary>
    /// Draws one repeated layer (ADR-0612): the effect brings each pixel into one copy of the image. Same blend, depth, culling
    /// and scissor as the plain entry.
    /// </summary>
    private void DrawLayerEntry(Effect effect, in SpriteDisplayData entry, Vector2 gridOrigin, Vector2 gridTexelSize, int index,
        GraphicsDevice graphicsDevice)
    {
        ref readonly var repeat = ref CollectionsMarshal.AsSpan(_layerRepeats)[entry.LayerRepeatIndex];
        var source = entry.SourceInTexture;
        effect.Parameters["Texture"].SetValue(entry.Texture);
        effect.Parameters["TextureSize"].SetValue(new Vector2(entry.Texture.Width, entry.Texture.Height));
        effect.Parameters["SourceRectangle"].SetValue(new Vector4(source.X, source.Y, source.Width, source.Height));
        effect.Parameters["Cell"].SetValue(repeat.Cell);
        effect.Parameters["GridOrigin"].SetValue(gridOrigin);
        effect.Parameters["GridTexelSize"].SetValue(gridTexelSize);
        effect.Parameters["Color"].SetValue(ToShaderColor(entry.Color, entry.ColorScale));
        effect.Parameters["World"].SetValue(repeat.World);
        effect.Parameters["AlphaWindow"].SetValue(new Vector2(entry.AlphaMin, entry.AlphaMax));
        graphicsDevice.ScissorRectangle = entry.ScissorRectangle;

        for (var j = 0; j < effect.CurrentTechnique.Passes.Count; j++)
        {
            effect.CurrentTechnique.Passes[j].Apply();
            graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, index * 4, 0, 2);
        }
    }

    // ADR-0301: a sprite that asks for the screen texel snap but has no screen grid (rotated about the view axis, tilted,
    // behind the camera) is drawn on the plain path; it is reported once per owner, not on every frame.
    private void WarnNoScreenGrid(object owner)
    {
        if (_screenTexelWarnedOwners.Add(owner))
        {
            var name = owner is ObjectBase named ? named.Name : owner.ToString();
            Logs.WriteWarning($"Sprite '{name}': screen_texel_snap is set but the sprite does not project to an axis-aligned rectangle with a constant texel size; it is drawn without the snap.");
        }
    }

    /// <summary>
    /// Frame parameters of the PsxQuad effect (ADR-0068): the view-projection, the half screen pixel the geometry is shifted by
    /// (right and down, in clip space) and the factor k, the screen pixels per world unit (PS1 pixel), read from the projection
    /// and the viewport (an integer under ADR-0048).
    /// </summary>
    private static void PosePsxQuadFrame(Effect effect, Matrix viewProjection, Matrix projection, GraphicsDevice graphicsDevice)
    {
        var viewport = graphicsDevice.Viewport;
        effect.Parameters["ViewProj"].SetValue(viewProjection);
        effect.Parameters["HalfPixel"].SetValue(new Vector2(1f / viewport.Width, -1f / viewport.Height));
        effect.Parameters["Scale"].SetValue(projection.M11 * viewport.Width * 0.5f);
    }

    /// <summary>
    /// The first and last texel a free quad may show (ADR-0455): the columns and rows of its window, the raw window of a mirrored
    /// axis starting one texel before its image (ADR-0068). An axis is mirrored when its first corner is to the right of, or
    /// below, its last one (world units, y up).
    /// </summary>
    internal static Vector4 ComputePsxQuadTexelBounds(Rectangle window, Vector3 topLeft, Vector3 topRight, Vector3 bottomLeft)
    {
        int left = window.Left + (topLeft.X > topRight.X ? 1 : 0);
        int top = window.Top + (topLeft.Y < bottomLeft.Y ? 1 : 0);
        // A window without a column or a row keeps its first one, the texel the PS1 reads.
        return new Vector4(left, top, left + Math.Max(window.Width - 1, 0), top + Math.Max(window.Height - 1, 0));
    }

    /// <summary>
    /// The texel rule of an upright quad (ADR-0455), one whose edges are parallel to the axes: its left and top edges, the texel
    /// coordinate there, and its change for one world unit to the right (x, y) and down (z, w). False for any other quad.
    /// </summary>
    internal static bool TryComputeUprightPsxQuad(Rectangle window, Vector3 topLeft, Vector3 topRight, Vector3 bottomLeft,
        Vector3 bottomRight, out Vector2 origin, out Vector2 texel, out Vector4 step)
    {
        var across = new Vector2(topRight.X - topLeft.X, topRight.Y - topLeft.Y);
        var down = new Vector2(bottomLeft.X - topLeft.X, bottomLeft.Y - topLeft.Y);
        bool parallelogram = topRight.X + bottomLeft.X == topLeft.X + bottomRight.X && topRight.Y + bottomLeft.Y == topLeft.Y + bottomRight.Y;
        bool upright = (across.Y == 0f && down.X == 0f) || (across.X == 0f && down.Y == 0f);
        origin = default;
        texel = default;
        step = default;
        if (!parallelogram || !upright || across == Vector2.Zero || down == Vector2.Zero)
        {
            return false;
        }

        Vector2 u = across * (window.Width / across.LengthSquared());
        Vector2 v = down * (window.Height / down.LengthSquared());
        origin = new Vector2(Math.Min(topLeft.X, bottomRight.X), Math.Max(topLeft.Y, bottomRight.Y));
        var fromTopLeft = new Vector2(origin.X - topLeft.X, origin.Y - topLeft.Y);
        texel = new Vector2(window.X + PsxQuadTexelShift + Vector2.Dot(u, fromTopLeft), window.Y + PsxQuadTexelShift + Vector2.Dot(v, fromTopLeft));
        step = new Vector4(u.X, v.X, -u.Y, -v.Y);
        return true;
    }

    private static void DrawPsxQuadEntry(Effect effect, in SpriteDisplayData entry, in Matrix world, int index, GraphicsDevice graphicsDevice)
    {
        effect.Parameters["Texture"].SetValue(entry.Texture);
        effect.Parameters["TextureSize"].SetValue(new Vector2(entry.Texture.Width, entry.Texture.Height));
        effect.Parameters["TexelBounds"].SetValue(ComputePsxQuadTexelBounds(entry.SourceInTexture,
            entry.BottomLeft.Position, entry.TopLeft.Position, entry.BottomRight.Position));
        bool upright = TryComputeUprightPsxQuad(entry.SourceInTexture, entry.BottomLeft.Position, entry.TopLeft.Position,
            entry.BottomRight.Position, entry.TopRight.Position, out Vector2 origin, out Vector2 texel, out Vector4 step);
        effect.Parameters["Upright"].SetValue(upright ? 1f : 0f);
        effect.Parameters["UprightOrigin"].SetValue(origin);
        effect.Parameters["UprightTexel"].SetValue(texel);
        effect.Parameters["UprightStep"].SetValue(step);
        effect.Parameters["Color"].SetValue(entry.Color.ToVector4());
        effect.Parameters["World"].SetValue(world);
        effect.Parameters["AlphaWindow"].SetValue(new Vector2(entry.AlphaMin, entry.AlphaMax));
        graphicsDevice.ScissorRectangle = entry.ScissorRectangle;

        for (var j = 0; j < effect.CurrentTechnique.Passes.Count; j++)
        {
            effect.CurrentTechnique.Passes[j].Apply();
            graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, index * 4, 0, 2);
        }
    }

    private static SpriteBlendMode GetPsxBlendMode(SpritePsxSemiTransparency mode)
    {
        return mode switch
        {
            SpritePsxSemiTransparency.Mode0 => SpriteBlendMode.AlphaBlend,
            SpritePsxSemiTransparency.Mode2 => SpriteBlendMode.Subtractive,
            _ => SpriteBlendMode.Additive
        };
    }

    private void DrawTurnedCollision(Collision2d collision2d, ShapeRectangle rectangle, Vector2 position, float z,
        Point origin, Vector2 scale, Color color)
    {
        Span<Vector2> corners = stackalloc Vector2[4];
        Collision2d.GetRectangleCorners(collision2d.LocalPosition.X - origin.X, collision2d.LocalPosition.Y - origin.Y,
            rectangle.Width, rectangle.Height, collision2d.Rotation, corners);
        for (var i = 0; i < corners.Length; i++)
        {
            var from = corners[i];
            var to = corners[(i + 1) % corners.Length];
            _line3dRendererComponent.AddLine(
                new Vector3(position.X + from.X * scale.X, position.Y - from.Y * scale.Y, z),
                new Vector3(position.X + to.X * scale.X, position.Y - to.Y * scale.Y, z), color);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void DrawCollision(Collision2d collision2d, Vector2 position, float z, Point origin, Vector2 scale)
    {
        var color = SpriteCollisionHelper.GetDebugColor(collision2d);

        switch (collision2d.Shape.Type)
        {
            case Shape2dType.Compound:
                break;
            case Shape2dType.Polygone:
                break;
            case Shape2dType.Rectangle:
                var rectangle = collision2d.Shape as ShapeRectangle;
                if (collision2d.Rotation != 0f)
                {
                    DrawTurnedCollision(collision2d, rectangle, position, z - 0.001f, origin, scale, color);
                    break;
                }

                _line3dRendererComponent.DrawRectangle(
                    position.X + (collision2d.LocalPosition.X - origin.X) * scale.X,
                    position.Y - (collision2d.LocalPosition.Y - origin.Y + rectangle.Height) * scale.Y,
                    rectangle.Width * scale.X,
                    rectangle.Height * scale.Y,
                    color,
                    z - 0.001f);
                break;
            case Shape2dType.Circle:
                break;
            case Shape2dType.Line:
                break;
            default:
                throw new ArgumentOutOfRangeException();
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void DrawSprite(Texture2D texture2d, Vector2 pos, float rot, Vector2 scale, Color color, float zOrder, SpriteEffects effects)
    {
        DrawSprite(texture2d, texture2d.Bounds, Point.Zero, pos, rot, scale, color, zOrder, effects, GraphicsDevice.ScissorRectangle);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void DrawSprite(Texture2D texture2d, Vector2 pos, float rot, Vector2 scale, Color color, float zOrder, SpriteEffects effects, Rectangle scissorRectangle)
    {
        DrawSprite(texture2d, texture2d.Bounds, Point.Zero, pos, rot, scale, color, zOrder, effects, scissorRectangle);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void DrawSprite(Texture2D texture2d, Rectangle sourceInTexture, Point origin, Vector2 position, float rotation,
        Vector2 scale, Color color, float z, SpriteEffects effects)
    {
        DrawSprite(texture2d, sourceInTexture, origin, position, rotation, scale, color, z, effects, GraphicsDevice.ScissorRectangle);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void DrawSprite(Texture2D texture2d, Rectangle sourceInTexture, Point origin, Vector2 position, float rotation,
        Vector2 scale, Color color, float z, SpriteEffects effects, Rectangle scissorRectangle)
    {
        DrawSprite(texture2d, sourceInTexture, origin, position, rotation, scale, color, z, effects, scissorRectangle, true);
    }

    /// <summary>
    /// Draws a raw texture sprite with no sort key, by the opaque path, ordered by <paramref name="z"/> like any sprite
    /// without a key (the larger z is drawn first). With <paramref name="ignoresDepth"/> the entry neither tests nor
    /// writes the depth buffer, so a sprite of a smaller z drawn after it is not rejected by the depth test (ADR-0130).
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void DrawSprite(Texture2D texture2d, Rectangle sourceInTexture, Point origin, Vector2 position, float rotation,
        Vector2 scale, Color color, float z, SpriteEffects effects, bool ignoresDepth)
    {
        DrawSprite(texture2d, sourceInTexture, origin, position, rotation, scale, color, z, effects,
            GraphicsDevice.ScissorRectangle, drawDebug: false, hasSortKey: false, RenderSortKey2D.Default,
            hasWorldTransform: false, worldTransform: default, blendMode: SpriteBlendMode.Opaque, ignoresDepth: ignoresDepth);
    }

    /// <summary>
    /// The overload of <paramref name="ignoresDepth"/> with a <paramref name="drawOrder"/> (ADR-0131): at equal z the smaller
    /// draw order is drawn first.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void DrawSprite(Texture2D texture2d, Rectangle sourceInTexture, Point origin, Vector2 position, float rotation,
        Vector2 scale, Color color, float z, SpriteEffects effects, bool ignoresDepth, int drawOrder)
    {
        DrawSprite(texture2d, sourceInTexture, origin, position, rotation, scale, color, z, effects,
            GraphicsDevice.ScissorRectangle, drawDebug: false, hasSortKey: false, RenderSortKey2D.Default,
            hasWorldTransform: false, worldTransform: default, blendMode: SpriteBlendMode.Opaque, ignoresDepth: ignoresDepth,
            drawOrder: drawOrder);
    }

    /// <summary>
    /// Draws a raw texture sprite with an explicit <see cref="RenderSortKey2D"/>, sorting it against
    /// every other keyed sprite in the scene instead of by depth. Used by non-<see cref="Sprite"/> asset
    /// sources (e.g. the tile map sorted overlay) that need the keyed sprite path.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void DrawSprite(Texture2D texture2d, Rectangle sourceInTexture, Point origin, Vector2 position, float rotation,
        Vector2 scale, Color color, float z, in RenderSortKey2D sortKey, SpriteEffects effects)
    {
        DrawSprite(texture2d, sourceInTexture, origin, position, rotation, scale, color, z, effects,
            GraphicsDevice.ScissorRectangle, drawDebug: false, hasSortKey: true, in sortKey);
    }

    /// <summary>
    /// Same as <see cref="DrawSprite(Texture2D,Rectangle,Point,Vector2,float,Vector2,Color,float,in RenderSortKey2D,SpriteEffects)"/>
    /// but with an explicit scissor rectangle instead of the device's current one, so callers that
    /// submit many sprites per frame (e.g. the tile map sorted overlay) do not have to read
    /// <see cref="GraphicsDevice"/> once per sprite.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void DrawSprite(Texture2D texture2d, Rectangle sourceInTexture, Point origin, Vector2 position, float rotation,
        Vector2 scale, Color color, float z, in RenderSortKey2D sortKey, SpriteEffects effects, Rectangle scissorRectangle)
    {
        DrawSprite(texture2d, sourceInTexture, origin, position, rotation, scale, color, z, effects,
            scissorRectangle, drawDebug: false, hasSortKey: true, in sortKey);
    }

    /// <summary>
    /// Same as <see cref="DrawSprite(Texture2D,Rectangle,Point,Vector2,float,Vector2,Color,float,in RenderSortKey2D,SpriteEffects)"/>
    /// but with an explicit <see cref="SpriteBlendMode"/> for the sorted draw loop's per-run blend state.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void DrawSprite(Texture2D texture2d, Rectangle sourceInTexture, Point origin, Vector2 position, float rotation,
        Vector2 scale, Color color, float z, in RenderSortKey2D sortKey, SpriteEffects effects, SpriteBlendMode blendMode)
    {
        DrawSprite(texture2d, sourceInTexture, origin, position, rotation, scale, color, z, effects,
            GraphicsDevice.ScissorRectangle, drawDebug: false, hasSortKey: true, in sortKey,
            hasWorldTransform: false, worldTransform: default, blendMode: blendMode);
    }

    /// <summary>
    /// Same as <see cref="DrawSprite(Texture2D,Rectangle,Point,Vector2,float,Vector2,Color,float,in RenderSortKey2D,SpriteEffects,Rectangle)"/>
    /// but with an explicit <see cref="SpriteBlendMode"/> for the sorted draw loop's per-run blend state,
    /// and an optional <paramref name="ignoresDepth"/> for a full-screen overlay that must cover every
    /// pixel regardless of what has already been drawn at that pixel's depth (ADR-0034).
    /// Defaults to <see langword="false"/> so every existing caller keeps testing/writing depth exactly
    /// as before this parameter existed.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void DrawSprite(Texture2D texture2d, Rectangle sourceInTexture, Point origin, Vector2 position, float rotation,
        Vector2 scale, Color color, float z, in RenderSortKey2D sortKey, SpriteEffects effects, Rectangle scissorRectangle, SpriteBlendMode blendMode, bool ignoresDepth = false)
    {
        DrawSprite(texture2d, sourceInTexture, origin, position, rotation, scale, color, z, effects,
            scissorRectangle, drawDebug: false, hasSortKey: true, in sortKey,
            hasWorldTransform: false, worldTransform: default, blendMode: blendMode, ignoresDepth: ignoresDepth);
    }

    /// <summary>
    /// Queues a veil of <paramref name="color"/> drawn through <paramref name="mask"/> (ADR-0343): the
    /// <see cref="ScreenTransitionMask.Source"/> of its texture is placed like the sprite of
    /// <see cref="DrawSprite(Texture2D,Rectangle,Point,Vector2,float,Vector2,Color,float,in RenderSortKey2D,SpriteEffects,Rectangle,SpriteBlendMode,bool)"/>
    /// at <paramref name="position"/> and <paramref name="scale"/>, without rotation, ignoring depth (ADR-0034), and each
    /// pixel shows the colour with its alpha times <see cref="ScreenTransitionMask.Cover"/> of the grey level of the mask
    /// (the colour too for <see cref="SpriteBlendMode.Additive"/> and <see cref="SpriteBlendMode.Subtractive"/>, which ignore
    /// alpha). The effect is loaded on the first such entry.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="mask"/> is null.</exception>
    /// <exception cref="ArgumentException">The mask has no texture.</exception>
    public void DrawScreenTransitionMask(ScreenTransitionMask mask, float coverage, float softness, bool invert, Vector2 position,
        Vector2 scale, Color color, float z, in RenderSortKey2D sortKey, Rectangle scissorRectangle, SpriteBlendMode blendMode)
    {
        ArgumentNullException.ThrowIfNull(mask);
        if (mask.Texture == null)
        {
            throw new ArgumentException("A screen transition mask without a texture cannot be drawn.", nameof(mask));
        }

        DrawSprite(mask.Texture, mask.Source, Point.Zero, position, 0f, scale, color, z, SpriteEffects.None,
            scissorRectangle, drawDebug: false, hasSortKey: true, in sortKey,
            hasWorldTransform: false, worldTransform: default, blendMode: blendMode, ignoresDepth: true);

        var entry = _spriteDatas[_spriteDatas.Count - 1];
        entry.TransitionMask = mask;
        entry.MaskCoverage = coverage;
        entry.MaskSoftness = softness;
        entry.MaskInvert = invert;
        _spriteDatas[_spriteDatas.Count - 1] = entry;
    }

    /// <summary>
    /// Draws a raw texture with a PSX semi-transparency mode (ADR-0051, extended to the background layers: the quads of
    /// <see cref="ScrollingLayerComponent"/> and the cells of <see cref="CellularLayerComponent"/>). <see cref="SpritePsxSemiTransparency.None"/>
    /// queues one opaque entry on the neutral window, like the overload without a mode; any other mode queues two entries of the same
    /// sort key and z on two disjoint raw-alpha windows: the opaque texels with the opaque state, then the STP texels with the state
    /// of the mode (<see cref="SpritePsxSemiTransparency.Mode3"/> draws them with the colour (64, 64, 64) instead of
    /// <paramref name="color"/>). Not redirected from the <see cref="Sprite"/> overloads, which keep their debug drawing.
    /// </summary>
    internal void DrawSprite(Texture2D texture2d, Rectangle sourceInTexture, Point origin, Vector2 position, float rotation,
        Vector2 scale, Color color, float z, in RenderSortKey2D sortKey, SpriteEffects effects, Rectangle scissorRectangle,
        SpritePsxSemiTransparency psxSemiTransparency)
    {
        if (psxSemiTransparency == SpritePsxSemiTransparency.None)
        {
            DrawSprite(texture2d, sourceInTexture, origin, position, rotation, scale, color, z, in sortKey, effects, scissorRectangle);
            return;
        }

        var stpColor = psxSemiTransparency == SpritePsxSemiTransparency.Mode3 ? Mode3FrontColor : color;

        DrawSprite(texture2d, sourceInTexture, origin, position, rotation, scale, color, z, effects, scissorRectangle,
            false, true, sortKey, hasWorldTransform: false, worldTransform: default,
            blendMode: SpriteBlendMode.Opaque, alphaMin: OpaqueTexelsAlphaMin, alphaMax: OpaqueTexelsAlphaMax);
        DrawSprite(texture2d, sourceInTexture, origin, position, rotation, scale, stpColor, z, effects, scissorRectangle,
            false, true, sortKey, hasWorldTransform: false, worldTransform: default,
            blendMode: GetPsxBlendMode(psxSemiTransparency), alphaMin: StpTexelsAlphaMin, alphaMax: StpTexelsAlphaMax);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void DrawSprite(Texture2D texture2d, Rectangle sourceInTexture, Point origin, Vector2 position, float rotation,
        Vector2 scale, Color color, float z, SpriteEffects effects, Rectangle scissorRectangle, bool drawDebug)
    {
        DrawSprite(texture2d, sourceInTexture, origin, position, rotation, scale, color, z, effects, scissorRectangle, drawDebug, false, RenderSortKey2D.Default);
    }

    /// <summary>
    /// Draws a sprite whose quad is expressed in a local space, then transformed by <paramref name="worldTransform"/>.
    /// Used by world-space objects (tile maps) that carry a full world matrix including rotation.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void DrawSprite(Texture2D texture2d, Rectangle sourceInTexture, Point origin, Vector2 position, float rotation,
        Vector2 scale, Color color, float z, SpriteEffects effects, in Matrix worldTransform)
    {
        DrawSprite(texture2d, sourceInTexture, origin, position, rotation, scale, color, z, effects,
            GraphicsDevice.ScissorRectangle, drawDebug: false, hasSortKey: false, RenderSortKey2D.Default,
            hasWorldTransform: true, in worldTransform);
    }

    /// <summary>
    /// Queues a sprite placed by a world transform alone (ADR-0151): its quad, sized by its source rectangle and placed by
    /// its origin, is transformed by <paramref name="worldTransform"/>, rotation included. No sort key: the entry is
    /// ordered by the z of the transform, then by <paramref name="drawOrder"/> (ADR-0131).
    /// </summary>
    public void DrawSprite(Sprite sprite, in Matrix worldTransform, Color color, SpriteBlendMode blendMode, int drawOrder,
        Rectangle scissorRectangle, bool drawDebug)
    {
        DrawSprite(sprite, in worldTransform, color, blendMode, drawOrder, translucent: false, scissorRectangle, drawDebug);
    }

    /// <summary>
    /// The overload placed by a world transform alone (ADR-0151) and ordered by its z then its <paramref name="drawOrder"/>
    /// (ADR-0131), for a sprite that may be <paramref name="translucent"/> (ADR-0170): such an entry is drawn after every
    /// entry without a sort key that is not, the farthest first, testing depth without writing it.
    /// </summary>
    public void DrawSprite(Sprite sprite, in Matrix worldTransform, Color color, SpriteBlendMode blendMode, int drawOrder,
        bool translucent, Rectangle scissorRectangle, bool drawDebug)
    {
        DrawSprite(sprite, in worldTransform, color, 1f, blendMode, drawOrder, translucent, scissorRectangle, drawDebug);
    }

    /// <summary>
    /// The overload placed by a world transform alone and ordered by its z then its <paramref name="drawOrder"/>, whose
    /// colour is scaled by <paramref name="colorScale"/> (ADR-0171): the red, green and blue channels of
    /// <paramref name="color"/> are multiplied by it on the shader, so a factor above 1 brightens the texture beyond its own
    /// colour. The result saturates in the render target.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="colorScale"/> is NaN or outside 0..2.</exception>
    public void DrawSprite(Sprite sprite, in Matrix worldTransform, Color color, float colorScale, SpriteBlendMode blendMode,
        int drawOrder, bool translucent, Rectangle scissorRectangle, bool drawDebug)
    {
        DrawSprite(sprite, in worldTransform, color, colorScale, blendMode, drawOrder, translucent, scissorRectangle, drawDebug,
            screenTexelOwner: null);
    }

    /// <summary>
    /// The overload above, drawn with the screen texel snap (ADR-0301) when <paramref name="screenTexelOwner"/> is not null:
    /// the texel of each pixel is chosen from the grid of the sprite on the screen. The owner names the sprite in the warning
    /// given once when it has no screen grid.
    /// </summary>
    internal void DrawSprite(Sprite sprite, in Matrix worldTransform, Color color, float colorScale, SpriteBlendMode blendMode,
        int drawOrder, bool translucent, Rectangle scissorRectangle, bool drawDebug, object screenTexelOwner)
    {
        DrawSprite(sprite, in worldTransform, color, colorScale, blendMode, drawOrder, translucent, scissorRectangle, drawDebug,
            screenTexelOwner, faceCamera: false);
    }

    /// <summary>
    /// The overload above, drawn facing the camera of each view (ADR-0452) when <paramref name="faceCamera"/> is true: at the
    /// flush the rotation of <paramref name="worldTransform"/> is replaced by the world rotation of the camera of the view; its
    /// translation and the lengths of its axes are kept. A matrix does not say which axis a mirror was given on:
    /// <paramref name="faceCameraMirrorX"/> and <paramref name="faceCameraMirrorY"/> say it, and the caller sets
    /// <see cref="SubmissionTwoSided"/> when only one of them is true.
    /// </summary>
    internal void DrawSprite(Sprite sprite, in Matrix worldTransform, Color color, float colorScale, SpriteBlendMode blendMode,
        int drawOrder, bool translucent, Rectangle scissorRectangle, bool drawDebug, object screenTexelOwner, bool faceCamera,
        bool faceCameraMirrorX = false, bool faceCameraMirrorY = false)
    {
        ValidateColorScale(colorScale);
        DrawSprite(sprite.Texture.Resource, sprite.SpriteData.PositionInTexture, sprite.SpriteData.Origin, Vector2.Zero, 0f, Vector2.One,
            color, 0f, SpriteEffects.None, scissorRectangle, drawDebug, hasSortKey: false, RenderSortKey2D.Default,
            hasWorldTransform: true, in worldTransform, blendMode: blendMode, drawOrder: drawOrder, translucent: translucent,
            colorScale: colorScale, screenTexelOwner: screenTexelOwner, faceCamera: faceCamera,
            faceCameraMirrorX: faceCameraMirrorX, faceCameraMirrorY: faceCameraMirrorY);

        if (drawDebug && IsDrawCollisionsEnabled)
        {
            DrawCollisions(sprite.SpriteData, in worldTransform);
        }
    }

    /// <summary>
    /// The overload placed by a world transform alone (ADR-0151), ordered by <paramref name="sortKey"/>.
    /// </summary>
    public void DrawSprite(Sprite sprite, in Matrix worldTransform, Color color, in RenderSortKey2D sortKey, SpriteBlendMode blendMode,
        Rectangle scissorRectangle, bool drawDebug)
    {
        DrawSprite(sprite, in worldTransform, color, 1f, in sortKey, blendMode, scissorRectangle, drawDebug);
    }

    /// <summary>
    /// The overload placed by a world transform alone, ordered by <paramref name="sortKey"/>, whose colour is scaled by
    /// <paramref name="colorScale"/> (ADR-0171).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="colorScale"/> is NaN or outside 0..2.</exception>
    public void DrawSprite(Sprite sprite, in Matrix worldTransform, Color color, float colorScale, in RenderSortKey2D sortKey,
        SpriteBlendMode blendMode, Rectangle scissorRectangle, bool drawDebug)
    {
        DrawSprite(sprite, in worldTransform, color, colorScale, in sortKey, blendMode, scissorRectangle, drawDebug, screenTexelOwner: null);
    }

    /// <summary>
    /// The overload above, drawn with the screen texel snap (ADR-0301) when <paramref name="screenTexelOwner"/> is not null.
    /// </summary>
    internal void DrawSprite(Sprite sprite, in Matrix worldTransform, Color color, float colorScale, in RenderSortKey2D sortKey,
        SpriteBlendMode blendMode, Rectangle scissorRectangle, bool drawDebug, object screenTexelOwner)
    {
        DrawSprite(sprite, in worldTransform, color, colorScale, in sortKey, blendMode, scissorRectangle, drawDebug, screenTexelOwner,
            faceCamera: false);
    }

    /// <summary>
    /// The overload above, drawn facing the camera of each view (ADR-0452) when <paramref name="faceCamera"/> is true. A
    /// <paramref name="translucent"/> entry keeps the place of its key and tests depth without writing it (ADR-0571).
    /// </summary>
    internal void DrawSprite(Sprite sprite, in Matrix worldTransform, Color color, float colorScale, in RenderSortKey2D sortKey,
        SpriteBlendMode blendMode, Rectangle scissorRectangle, bool drawDebug, object screenTexelOwner, bool faceCamera,
        bool faceCameraMirrorX = false, bool faceCameraMirrorY = false, bool translucent = false)
    {
        ValidateColorScale(colorScale);
        DrawSprite(sprite.Texture.Resource, sprite.SpriteData.PositionInTexture, sprite.SpriteData.Origin, Vector2.Zero, 0f, Vector2.One,
            color, 0f, SpriteEffects.None, scissorRectangle, drawDebug, hasSortKey: true, in sortKey,
            hasWorldTransform: true, in worldTransform, blendMode: blendMode, translucent: translucent, colorScale: colorScale,
            screenTexelOwner: screenTexelOwner,
            faceCamera: faceCamera, faceCameraMirrorX: faceCameraMirrorX, faceCameraMirrorY: faceCameraMirrorY);

        if (drawDebug && IsDrawCollisionsEnabled)
        {
            DrawCollisions(sprite.SpriteData, in worldTransform);
        }
    }

    /// <summary>Smallest colour factor a sprite accepts (ADR-0171).</summary>
    public const float MinColorScale = 0f;

    /// <summary>Largest colour factor a sprite accepts (ADR-0171): twice the colour, as a hardware blend of texture × colour / 128.</summary>
    public const float MaxColorScale = 2f;

    /// <summary>True when <paramref name="colorScale"/> is a number from <see cref="MinColorScale"/> to <see cref="MaxColorScale"/>.</summary>
    public static bool IsValidColorScale(float colorScale)
    {
        return colorScale >= MinColorScale && colorScale <= MaxColorScale;
    }

    private static void ValidateColorScale(float colorScale)
    {
        if (!IsValidColorScale(colorScale))
        {
            throw new ArgumentOutOfRangeException(nameof(colorScale), colorScale, "The colour scale must be a number from 0 to 2.");
        }
    }

    /// <summary>The value posed on the <c>Color</c> parameter of the sprite shader: the colour, its red, green and blue scaled.</summary>
    internal static Vector4 ToShaderColor(Color color, float colorScale)
    {
        Vector4 value = color.ToVector4();
        return new Vector4(value.X * colorScale, value.Y * colorScale, value.Z * colorScale, value.W);
    }

    //  A rectangle is drawn as the box of its body: its place, its axes and its mirrors come from the matrix the sprite is
    //  drawn with.
    private void DrawCollisions(SpriteData spriteData, in Matrix worldTransform)
    {
        Vector2 scale = GetAxisScale(in worldTransform);
        var origin = spriteData.Origin;
        Span<Vector3> corners = stackalloc Vector3[4];
        foreach (var collision2d in spriteData.CollisionShapes)
        {
            if (collision2d.Shape is not ShapeRectangle rectangle
                || !SpriteCollisionHelper.TryGetTurnedBox(in worldTransform, new Vector3(scale, 1f), collision2d.Rotation,
                    out var axes, out var boxScale))
            {
                //  A flat transform gives no axes.
                DrawCollision(collision2d, new Vector2(worldTransform.M41, worldTransform.M42), worldTransform.M43, origin, scale);
                continue;
            }

            var center = Vector3.Transform(new Vector3(
                collision2d.LocalPosition.X - origin.X + rectangle.Width / 2f,
                -(collision2d.LocalPosition.Y - origin.Y + rectangle.Height / 2f),
                0f), worldTransform);
            center.Z -= 0.001f;
            var right = axes.Right * (rectangle.Width / 2f * boxScale.X);
            var up = axes.Up * (rectangle.Height / 2f * boxScale.Y);
            corners[0] = center - right + up;
            corners[1] = center + right + up;
            corners[2] = center + right - up;
            corners[3] = center - right - up;

            var color = SpriteCollisionHelper.GetDebugColor(collision2d);
            for (var i = 0; i < corners.Length; i++)
            {
                _line3dRendererComponent.AddLine(corners[i], corners[(i + 1) % corners.Length], color);
            }
        }
    }

    //  The lengths of the x, y and z axes of a transform: its scale, without its sign (ADR-0452).
    private static Vector3 GetAxisScale3(in Matrix transform)
    {
        return new Vector3(
            MathF.Sqrt(transform.M11 * transform.M11 + transform.M12 * transform.M12 + transform.M13 * transform.M13),
            MathF.Sqrt(transform.M21 * transform.M21 + transform.M22 * transform.M22 + transform.M23 * transform.M23),
            MathF.Sqrt(transform.M31 * transform.M31 + transform.M32 * transform.M32 + transform.M33 * transform.M33));
    }

    //  The lengths of the x and y axes of a transform: its scale, without its sign.
    private static Vector2 GetAxisScale(in Matrix transform)
    {
        return new Vector2(
            MathF.Sqrt(transform.M11 * transform.M11 + transform.M12 * transform.M12 + transform.M13 * transform.M13),
            MathF.Sqrt(transform.M21 * transform.M21 + transform.M22 * transform.M22 + transform.M23 * transform.M23));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void DrawSprite(Texture2D texture2d, Rectangle sourceInTexture, Point origin, Vector2 position, float rotation,
        Vector2 scale, Color color, float z, SpriteEffects effects, Rectangle scissorRectangle, bool drawDebug, bool hasSortKey, in RenderSortKey2D sortKey,
        bool hasWorldTransform = false, in Matrix worldTransform = default, SpriteBlendMode blendMode = SpriteBlendMode.Opaque, bool ignoresDepth = false,
        float alphaMin = NeutralAlphaMin, float alphaMax = NeutralAlphaMax, int drawOrder = 0, bool translucent = false,
        float colorScale = 1f, object screenTexelOwner = null, bool faceCamera = false,
        bool faceCameraMirrorX = false, bool faceCameraMirrorY = false)
    {
        if (texture2d == null)
        {
            throw new ArgumentNullException(nameof(texture2d));
        }

        if (texture2d.IsDisposed)
        {
            throw new ArgumentException($"{nameof(texture2d)} is disposed");
        }

        bool flipHorizontally = (effects & SpriteEffects.FlipHorizontally) != 0;
        bool flipVertically = (effects & SpriteEffects.FlipVertically) != 0;

        var uvTopLeft = new Vector2(flipHorizontally ? sourceInTexture.Right : sourceInTexture.Left, flipVertically ? sourceInTexture.Bottom : sourceInTexture.Top);
        var uvTopRight = new Vector2(flipHorizontally ? sourceInTexture.Left : sourceInTexture.Right, flipVertically ? sourceInTexture.Bottom : sourceInTexture.Top);
        var uvBottomRight = new Vector2(flipHorizontally ? sourceInTexture.Left : sourceInTexture.Right, flipVertically ? sourceInTexture.Top : sourceInTexture.Bottom);
        var uvBottomLeft = new Vector2(flipHorizontally ? sourceInTexture.Right : sourceInTexture.Left, flipVertically ? sourceInTexture.Top : sourceInTexture.Bottom);

        var textureSize = new Vector2(texture2d.Width, texture2d.Height);
        uvTopLeft /= textureSize;
        uvTopRight /= textureSize;
        uvBottomRight /= textureSize;
        uvBottomLeft /= textureSize;

        GetSpriteDisplayData(out var spriteDisplayData);
        spriteDisplayData.TopLeft = new(_vertexTopLeft, uvTopLeft);
        spriteDisplayData.TopRight = new(_vertexTopRight, uvTopRight);
        spriteDisplayData.BottomRight = new(_vertexBottomRight, uvBottomRight);
        spriteDisplayData.BottomLeft = new(_vertexBottomLeft, uvBottomLeft);
        spriteDisplayData.Texture = texture2d;
        spriteDisplayData.Color = color;
        spriteDisplayData.WorldMatrix = MatrixExtensions.Transformation(
            new Vector3(scale.X * sourceInTexture.Width, scale.Y * sourceInTexture.Height, 1.0f),
            Quaternion.CreateFromAxisAngle(Vector3.UnitZ, rotation),
            new Vector3(
                position.X - origin.X * scale.X + (sourceInTexture.Width / 2f) * scale.X,
                position.Y + origin.Y * scale.Y - (sourceInTexture.Height / 2f) * scale.Y,
                z));
        spriteDisplayData.QuadMatrix = spriteDisplayData.WorldMatrix;
        if (hasWorldTransform)
        {
            spriteDisplayData.WorldMatrix *= worldTransform;
        }

        spriteDisplayData.ScissorRectangle = scissorRectangle;
            spriteDisplayData.SortKey = sortKey;
            spriteDisplayData.HasSortKey = hasSortKey;
            spriteDisplayData.BlendMode = blendMode;
            spriteDisplayData.IgnoresDepth = ignoresDepth;
        spriteDisplayData.AlphaMin = alphaMin;
        spriteDisplayData.AlphaMax = alphaMax;
        spriteDisplayData.NoCull = SubmissionTwoSided;
        spriteDisplayData.PsxQuad = false;
        spriteDisplayData.LayerRepeatIndex = -1;
        spriteDisplayData.LayerShift = Vector3.Zero;
        spriteDisplayData.DrawOrder = drawOrder;
        spriteDisplayData.Translucent = translucent;
        spriteDisplayData.ColorScale = colorScale;
        spriteDisplayData.ScreenTexelOwner = screenTexelOwner;
        spriteDisplayData.TransitionMask = null;
        spriteDisplayData.SourceInTexture = sourceInTexture;
        spriteDisplayData.FaceCamera = faceCamera && hasWorldTransform;
        var faceCameraScale = spriteDisplayData.FaceCamera ? GetAxisScale3(in worldTransform) : Vector3.One;
        if (spriteDisplayData.FaceCamera)
        {
            faceCameraScale.X = faceCameraMirrorX ? -faceCameraScale.X : faceCameraScale.X;
            faceCameraScale.Y = faceCameraMirrorY ? -faceCameraScale.Y : faceCameraScale.Y;
        }

        spriteDisplayData.FaceCameraScale = faceCameraScale;
        spriteDisplayData.FaceCameraPosition = spriteDisplayData.FaceCamera ? worldTransform.Translation : Vector3.Zero;
        spriteDisplayData.Submission = _spriteDatas.Count;
        _spriteDatas.Add(spriteDisplayData);

        if (drawDebug)
        {
            //  Under a world transform the size of the debug shapes is the one the transform gives (ADR-0151).
            Vector2 debugScale = hasWorldTransform ? scale * GetAxisScale(in worldTransform) : scale;
            DrawDebug(spriteDisplayData.WorldMatrix.Translation, debugScale, origin.ToVector2(), texture2d, sourceInTexture);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void GetSpriteDisplayData(out SpriteDisplayData spriteDisplayData)
    {
        spriteDisplayData = _freeSpriteDatas.Count > 0 ? _freeSpriteDatas.Pop() : new SpriteDisplayData();
    }

    /// <inheritdoc/>
    void IIsolatedSubmissions.BeginIsolatedSubmissions()
    {
        if (_submissionsIsolated)
        {
            throw new InvalidOperationException("The submissions of this renderer are already isolated.");
        }

        _submissionsIsolated = true;
        SwapAsideSubmissions();
    }

    /// <inheritdoc/>
    void IIsolatedSubmissions.EndIsolatedSubmissions()
    {
        Clear();
        SwapAsideSubmissions();
        _submissionsIsolated = false;
    }

    private void SwapAsideSubmissions()
    {
        (_spriteDatas, _asideSpriteDatas) = (_asideSpriteDatas, _spriteDatas);
        (_layerRepeats, _asideLayerRepeats) = (_asideLayerRepeats, _layerRepeats);

        // The vertex buffer holds the other queue: it is filled again before the next draw, even with the same number of entries.
        _filledEntryCount = -1;
    }

    private void Clear()
    {
        foreach (var line in _spriteDatas)
        {
            _freeSpriteDatas.Push(line);
        }

        _spriteDatas.Clear();
        _layerRepeats.Clear();
        _filledEntryCount = -1;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            lock (this)
            {
                Game.RemoveGameComponent<SpriteRendererComponent>();
            }
        }

        base.Dispose(disposing);
    }
}