using CasaEngine.Core.Math.Geometry;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Rendering;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Particles.Runtime;

/// <summary>
/// One ribbon at one step (ADR-0409): its head and the range of the points it left. A copy of it stays readable after the next
/// step, because the ring of its points holds more of them than a ribbon keeps.
/// </summary>
internal struct ParticleRibbon
{
    /// <summary>The place of the particle, or where it died, in the space of the simulation.</summary>
    public Vector3 Head;

    /// <summary>When the particle was at <see cref="Head"/>, on the clock of the ribbons: the current time while it lives.</summary>
    public double HeadTime;

    /// <summary>The ring the points are in.</summary>
    public int Slot;

    /// <summary>The number in the ring of the first point of this ribbon.</summary>
    public long First;

    /// <summary>The number in the ring after its last point.</summary>
    public long End;

    /// <summary>What the jitter of this ribbon is drawn from.</summary>
    public uint Seed;

    /// <summary>The colour, the alpha and the intensity of the particle, the last ones once it is dead.</summary>
    public Color Color;
    public float Alpha;
    public float Intensity;

    /// <summary>True when the particle moved at the last step.</summary>
    public bool Moving;
}

/// <summary>The ribbons of an emitter at one step (ADR-0409): the copies of their heads, the time of the step and the origin it had.</summary>
internal readonly ref struct ParticleRibbons(ReadOnlySpan<ParticleRibbon> items, double time, Vector3 shift)
{
    public ReadOnlySpan<ParticleRibbon> Items { get; } = items;
    public double Time { get; } = time;
    public Vector3 Shift { get; } = shift;
}

/// <summary>
/// The ribbons of the particles of an emitter (ADR-0409), in arrays allocated once. The head of a ribbon is its particle; behind
/// it, a point is left each time the particle has gone far enough. The points follow the space of the simulation.
/// </summary>
internal sealed class ParticleTrails
{
    // A step leaves two points at most in a ring (a birth and a move, or a start and a move), and a ribbon reads MaxPoints - 1 of them.
    private const int SparePoints = 2;

    private readonly ParticleTrailModule _module;
    private readonly int _maxPoints;
    private readonly int _ringLength;
    private readonly uint _randomSeed;
    private readonly TrailPoint[] _points;
    private readonly long[] _ends;
    private readonly ParticleRibbon[] _ribbons;
    private readonly int[] _slotsByParticle;
    private readonly int[] _freeSlots;
    private readonly int[] _fadingSlots;
    private readonly ParticleRibbon[] _drawn;
    private int _freeCount;
    private int _firstFading;
    private uint _born;

    public ParticleTrails(ParticleTrailModule module, int maxParticles, uint randomSeed)
    {
        _module = module;
        _randomSeed = randomSeed;
        _maxPoints = module.MaxPoints;
        _ringLength = _maxPoints - 1 + SparePoints;
        int ribbons = checked((int)module.GetRibbonCount(maxParticles));
        _points = new TrailPoint[checked(ribbons * _ringLength)];
        _ends = new long[ribbons];
        _ribbons = new ParticleRibbon[ribbons];
        _slotsByParticle = new int[maxParticles];
        _freeSlots = new int[ribbons];
        _fadingSlots = new int[ribbons];
        _drawn = new ParticleRibbon[ribbons];
        MaxQuads = (_maxPoints - 1) * (module.Smoothing?.MaxSubdivisions ?? 1);
        Curve = module.Smoothing != null ? new RibbonPoint[MaxQuads + 1] : null;
        Clear();
    }

    /// <summary>The number of ribbons that can exist at the same time.</summary>
    public int Capacity => _ribbons.Length;

    /// <summary>The number of points a ribbon is drawn with at most, its head included.</summary>
    public int MaxPoints => _maxPoints;

    /// <summary>The number of quads a ribbon is drawn with at most, the pieces of its curve included.</summary>
    public int MaxQuads { get; }

    /// <summary>Where the curve of one ribbon is made before its quads are written (ADR-0418); null without smoothing.</summary>
    public RibbonPoint[] Curve { get; }

    /// <summary>The number of ribbons that outlive their particle and are still seen.</summary>
    public int FadingCount { get; private set; }

    /// <summary>The seconds simulated since the last clear: the clock the points are dated on.</summary>
    public double Time { get; private set; }

