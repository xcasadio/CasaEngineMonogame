using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Scene.Interpolation;
using GameWorld = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Framework.Rendering.ScreenEffects;

/// <summary>
/// Engine-side screen fade/tint logic: a single colour overlay over the viewport, or over a band of it anchored to an edge
/// (a wipe), with an optional ramp toward a target colour. Next to that main overlay, it holds any number of independent
/// <see cref="ScreenVeil"/> (ADR-0434 D6), which none of the members of the overlay changes.
/// </summary>
/// <remarks>
/// The overlay is deliberately free of any MonoGame type, including <c>Color</c> and <c>Game</c>: this is what
/// makes the ramp behaviour unit testable, exactly like <see cref="Audio.AudioService"/>.
/// <see cref="Application.Components.ScreenEffectComponent"/> is the thin component that drives it
/// from the game loop and submits the overlay quad.
/// This service is a plain mechanism: it knows nothing about the PSX fidelity rules (16.16 fixed
/// point, channel swap, truncating division, persistence lock, tick-vs-frame cadence...). Those
/// stay in the game DLL, which computes its own colour machines and pushes the result here every
/// frame via <see cref="SetOverlay"/> or the <see cref="StartFade"/> convenience.
/// </remarks>
public sealed class ScreenEffectService
{
    private bool _isFading;
    private byte _fadeFromR;
    private byte _fadeFromG;
    private byte _fadeFromB;
    private byte _fadeFromA;
    private byte _fadeToR;
    private byte _fadeToG;
    private byte _fadeToB;
    private byte _fadeToA;
    // The ramp in seconds: the elapsed time is kept in double precision and the ramp ends within a microsecond of its
    // duration (ADR-0392), as a WaitForSeconds of the same duration does.
    private const double FadeCompletionEpsilon = 0.000001d;
    private float _fadeDuration;
    private double _fadeElapsed;
    private float _coverageFrom = 1f;
    private float _coverageTo = 1f;
    private readonly List<ScreenVeil> _veils = [];

    /// <summary>The independent veils, in the order they were added.</summary>
    public IReadOnlyList<ScreenVeil> Veils => _veils;

