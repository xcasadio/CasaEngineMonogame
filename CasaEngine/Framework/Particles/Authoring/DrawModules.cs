using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Particles.Authoring;

/// <summary>How the particles are drawn. Every emitter has this module once.</summary>
public sealed class DrawModule : EmitterModule
{
    public override EmitterModuleType Type => EmitterModuleType.Draw;

    public ParticleRenderMode RenderMode { get; set; } = ParticleRenderMode.Billboard;

    /// <summary>The shared static model used by <see cref="ParticleRenderMode.Mesh"/>.</summary>
    public Guid ModelAssetId { get; set; }

    /// <summary>What a mesh particle is oriented by, before its own rotation (ADR-0408).</summary>
    public ParticleMeshAlignment MeshAlignment { get; set; }

    public Guid TextureAssetId { get; set; } = Guid.Empty;

    public ParticleBlendMode BlendMode { get; set; } = ParticleBlendMode.Alpha;

    public ParticleSortMode SortMode { get; set; } = ParticleSortMode.None;

    public bool DepthTest { get; set; } = true;

    public bool DepthWrite { get; set; }

    public int RenderQueue { get; set; } = 3000;

    public int Layer { get; set; }

    public bool AlwaysVisible { get; set; }

    /// <summary>
    /// How far, in world units, a particle is drawn closer to the eye along the line from the eye to the particle (default 0).
    /// Its place on the screen does not change; it wins the depth test against what is close behind it.
    /// </summary>
    public float CameraOffset { get; set; }

    /// <summary>The anchored point in the unflipped billboard, in signed fractions of its current size from the center.</summary>
    public Vector2 BillboardPivot { get; set; }

    /// <summary>In <see cref="ParticleRenderMode.StretchedBillboard"/>, the length of the quad in multiples of the size Y of its particle (default 1, not negative).</summary>
    public float LengthScale { get; set; } = 1f;

    /// <summary>In <see cref="ParticleRenderMode.StretchedBillboard"/>, the seconds of motion added to the length of the quad: 0.05 adds 0.5 at a speed of 10 (default 0, not negative).</summary>
    public float SpeedScale { get; set; }

    /// <summary>In <see cref="ParticleRenderMode.StretchedBillboard"/>, multiplies the color of the particle at the front of the quad (default white).</summary>
    public Color StretchFrontColor { get; set; } = Color.White;

    /// <summary>In <see cref="ParticleRenderMode.StretchedBillboard"/>, multiplies the color of the particle at the back of the quad (default white).</summary>
    public Color StretchBackColor { get; set; } = Color.White;

    /// <summary>The key of the first setting of a stretched quad (ADR-0409) that is not at its default, or null.</summary>
    internal string FirstStretchKey
        => LengthScale != 1f ? "length_scale"
            : SpeedScale != 0f ? "speed_scale"
            : StretchFrontColor != Color.White ? "stretch_front_color"
            : StretchBackColor != Color.White ? "stretch_back_color"
            : null;

    internal string GetStretchConfigurationError()
    {
        if (FirstStretchKey is not { } key)
        {
            return null;
        }
        if (RenderMode != ParticleRenderMode.StretchedBillboard)
        {
            return $"{key} requires StretchedBillboard render mode.";
        }

        return !(LengthScale >= 0f && float.IsFinite(LengthScale)) ? "length_scale must be finite and non-negative."
            : !(SpeedScale >= 0f && float.IsFinite(SpeedScale)) ? "speed_scale must be finite and non-negative."
            : null;
    }

    /// <summary>Puts every setting of a stretched quad (ADR-0409) back to its default, for an emitter that leaves this mode.</summary>
    public void ClearStretch()
    {
        LengthScale = 1f;
        SpeedScale = 0f;
        StretchFrontColor = Color.White;
        StretchBackColor = Color.White;
    }

    internal override void Validate(List<string> errors, string label)
    {
        if (RenderQueue < 0)
        {
            errors.Add($"{label} render queue must be non-negative.");
        }

        if (float.IsNaN(CameraOffset) || float.IsInfinity(CameraOffset))
        {
            errors.Add($"{label} camera offset must be finite.");
        }

        if (!float.IsFinite(BillboardPivot.X) || !float.IsFinite(BillboardPivot.Y))
        {
            errors.Add($"{label} billboard_pivot components must be finite.");
        }
    }
}

/// <summary>What a particle flipbook plays (ADR-0384).</summary>
public enum ParticleFlipbookAnimation
{
    /// <summary>The cells of the whole sheet, row by row from the top (the default).</summary>
    WholeSheet,

    /// <summary>The cells of one row: <see cref="FlipbookModule.FrameCount"/> counts the cells of a row.</summary>
    SingleRow,
}

/// <summary>Which row a <see cref="ParticleFlipbookAnimation.SingleRow"/> flipbook plays (ADR-0384).</summary>
public enum ParticleFlipbookRowMode
{
    /// <summary>The row <see cref="FlipbookModule.Row"/> for every particle (the default).</summary>
    Fixed,