    /// <summary>How far the points were moved by the changes of origin (ADR-0323) since the last clear.</summary>
    public Vector3 Shift { get; private set; }

    /// <summary>True once a ribbon has lost a point before its lifetime, since the last clear: it needs more points, or fewer of them.</summary>
    public bool IsCutByMaxPoints { get; private set; }

    /// <summary>Forgets every ribbon and starts the clock and the draws of the jitter again.</summary>
    public void Clear()
    {
        Time = 0.0;
        Shift = Vector3.Zero;
        _born = 0;
        _firstFading = 0;
        FadingCount = 0;
        IsCutByMaxPoints = false;
        _freeCount = _freeSlots.Length;
        for (int index = 0; index < _freeSlots.Length; index++)
        {
            _freeSlots[index] = _freeSlots.Length - 1 - index;
        }
        Array.Fill(_slotsByParticle, -1);
    }

    public void AdvanceTime(double seconds) => Time += seconds;

    /// <summary>Starts the ribbon of a particle that has just been placed.</summary>
    public void Begin(int particleIndex, in Particle particle)
    {
        if (_freeCount == 0)
        {
            // Only fading ribbons can hold what is missing: the first of them is the closest to its end.
            DropFirstFading();
        }

        int slot = _freeSlots[--_freeCount];
        _slotsByParticle[particleIndex] = slot;
        ref ParticleRibbon ribbon = ref _ribbons[slot];
        ribbon = new ParticleRibbon
        {
            Slot = slot,
            First = _ends[slot],
            End = _ends[slot],
            Seed = unchecked(_randomSeed + _born++ * 0x9E3779B9u),
            Head = particle.Position,
            HeadTime = Time,
        };
        CopyColor(ref ribbon, in particle);
        LeavePoint(ref ribbon);
    }

    /// <summary>Moves the head of a ribbon with its particle, to the current time; starts the one of a particle that has none.</summary>
    public void Follow(int particleIndex, in Particle particle)
    {
        int slot = _slotsByParticle[particleIndex];
        if (slot < 0)
        {
            Begin(particleIndex, in particle);
            return;
        }

        ref ParticleRibbon ribbon = ref _ribbons[slot];
        bool moving = particle.Position != ribbon.Head;
        if (moving != ribbon.Moving)
        {
            // Where the particle stops or starts, a point dates it: a ribbon runs out while its particle rests.
            ribbon.Moving = moving;
            LeavePoint(ref ribbon);
        }

        ribbon.Head = particle.Position;
        ribbon.HeadTime = Time;
        CopyColor(ref ribbon, in particle);
        if (moving && Vector3.DistanceSquared(ribbon.Head, Point(slot, ribbon.End - 1).Position) >= _module.MinVertexDistance * _module.MinVertexDistance)
        {
            LeavePoint(ref ribbon);
        }
    }

    /// <summary>Ends the ribbon of a particle that dies at a place, or lets it fade.</summary>
    public void Release(int particleIndex, Vector3 position)
    {
        int slot = _slotsByParticle[particleIndex];
        if (slot < 0)
        {
            return;
        }

        _slotsByParticle[particleIndex] = -1;
        if (_module.DieWithParticle)
        {
            _freeSlots[_freeCount++] = slot;
            return;
        }

        _ribbons[slot].Head = position;
        _ribbons[slot].HeadTime = Time;
        _fadingSlots[(_firstFading + FadingCount) % _fadingSlots.Length] = slot;
        FadingCount++;
    }

    /// <summary>Gives back the fading ribbons whose last point has reached its lifetime.</summary>
    public void DropFaded()
    {
        while (FadingCount > 0 && IsOver(Time - _ribbons[_fadingSlots[_firstFading]].HeadTime))
        {
            DropFirstFading();
        }
    }

    /// <summary>Moves every point with the origin (ADR-0323).</summary>
    public void Translate(Vector3 offset)
    {
        for (int index = 0; index < _points.Length; index++)
        {
            _points[index].Position += offset;
        }
        for (int index = 0; index < _ribbons.Length; index++)
        {
            _ribbons[index].Head += offset;
        }
        Shift += offset;
    }