    /// <summary>
    /// Adds a veil over the views of <paramref name="world"/>, until <see cref="RemoveVeil"/> or until the world is cleared. It has
    /// no opacity yet, so it draws nothing before its values are set. The main overlay does not change.
    /// </summary>
    /// <param name="world">The world whose views the veil covers.</param>
    /// <param name="renderClock">
    /// The clock of the logic that sets the veil, when its entities are drawn interpolated (ADR-0350): the veil of a step is then
    /// drawn with the poses of that step. Null to draw the veil as soon as it is set.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    public ScreenVeil AddVeil(GameWorld world, RenderInterpolationClock renderClock = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        var veil = new ScreenVeil(world, renderClock);
        _veils.Add(veil);
        return veil;
    }

    /// <summary>Removes a veil at once. False, without effect, for null and for a veil this service does not hold any more.</summary>
    public bool RemoveVeil(ScreenVeil veil)
    {
        if (veil == null || !_veils.Remove(veil))
        {
            return false;
        }

        veil.Release();
        return true;
    }

    /// <summary>Removes the veils of <paramref name="world"/>, which is being cleared.</summary>
    internal void RemoveVeilsOf(GameWorld world)
    {
        for (int index = _veils.Count - 1; index >= 0; index--)
        {
            if (ReferenceEquals(_veils[index].World, world))
            {
                RemoveVeil(_veils[index]);
            }
        }
    }

    /// <summary>False when no overlay should be submitted this frame.</summary>
    public bool Active { get; private set; }

    public byte R { get; private set; }

    public byte G { get; private set; }

    public byte B { get; private set; }

    /// <summary>
    /// Overlay opacity. Defaults to 255 (fully opaque), the colour-only behaviour every existing
    /// consumer already gets: an overlay set through the R/G/B-only <see cref="SetOverlay"/> or
    /// <see cref="StartFade"/> overloads paints the same opaque quad as before this channel existed.
    /// A modern alpha fade sets this below 255 with <see cref="SpriteBlendMode.AlphaBlend"/> so the
    /// overlay blends toward the scene instead of only being reachable through
    /// <see cref="SpriteBlendMode.Additive"/> or <see cref="SpriteBlendMode.Subtractive"/> colour
    /// math.
    /// </summary>
    public byte A { get; private set; } = 255;

    /// <summary>Blend mode the overlay quad is drawn with while <see cref="Active"/>.</summary>
    public SpriteBlendMode Blend { get; private set; }

    /// <summary>True while a ramp started by <see cref="StartFade"/> has not yet reached its target. A pose (<c>PoseFade</c>) is not a ramp.</summary>
    public bool IsFading => _isFading;

    /// <summary>
    /// A number that changes each time the overlay is set or a ramp is started or cancelled: every call of
    /// <see cref="StartFade(byte,byte,byte,byte,byte,byte,byte,byte,float,SpriteBlendMode)"/>,
    /// <see cref="PoseFade(byte,byte,byte,byte,byte,byte,byte,byte,float,SpriteBlendMode)"/>,
    /// <see cref="SetOverlay(byte,byte,byte,byte,SpriteBlendMode)"/> and <see cref="Clear"/>, of any overload, increments it
    /// (ADR-0340). A caller that noted it when it started a ramp knows the ramp is still its own while it has not changed:
    /// the ramp is over when <see cref="IsFading"/> is false, or replaced when this number changed.
    /// </summary>
    public int RampSerial { get; private set; }

    /// <summary>
    /// Where the overlay draws relative to the composed UI. Defaults to
    /// <see cref="ScreenEffectLayer.BelowUI"/>, the behaviour every existing consumer already gets,
    /// so setting this has no effect until something reads it (decision D1 of the above-UI screen
    /// effect plan). This is a rendering setting, not fade state: <see cref="Clear"/> deliberately
    /// leaves it untouched, exactly as it already leaves <see cref="R"/>/<see cref="G"/>/
    /// <see cref="B"/>/<see cref="A"/> untouched.
    /// </summary>
    public ScreenEffectLayer Layer { get; set; } = ScreenEffectLayer.BelowUI;

    /// <summary>
    /// The explicit order of the overlay among the screen-space layers of the active view (ADR-0391), or null (the default)
    /// for the order that follows from <see cref="Layer"/>: <see cref="ScreenEffectLayer.BelowUI"/> is a screen-space layer at
    /// <c>ScreenLayerOrder.Veil</c> (100) under a camera that is not 2D, and keeps its world quad under a 2D camera while every
    /// other screen-space layer of the view is above 100; <see cref="ScreenEffectLayer.AboveUI"/> draws after the interface.
    /// When set, the overlay is a screen-space layer at this order under any camera, whatever <see cref="Layer"/>: the
    /// explicit order wins. A rendering setting like <see cref="Layer"/>: <see cref="Clear"/> leaves it untouched.
    /// </summary>
    public int? SortOrder { get; set; }

    /// <summary>
    /// Part of the view the overlay covers, from 0 (nothing) to 1 (the whole view, the default),
    /// anchored to <see cref="WipeEdge"/>. Only the wipe overload of
    /// <see cref="StartFade(byte,byte,byte,byte,byte,byte,byte,byte,float,SpriteBlendMode,ScreenWipeEdge,float,float)"/>
    /// sets it below 1; every other way of setting the overlay resets it to 1.
    /// </summary>
    public float Coverage { get; private set; } = 1f;

    /// <summary>The edge of the view the covered part is anchored to. Meaningless while <see cref="Coverage"/> is 1 or a <see cref="Mask"/> is set.</summary>
    public ScreenWipeEdge WipeEdge { get; private set; } = ScreenWipeEdge.Left;

    /// <summary>
    /// The mask the overlay covers the view through, or null (ADR-0343). Set only by the mask overload of
    /// <see cref="StartFade(byte,byte,byte,byte,byte,byte,byte,byte,float,SpriteBlendMode,ScreenTransitionMask,float,float,float,bool)"/>;
    /// every other way of setting the overlay, and <see cref="Clear"/>, removes it. While it is set, the overlay is stretched
    /// over the whole view and <see cref="Coverage"/> is the advance of the mask: each pixel shows the overlay alpha times
    /// <see cref="ScreenTransitionMask.Cover"/>. A mask ramp that arrives at a coverage of 1 removes the mask: the whole view is
    /// covered, which the plain overlay draws without the texture. The service does not own the texture of the mask.
    /// </summary>
    public ScreenTransitionMask Mask { get; private set; }

    /// <summary>The width of the soft edge of <see cref="Mask"/>, in grey levels from 0 to 1.</summary>
    public float MaskSoftness { get; private set; }

    /// <summary>True when <see cref="Mask"/> covers its lighter pixels first.</summary>
    public bool MaskInvert { get; private set; }

    /// <summary>
    /// The rectangle of a <paramref name="width"/> by <paramref name="height"/> view the overlay
    /// covers, in pixels, with x to the right and y down from the top-left corner. Its extent along
    /// the swept axis is <see cref="Coverage"/> times the view size, rounded to the nearest pixel, and
    /// it touches <see cref="WipeEdge"/>. Returns false, with an empty rectangle, when it covers nothing. While a
    /// <see cref="Mask"/> is set, the rectangle is the whole view: the mask decides which pixels show the overlay.
    /// </summary>
    public bool GetCoveredArea(int width, int height, out int x, out int y, out int coveredWidth, out int coveredHeight)
    {
        x = 0;
        y = 0;
        coveredWidth = Math.Max(width, 0);
        coveredHeight = Math.Max(height, 0);

        if (Coverage < 1f && Mask == null)
        {
            switch (WipeEdge)
            {
                case ScreenWipeEdge.Left:
                    coveredWidth = Extent(coveredWidth);
                    break;
                case ScreenWipeEdge.Right:
                    var right = Extent(coveredWidth);
                    x = coveredWidth - right;
                    coveredWidth = right;
                    break;
                case ScreenWipeEdge.Top:
                    coveredHeight = Extent(coveredHeight);
                    break;
                case ScreenWipeEdge.Bottom:
                    var bottom = Extent(coveredHeight);
                    y = coveredHeight - bottom;
                    coveredHeight = bottom;
                    break;
            }
        }

        if (coveredWidth > 0 && coveredHeight > 0)
        {
            return true;
        }

        x = 0;
        y = 0;
        coveredWidth = 0;
        coveredHeight = 0;
        return false;
    }

    private int Extent(int size)
    {
        return (int)Math.Clamp(MathF.Round(Coverage * size), 0f, size);
    }

    /// <summary>True when <paramref name="coverage"/> is a part of the view: a number from 0 to 1 inclusive.</summary>
    public static bool IsValidCoverage(float coverage)
    {
        return coverage >= 0f && coverage <= 1f;
    }

    private void ResetCoverage()
    {
        Coverage = 1f;
        _coverageFrom = 1f;
        _coverageTo = 1f;
        ClearMask();
    }

    private void ClearMask()
    {
        Mask = null;
        MaskSoftness = 0f;
        MaskInvert = false;
    }

    /// <summary>
    /// Sets the overlay colour and blend mode immediately, with no ramp. Cancels any ramp in
    /// progress. Equivalent to <see cref="SetOverlay(byte,byte,byte,byte,SpriteBlendMode)"/> with
    /// <c>a = 255</c> (fully opaque), so every existing caller keeps its current behaviour.
    /// </summary>
    public void SetOverlay(byte r, byte g, byte b, SpriteBlendMode blend)
    {
        SetOverlay(r, g, b, 255, blend);
    }

    /// <summary>
    /// Sets the overlay colour, opacity and blend mode immediately, with no ramp. Cancels any ramp
    /// in progress.
    /// </summary>
    public void SetOverlay(byte r, byte g, byte b, byte a, SpriteBlendMode blend)
    {
        R = r;
        G = g;
        B = b;
        A = a;
        Blend = blend;
        Active = true;
        _isFading = false;
        ResetCoverage();
        RampSerial++;
    }

    /// <summary>Deactivates the overlay: nothing is submitted until <see cref="SetOverlay"/> or
    /// <see cref="StartFade"/> is called again, and removes the <see cref="Mask"/>. Like <see cref="Layer"/> and the colour channels,
    /// <see cref="A"/> is a rendering setting the overlay carries between activations, not fade
    /// state, so it is deliberately left untouched here.</summary>
    public void Clear()
    {
        ClearMask();
        Active = false;
        _isFading = false;
        RampSerial++;
    }

    /// <summary>
    /// Ramps the overlay colour from <paramref name="fromR"/>/<paramref name="fromG"/>/
    /// <paramref name="fromB"/> to <paramref name="toR"/>/<paramref name="toG"/>/<paramref name="toB"/>
    /// over <paramref name="durationSeconds"/>, advanced by <see cref="Update"/>. A duration of zero
    /// (or NaN) applies the target immediately - no ramp is started. Calling this again while a ramp
    /// is in progress restarts cleanly from whatever the caller passes as the new "from": this
    /// service holds no memory of the caller's own colour machine, it only ramps between the two
    /// values it is given (mirrors <see cref="Audio.AudioService.FadeVoice"/>'s ramp semantics: exact
    /// target on arrival, no overshoot on a long frame).
    /// Equivalent to
    /// <see cref="StartFade(byte,byte,byte,byte,byte,byte,byte,byte,float,SpriteBlendMode)"/> with
    /// <c>fromA = toA = 255</c> (fully opaque throughout), so every existing caller keeps its
    /// current behaviour.
    /// </summary>
    public void StartFade(byte fromR, byte fromG, byte fromB, byte toR, byte toG, byte toB, float durationSeconds, SpriteBlendMode blend)
    {
        StartFade(fromR, fromG, fromB, 255, toR, toG, toB, 255, durationSeconds, blend);
    }

    /// <summary>
    /// Ramps the overlay colour and opacity from <paramref name="fromR"/>/<paramref name="fromG"/>/
    /// <paramref name="fromB"/>/<paramref name="fromA"/> to <paramref name="toR"/>/
    /// <paramref name="toG"/>/<paramref name="toB"/>/<paramref name="toA"/> over
    /// <paramref name="durationSeconds"/>, advanced by <see cref="Update"/>. Same semantics as the
    /// R/G/B-only overload, with alpha interpolated exactly like the colour channels.
    /// </summary>
    public void StartFade(byte fromR, byte fromG, byte fromB, byte fromA, byte toR, byte toG, byte toB, byte toA, float durationSeconds, SpriteBlendMode blend)
    {
        ResetCoverage();
        StartSecondsRamp(fromR, fromG, fromB, fromA, toR, toG, toB, toA, durationSeconds, blend);
    }

    /// <summary>
    /// The seconds ramp of <see cref="StartFade(byte,byte,byte,byte,byte,byte,byte,byte,float,SpriteBlendMode)"/>, with the
    /// covered part of the view (<see cref="Coverage"/>) ramped as well, from <paramref name="fromCoverage"/> to
    /// <paramref name="toCoverage"/>, anchored to <paramref name="edge"/>: the wipe of ADR-0172 over seconds (ADR-0340). The
    /// coverage follows the progress of the ramp, without rounding, and the arrival sets the exact target. A duration of zero
    /// (or NaN) applies the target colour and coverage immediately.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A coverage is outside 0..1 or NaN, or the edge is not a <see cref="ScreenWipeEdge"/>.</exception>
    public void StartFade(byte fromR, byte fromG, byte fromB, byte fromA, byte toR, byte toG, byte toB, byte toA, float durationSeconds, SpriteBlendMode blend, ScreenWipeEdge edge, float fromCoverage, float toCoverage)
    {
        ValidateWipe(edge, fromCoverage, toCoverage);

        ClearMask();
        WipeEdge = edge;
        _coverageFrom = fromCoverage;
        _coverageTo = toCoverage;
        Coverage = durationSeconds <= 0f || float.IsNaN(durationSeconds) ? toCoverage : fromCoverage;
        StartSecondsRamp(fromR, fromG, fromB, fromA, toR, toG, toB, toA, durationSeconds, blend);
    }

    /// <summary>
    /// The seconds ramp of <see cref="StartFade(byte,byte,byte,byte,byte,byte,byte,byte,float,SpriteBlendMode)"/>, drawn
    /// through <paramref name="mask"/> stretched over the whole view (ADR-0343): <see cref="Coverage"/>, the advance of the
    /// mask, ramps from <paramref name="fromCoverage"/> to <paramref name="toCoverage"/> with the colour, 0 covering nothing
    /// and 1 the whole view. <paramref name="softness"/> is the width of the soft edge in grey levels; with
    /// <paramref name="invert"/> the lighter pixels are covered first. <see cref="IsFading"/> is true during the ramp. The
    /// arrival sets the exact target, and a duration of zero (or NaN) applies the target colour and coverage immediately. The
    /// mask stays until another way of setting the overlay, or <see cref="Clear"/>, removes it, or until the ramp arrives at a
    /// coverage of 1: the whole view is then covered and the mask is removed, so that the covered view no longer depends on
    /// its texture.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="mask"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A coverage or the softness is outside 0..1 or NaN.</exception>
    public void StartFade(byte fromR, byte fromG, byte fromB, byte fromA, byte toR, byte toG, byte toB, byte toA, float durationSeconds, SpriteBlendMode blend, ScreenTransitionMask mask, float fromCoverage, float toCoverage, float softness, bool invert)
    {
        ArgumentNullException.ThrowIfNull(mask);
        ValidateMask(fromCoverage, toCoverage, softness);

        Mask = mask;
        MaskSoftness = softness;
        MaskInvert = invert;
        _coverageFrom = fromCoverage;
        _coverageTo = toCoverage;
        Coverage = durationSeconds <= 0f || float.IsNaN(durationSeconds) ? toCoverage : fromCoverage;
        StartSecondsRamp(fromR, fromG, fromB, fromA, toR, toG, toB, toA, durationSeconds, blend);
        if (!_isFading)
        {
            DropMaskAtFullCoverage();
        }
    }

    // A mask ramp that has arrived at a coverage of 1 covers the whole view: the plain overlay draws it.
    private void DropMaskAtFullCoverage()
    {
        if (Mask != null && Coverage >= 1f)
        {
            ClearMask();
        }
    }

    private void StartSecondsRamp(byte fromR, byte fromG, byte fromB, byte fromA, byte toR, byte toG, byte toB, byte toA, float durationSeconds, SpriteBlendMode blend)
    {
        Blend = blend;
        Active = true;
        RampSerial++;

        if (durationSeconds <= 0f || float.IsNaN(durationSeconds))
        {
            R = toR;
            G = toG;
            B = toB;
            A = toA;
            _isFading = false;
            return;
        }

        R = fromR;
        G = fromG;
        B = fromB;
        A = fromA;

        _fadeFromR = fromR;
        _fadeFromG = fromG;
        _fadeFromB = fromB;
        _fadeFromA = fromA;
        _fadeToR = toR;
        _fadeToG = toG;
        _fadeToB = toB;
        _fadeToA = toA;
        _fadeDuration = durationSeconds;
        _fadeElapsed = 0d;
        _isFading = true;
    }

    private static void ValidateWipe(ScreenWipeEdge edge, float fromCoverage, float toCoverage)
    {
        // A range test, not Enum.IsDefined: a pose runs at every step of a clock, and Enum.IsDefined may allocate.
        if (edge < ScreenWipeEdge.Left || edge > ScreenWipeEdge.Bottom)
        {
            throw new ArgumentOutOfRangeException(nameof(edge), edge, "The wipe edge is not a ScreenWipeEdge.");
        }

        ValidateCoverage(fromCoverage, nameof(fromCoverage));
        ValidateCoverage(toCoverage, nameof(toCoverage));
    }

    private static void ValidateMask(float fromCoverage, float toCoverage, float softness)
    {
        ValidateCoverage(fromCoverage, nameof(fromCoverage));
        ValidateCoverage(toCoverage, nameof(toCoverage));
        if (!ScreenTransitionMask.IsValidSoftness(softness))
        {
            throw new ArgumentOutOfRangeException(nameof(softness), softness, "A mask softness is a number from 0 to 1.");
        }
    }

    private static void ValidateCoverage(float coverage, string name)
    {
        if (!IsValidCoverage(coverage))
        {
            throw new ArgumentOutOfRangeException(name, coverage, "A coverage is a number from 0 to 1.");
        }
    }

    /// <summary>Advances the ramp started by <see cref="StartFade"/>, if any. Allocation free.</summary>
    public void Update(float elapsedSeconds)
    {
        if (!_isFading)
        {
            return;
        }

        _fadeElapsed += elapsedSeconds;

        float progress = _fadeElapsed >= _fadeDuration - FadeCompletionEpsilon
            ? 1f
            : (float)(_fadeElapsed / _fadeDuration);

        ApplyProgress(progress);
        if (progress >= 1f)
        {
            _isFading = false;
        }
    }

    /// <summary>
    /// Poses the overlay at <paramref name="progress"/> of the way from a colour and opacity to another, over the whole view and
    /// with no ramp: 0 poses the start, 1 the exact target, and any progress the value <see cref="Update"/> gives a ramp at the
    /// same progress, rounded the same way. The overlay then holds it until the next pose, whatever <see cref="Update"/> is
    /// given: this is how a clock of its own drives a fade (ADR-0434 D1). Activates the overlay and cancels a ramp in progress.
    /// Allocation free.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="progress"/> is outside 0..1 or NaN.</exception>
    public void PoseFade(byte fromR, byte fromG, byte fromB, byte fromA, byte toR, byte toG, byte toB, byte toA, float progress, SpriteBlendMode blend)
    {
        ValidateProgress(progress);
        ResetCoverage();
        Pose(fromR, fromG, fromB, fromA, toR, toG, toB, toA, progress, blend);
    }

    /// <summary>
    /// The pose of <see cref="PoseFade(byte,byte,byte,byte,byte,byte,byte,byte,float,SpriteBlendMode)"/>, with the covered part of
    /// the view (<see cref="Coverage"/>) posed at the same progress, anchored to <paramref name="edge"/>: a step of a wipe.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The progress or a coverage is outside 0..1 or NaN, or the edge is not a <see cref="ScreenWipeEdge"/>.</exception>
    public void PoseFade(byte fromR, byte fromG, byte fromB, byte fromA, byte toR, byte toG, byte toB, byte toA, float progress, SpriteBlendMode blend, ScreenWipeEdge edge, float fromCoverage, float toCoverage)
    {
        ValidateProgress(progress);
        ValidateWipe(edge, fromCoverage, toCoverage);

        ClearMask();
        WipeEdge = edge;
        _coverageFrom = fromCoverage;
        _coverageTo = toCoverage;
        Pose(fromR, fromG, fromB, fromA, toR, toG, toB, toA, progress, blend);
    }

    /// <summary>
    /// The pose of <see cref="PoseFade(byte,byte,byte,byte,byte,byte,byte,byte,float,SpriteBlendMode)"/>, drawn through
    /// <paramref name="mask"/> whose advance (<see cref="Coverage"/>) is posed at the same progress: a step of a masked
    /// transition (ADR-0343). As at the arrival of a ramp, a progress of 1 at a coverage of 1 removes the mask.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="mask"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The progress, a coverage or the softness is outside 0..1 or NaN.</exception>
    public void PoseFade(byte fromR, byte fromG, byte fromB, byte fromA, byte toR, byte toG, byte toB, byte toA, float progress, SpriteBlendMode blend, ScreenTransitionMask mask, float fromCoverage, float toCoverage, float softness, bool invert)
    {
        ArgumentNullException.ThrowIfNull(mask);
        ValidateProgress(progress);
        ValidateMask(fromCoverage, toCoverage, softness);

        Mask = mask;
        MaskSoftness = softness;
        MaskInvert = invert;
        _coverageFrom = fromCoverage;
        _coverageTo = toCoverage;
        Pose(fromR, fromG, fromB, fromA, toR, toG, toB, toA, progress, blend);
    }

    private void Pose(byte fromR, byte fromG, byte fromB, byte fromA, byte toR, byte toG, byte toB, byte toA, float progress, SpriteBlendMode blend)
    {
        Blend = blend;
        Active = true;
        RampSerial++;
        _isFading = false;
        _fadeFromR = fromR;
        _fadeFromG = fromG;
        _fadeFromB = fromB;
        _fadeFromA = fromA;
        _fadeToR = toR;
        _fadeToG = toG;
        _fadeToB = toB;
        _fadeToA = toA;
        ApplyProgress(progress);
    }

    private static void ValidateProgress(float progress)
    {
        if (!(progress >= 0f && progress <= 1f))
        {
            throw new ArgumentOutOfRangeException(nameof(progress), progress, "A fade progress is a number from 0 to 1.");
        }
    }

    // The value of a ramp at a progress: shared by Update and PoseFade, so that a pose and a ramp round the same way.
    private void ApplyProgress(float progress)
    {
        R = Lerp(_fadeFromR, _fadeToR, progress);
        G = Lerp(_fadeFromG, _fadeToG, progress);
        B = Lerp(_fadeFromB, _fadeToB, progress);
        A = Lerp(_fadeFromA, _fadeToA, progress);
        Coverage = progress >= 1f
            ? _coverageTo
            : _coverageFrom + ((_coverageTo - _coverageFrom) * progress);

        if (progress >= 1f)
        {
            DropMaskAtFullCoverage();
        }
    }

    private static byte Lerp(byte from, byte to, float progress)
    {
        var value = from + ((to - from) * progress);
        return (byte)Math.Clamp(MathF.Round(value), 0f, 255f);
    }
}