    /// <summary>A row drawn at the birth of each particle, from 0 to <c>Rows - 1</c>.</summary>
    Random,
}

/// <summary>
/// Animates the texture of the particles over a sheet of cells. An emitter without this module draws the whole texture.
/// </summary>
public sealed class FlipbookModule : EmitterModule
{
    public override EmitterModuleType Type => EmitterModuleType.Flipbook;

    public int Columns { get; set; } = 1;

    public int Rows { get; set; } = 1;

    public int FrameCount { get; set; } = 1;

    public bool RandomStartFrame { get; set; }

    public float FramesPerSecond { get; set; }

    public FloatCurve FrameOverLifetime { get; set; } = FloatCurve.Constant(0.0f);

    /// <summary>The whole sheet (default) or one row (ADR-0384).</summary>
    public ParticleFlipbookAnimation Animation { get; set; }

    /// <summary>In <see cref="ParticleFlipbookAnimation.SingleRow"/>: a fixed row (default) or a row drawn at birth.</summary>
    public ParticleFlipbookRowMode RowMode { get; set; }

    /// <summary>The row of <see cref="ParticleFlipbookRowMode.Fixed"/>, from 0 (top, the default) to <c>Rows - 1</c>.</summary>
    public int Row { get; set; }

    /// <summary>True when the module uses a key of particle version 6: a row animation, a row mode or a row (ADR-0384).</summary>
    internal bool UsesRowKeys => Animation != ParticleFlipbookAnimation.WholeSheet || RowMode != ParticleFlipbookRowMode.Fixed || Row != 0;

    /// <summary>True when the row of each particle is drawn at its birth.</summary>
    internal bool DrawsRandomRow => Animation == ParticleFlipbookAnimation.SingleRow && RowMode == ParticleFlipbookRowMode.Random;

    internal bool IsDefault
    {
        get
        {
            if (Columns != 1 || Rows != 1 || FrameCount != 1 || RandomStartFrame || FramesPerSecond != 0f || UsesRowKeys)
            {
                return false;
            }
            var keys = FrameOverLifetime?.Keys;
            for (int i = 0; keys != null && i < keys.Count; i++)
            {
                if (keys[i].Value != 0f)
                {
                    return false;
                }
            }
            return true;
        }
    }

    /// <summary>
    /// The frames the flipbook plays: <see cref="FrameCount"/>, at most the cells of the sheet, or of a row in
    /// <see cref="ParticleFlipbookAnimation.SingleRow"/>.
    /// </summary>
    public int EffectiveFrameCount
    {
        get
        {
            int capacity = Animation == ParticleFlipbookAnimation.SingleRow ? Math.Max(1, Columns) : GetAtlasCapacity();
            return Math.Clamp(FrameCount, 1, capacity);
        }
    }

    internal override void Validate(List<string> errors, string label)
    {
        if (Columns <= 0)
        {
            errors.Add($"{label} flipbook columns must be greater than zero.");
        }

        if (Rows <= 0)
        {
            errors.Add($"{label} flipbook rows must be greater than zero.");
        }

        int atlasCapacity = GetAtlasCapacity();
        if (FrameCount <= 0 || FrameCount > atlasCapacity)
        {
            errors.Add($"{label} flipbook frame count must be between 1 and atlas capacity.");
        }

        if (float.IsNaN(FramesPerSecond) || float.IsInfinity(FramesPerSecond) || FramesPerSecond < 0.0f)
        {
            errors.Add($"{label} flipbook FPS must be finite and non-negative.");
        }

        if (FrameOverLifetime == null)
        {
            errors.Add($"{label} flipbook frame-over-lifetime curve is missing.");
        }

        if (!Enum.IsDefined(Animation))
        {
            errors.Add($"{label} flipbook animation {(int)Animation} is not an animation.");
        }

        if (!Enum.IsDefined(RowMode))
        {
            errors.Add($"{label} flipbook row mode {(int)RowMode} is not a row mode.");
        }

        if (Animation == ParticleFlipbookAnimation.SingleRow)
        {
            if (Columns > 0 && FrameCount > Columns)
            {
                errors.Add($"{label} flipbook single_row frame count ({FrameCount}) must not exceed the columns ({Columns}).");
            }

            if (RowMode == ParticleFlipbookRowMode.Fixed && (Row < 0 || (Rows > 0 && Row >= Rows)))
            {
                errors.Add($"{label} flipbook row ({Row}) must be from 0 to rows - 1 ({Rows - 1}).");
            }
            else if (RowMode == ParticleFlipbookRowMode.Random && Row != 0)
            {
                errors.Add($"{label} flipbook row is only read with row_mode fixed: a random row is drawn at birth.");
            }
        }
        else if (RowMode != ParticleFlipbookRowMode.Fixed || Row != 0)
        {
            errors.Add($"{label} flipbook row_mode and row need animation single_row.");
        }
    }

    private int GetAtlasCapacity()
    {
        long columns = Math.Max(1, Columns);
        long rows = Math.Max(1, Rows);
        long capacity = columns * rows;
        return capacity > int.MaxValue ? int.MaxValue : (int)capacity;
    }
}