    /// <summary>Copies the ribbons to draw, the fading ones first, then those of the living particles in their order.</summary>
    public int CopyRibbons(ReadOnlySpan<int> aliveParticles, Span<ParticleRibbon> destination)
    {
        int count = 0;
        for (int index = 0; index < FadingCount; index++)
        {
            destination[count++] = _ribbons[_fadingSlots[(_firstFading + index) % _fadingSlots.Length]];
        }
        foreach (int particleIndex in aliveParticles)
        {
            if (_slotsByParticle[particleIndex] is >= 0 and var slot)
            {
                destination[count++] = _ribbons[slot];
            }
        }

        return count;
    }

    /// <summary>The ribbons to draw now, readable until the next call.</summary>
    public ParticleRibbons GetRibbons(ReadOnlySpan<int> aliveParticles)
        => new(_drawn.AsSpan(0, CopyRibbons(aliveParticles, _drawn)), Time, Shift);

    /// <summary>
    /// The points of <paramref name="ribbon"/> at <paramref name="time"/>, the head first, with their place, their age over the
    /// lifetime and their jitter: the last one is cut where the lifetime ends. Fewer than two points draw nothing. With smoothing,
    /// nothing is cut: the first point of age 1 stays in its place and the one behind it follows, for <see cref="RibbonGeometry.Smooth"/>.
    /// </summary>
    /// <param name="shift">The value of <see cref="Shift"/> when the ribbon was copied: it is read where it was.</param>
    /// <param name="points">At least <see cref="MaxPoints"/> long.</param>
    /// <param name="lastSegmentPart">The part of the last segment that is left by the cut.</param>
    public int Read(in ParticleRibbon ribbon, double time, Vector3 shift, Span<RibbonPoint> points, out float lastSegmentPart)
    {
        lastSegmentPart = 1f;
        double newerAge = time - ribbon.HeadTime;
        if (IsOver(newerAge))
        {
            return 0;
        }

        double lifetime = _module.LifetimeSeconds;
        float jitter = _module.Jitter;
        long draw = jitter > 0f ? RibbonGeometry.GetJitterDraw(time, _module.JitterIntervalSeconds) : 0L;
        Vector3 moved = Shift - shift;
        points[0] = new RibbonPoint { Position = ribbon.Head, Age = (float)(newerAge / lifetime) };
        int count = 1;
        for (long number = ribbon.End - 1; number >= FirstReadable(in ribbon); number--)
        {
            ref readonly TrailPoint point = ref Point(ribbon.Slot, number);
            Vector3 position = point.Position - moved;
            if (count == 1 && point.Time == ribbon.HeadTime && position == ribbon.Head)
            {
                continue;
            }

            double age = time - point.Time;
            // Counted from the birth of the ribbon, so that a new point does not move the others.
            float offset = jitter > 0f ? jitter * RibbonGeometry.GetJitter(ribbon.Seed, number - ribbon.First, draw) : 0f;
            if (IsOver(age))
            {
                if (_module.Smoothing != null)
                {
                    points[count++] = new RibbonPoint { Position = position, Age = MathF.Max(1f, (float)(age / lifetime)), Offset = offset };
                    if (number > FirstReadable(in ribbon))
                    {
                        ref readonly TrailPoint before = ref Point(ribbon.Slot, number - 1);
                        points[count++] = new RibbonPoint
                        {
                            Position = before.Position - moved,
                            Age = MathF.Max(1f, (float)((time - before.Time) / lifetime)),
                            Offset = jitter > 0f ? jitter * RibbonGeometry.GetJitter(ribbon.Seed, number - 1 - ribbon.First, draw) : 0f,
                        };
                    }
                    break;
                }

                lastSegmentPart = (float)Math.Min(1.0, (lifetime - newerAge) / (age - newerAge));
                ref readonly RibbonPoint newer = ref points[count - 1];
                points[count++] = new RibbonPoint
                {
                    Position = Vector3.Lerp(newer.Position, position, lastSegmentPart),
                    Age = 1f,
                    Offset = MathHelper.Lerp(newer.Offset, offset, lastSegmentPart),
                };
                break;
            }

            points[count++] = new RibbonPoint { Position = position, Age = (float)(age / lifetime), Offset = offset };
            newerAge = age;
        }

        return count;
    }

    /// <summary>A box, in the space of the simulation, around the lines of every ribbon, without their width; not valid without a ribbon.</summary>
    public BoundingBox GetLineBounds(ReadOnlySpan<int> aliveParticles)
    {
        BoundingBox bounds = BoundingBoxHelper.Create();
        for (int index = 0; index < FadingCount; index++)
        {
            Expand(ref bounds, in _ribbons[_fadingSlots[(_firstFading + index) % _fadingSlots.Length]], Time);
        }
        foreach (int particleIndex in aliveParticles)
        {
            if (_slotsByParticle[particleIndex] is >= 0 and var slot)
            {
                Expand(ref bounds, in _ribbons[slot], Time);
            }
        }

        return bounds;
    }

    /// <summary>The same box around ribbons kept from another step, in the space of an emitter that no change of origin moves.</summary>
    public BoundingBox GetLineBounds(in ParticleRibbons ribbons)
    {
        BoundingBox bounds = BoundingBoxHelper.Create();
        foreach (ref readonly ParticleRibbon ribbon in ribbons.Items)
        {
            Expand(ref bounds, in ribbon, ribbons.Time);
        }

        return bounds;
    }

    /// <summary>How far from its line a ribbon can be drawn, in world units.</summary>
    public float GetExtent()
    {
        float widest = 0f;
        // By index: enumerating the interface allocates, and the bounds are computed at every step.
        IReadOnlyList<FloatCurveKey> keys = _module.WidthOverTrail.Keys;
        for (int index = 0; index < keys.Count; index++)
        {
            widest = MathF.Max(widest, keys[index].Value);
        }

        // The jitter of two samples also lengthens the segment between them, and the reach of its curve with it.
        return _module.Width * widest * 0.5f + _module.Jitter * (_module.Smoothing != null ? 2f : 1f);
    }

    private void Expand(ref BoundingBox bounds, in ParticleRibbon ribbon, double time)
    {
        bounds.ExpandBy(ribbon.Head);
        Vector3 newer = ribbon.Head;
        for (long number = ribbon.End - 1; number >= FirstReadable(in ribbon); number--)
        {
            ref readonly TrailPoint point = ref Point(ribbon.Slot, number);
            bounds.ExpandBy(point.Position);
            if (_module.Smoothing != null)
            {
                // How far the curve can go from its segment: see RibbonGeometry.Smooth.
                var reach = new Vector3(Vector3.Distance(newer, point.Position) * 0.5f);
                bounds.ExpandBy(Vector3.Min(newer, point.Position) - reach);
                bounds.ExpandBy(Vector3.Max(newer, point.Position) + reach);
                newer = point.Position;
            }
            if (IsOver(time - point.Time))
            {
                break;
            }
        }
    }

    private void LeavePoint(ref ParticleRibbon ribbon)
    {
        if (ribbon.End > ribbon.First && Point(ribbon.Slot, ribbon.End - 1) is var last && last.Time == ribbon.HeadTime && last.Position == ribbon.Head)
        {
            return;
        }

        Point(ribbon.Slot, ribbon.End) = new TrailPoint { Position = ribbon.Head, Time = ribbon.HeadTime };
        ribbon.End++;
        _ends[ribbon.Slot] = ribbon.End;
        long oldest = ribbon.End - (_maxPoints - 1);
        IsCutByMaxPoints |= oldest > ribbon.First && !IsOver(Time - Point(ribbon.Slot, oldest).Time);
    }

    // The ribbon keeps its last points; a copy of it loses those the ring has overwritten since.
    private long FirstReadable(in ParticleRibbon ribbon)
        => Math.Max(Math.Max(ribbon.First, ribbon.End - (_maxPoints - 1)), _ends[ribbon.Slot] - _ringLength);

    private ref TrailPoint Point(int slot, long number) => ref _points[slot * _ringLength + (int)(number % _ringLength)];

    private bool IsOver(double age) => age >= _module.LifetimeSeconds - EffectTrack.StepSnapSeconds;

    private void DropFirstFading()
    {
        _freeSlots[_freeCount++] = _fadingSlots[_firstFading];
        _firstFading = (_firstFading + 1) % _fadingSlots.Length;
        FadingCount--;
    }

    private static void CopyColor(ref ParticleRibbon ribbon, in Particle particle)
    {
        ribbon.Color = particle.Color;
        ribbon.Alpha = particle.Alpha;
        ribbon.Intensity = particle.ColorIntensity;
    }

    private struct TrailPoint
    {
        public Vector3 Position;
        public double Time;
    }
}
