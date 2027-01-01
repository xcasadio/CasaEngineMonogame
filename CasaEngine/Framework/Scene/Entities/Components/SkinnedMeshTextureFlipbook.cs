using CasaEngine.Framework.Rendering.Models;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>What a texture flipbook does after its last frame (ADR-0451).</summary>
public enum TextureFlipbookMode
{
    /// <summary>The last frame stays for a random hold, then the first frame comes back.</summary>
    Loop,

    /// <summary>The last frame stays and the flipbook stops playing.</summary>
    Once,
}

/// <summary>One frame of a texture flipbook: the top-left texel of its rectangle and how long it shows, in seconds.</summary>
public readonly struct TextureFlipbookFrame
{
    public TextureFlipbookFrame(Point origin, float seconds)
    {
        Origin = origin;
        Seconds = seconds;
    }

    /// <summary>Top-left texel of the frame rectangle, which has the size of the source rectangle.</summary>
    public Point Origin { get; }

    /// <summary>Duration of the frame, in seconds, greater than 0.</summary>
    public float Seconds { get; }
}

/// <summary>An image of a texture flipbook chosen by its name (ADR-0648): the top-left texel of its rectangle.</summary>
public readonly struct TextureFlipbookImage
{
    public TextureFlipbookImage(string name, Point origin)
    {
        Name = name;
        Origin = origin;
    }

    /// <summary>Name of the image, unique in its flipbook (ordinal).</summary>
    public string Name { get; }

    /// <summary>Top-left texel of the image rectangle, which has the size of the source rectangle.</summary>
    public Point Origin { get; }
}

/// <summary>
/// A flipbook of a texture region of a skinned model (ADR-0450, ADR-0425): on the meshes whose
/// <see cref="RiggedModel.RiggedModelMesh.TextureName"/> is <see cref="TextureName"/>, the texture coordinates inside
/// <see cref="Source"/> show, in turn, the frame rectangles of <see cref="Frames"/>, found elsewhere in the same texture.
/// <see cref="Images"/> are rectangles of the same texture that are shown on request and are not part of the sequence
/// (ADR-0648); a flipbook with images may have no frame. Coordinates are in texels, origin top left. Immutable: several components may share one definition.
/// </summary>
public sealed class SkinnedMeshTextureFlipbook
{
    private readonly TextureFlipbookFrame[] _frames;
    private readonly double[] _frameEnds;
    private readonly TextureFlipbookImage[] _images;

    public SkinnedMeshTextureFlipbook(
        string textureName,
        Rectangle source,
        IReadOnlyList<TextureFlipbookFrame> frames,
        TextureFlipbookMode mode = TextureFlipbookMode.Loop,
        float holdMinSeconds = 0f,
        float holdMaxSeconds = 0f,
        bool autoStart = true,
        IReadOnlyList<TextureFlipbookImage> images = null)
    {
        if (string.IsNullOrEmpty(textureName))
        {
            throw new ArgumentException("A texture flipbook needs the name of the texture of its meshes.", nameof(textureName));
        }

        if (source.X < 0 || source.Y < 0 || source.Width < 1 || source.Height < 1)
        {
            throw new ArgumentException($"Texture flipbook '{textureName}': the source rectangle {source} must start at 0 or more and be at least one texel wide and high.", nameof(source));
        }

        ArgumentNullException.ThrowIfNull(frames);
        int imageCount = images?.Count ?? 0;
        if (frames.Count == 0 && imageCount == 0)
        {
            throw new ArgumentException($"Texture flipbook '{textureName}': at least one frame or one image is needed.", nameof(frames));
        }

        if (!Enum.IsDefined(mode))
        {
            throw new ArgumentException($"Texture flipbook '{textureName}': unknown mode {mode}.", nameof(mode));
        }

        if (!float.IsFinite(holdMinSeconds) || holdMinSeconds < 0f)
        {
            throw new ArgumentException($"Texture flipbook '{textureName}': the minimum hold {holdMinSeconds} must be finite and 0 or more.", nameof(holdMinSeconds));
        }

        if (!float.IsFinite(holdMaxSeconds) || holdMaxSeconds < holdMinSeconds)
        {
            throw new ArgumentException($"Texture flipbook '{textureName}': the maximum hold {holdMaxSeconds} must be finite and not under the minimum {holdMinSeconds}.", nameof(holdMaxSeconds));
        }

        _frames = new TextureFlipbookFrame[frames.Count];
        _frameEnds = new double[frames.Count];
        double end = 0d;
        for (int index = 0; index < frames.Count; index++)
        {
            var frame = frames[index];
            if (!float.IsFinite(frame.Seconds) || frame.Seconds <= 0f)
            {
                throw new ArgumentException($"Texture flipbook '{textureName}': frame {index} lasts {frame.Seconds} s, it must be finite and greater than 0.", nameof(frames));
            }

            if (frame.Origin.X < 0 || frame.Origin.Y < 0)
            {
                throw new ArgumentException($"Texture flipbook '{textureName}': frame {index} starts at {frame.Origin}, it must start at 0 or more.", nameof(frames));
            }

            end += frame.Seconds;
            _frames[index] = frame;
            _frameEnds[index] = end;
        }

        _images = new TextureFlipbookImage[imageCount];
        for (int index = 0; index < imageCount; index++)
        {
            var image = images[index];
            if (string.IsNullOrEmpty(image.Name))
            {
                throw new ArgumentException($"Texture flipbook '{textureName}': image {index} has no name.", nameof(images));
            }

            for (int other = 0; other < index; other++)
            {
                if (string.Equals(_images[other].Name, image.Name, StringComparison.Ordinal))
                {
                    throw new ArgumentException($"Texture flipbook '{textureName}': two images are named '{image.Name}'.", nameof(images));
                }
            }

            if (image.Origin.X < 0 || image.Origin.Y < 0)
            {
                throw new ArgumentException($"Texture flipbook '{textureName}': image '{image.Name}' starts at {image.Origin}, it must start at 0 or more.", nameof(images));
            }

            _images[index] = image;
        }

        TextureName = textureName;
        Source = source;
        Mode = mode;
        HoldMinSeconds = holdMinSeconds;
        HoldMaxSeconds = holdMaxSeconds;
        AutoStart = autoStart;
    }

    /// <summary>The <see cref="RiggedModel.RiggedModelMesh.TextureName"/> of the meshes the flipbook applies to (ordinal).</summary>
    public string TextureName { get; }

    /// <summary>The region of the texture, in texels, whose coordinates show the current frame.</summary>
    public Rectangle Source { get; }

    /// <summary>The frames played in turn; empty for a flipbook that only has images.</summary>
    public IReadOnlyList<TextureFlipbookFrame> Frames => _frames;

    /// <summary>The images that can be shown by their name, in declaration order.</summary>
    public IReadOnlyList<TextureFlipbookImage> Images => _images;

    /// <summary>The index in <see cref="Images"/> of the image named <paramref name="name"/> (ordinal), or -1.</summary>
    public int FindImage(string name)
    {
        for (int index = 0; index < _images.Length; index++)
        {
            if (string.Equals(_images[index].Name, name, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    public TextureFlipbookMode Mode { get; }

    /// <summary>Minimum of the hold drawn at each cycle of a <see cref="TextureFlipbookMode.Loop"/>, in seconds.</summary>
    public float HoldMinSeconds { get; }

    /// <summary>Maximum of the hold drawn at each cycle of a <see cref="TextureFlipbookMode.Loop"/>, in seconds.</summary>
    public float HoldMaxSeconds { get; }

    /// <summary>True when the flipbook plays as soon as a component gets it.</summary>
    public bool AutoStart { get; }

    /// <summary>The sum of the frame durations, in seconds; 0 without a frame.</summary>
    public double FramesSeconds => _frameEnds.Length > 0 ? _frameEnds[^1] : 0d;

    /// <summary>Index of the frame shown <paramref name="timeSeconds"/> after the start of a cycle; the last one past the frames.</summary>
    internal int FindFrame(double timeSeconds)
    {
        for (int index = 0; index < _frameEnds.Length - 1; index++)
        {
            if (timeSeconds < _frameEnds[index])
            {
                return index;
            }
        }

        return _frameEnds.Length - 1;
    }
}

/// <summary>The playing state of one flipbook on one component (ADR-0451).</summary>
internal sealed class TextureFlipbookPlayer
{
    private static readonly RiggedModel.RiggedModelMesh[] NoMeshes = Array.Empty<RiggedModel.RiggedModelMesh>();

    private bool _isPlaying;

    public TextureFlipbookPlayer(SkinnedMeshTextureFlipbook definition)
    {
        Definition = definition;
        IsPlaying = definition.AutoStart;
        Frame = HasFrames ? 0 : -1;
    }

    /// <summary>True for a flipbook of a shared asset: its model may lack the texture (ADR-0649).</summary>
    public bool FromAsset { get; set; }

    public SkinnedMeshTextureFlipbook Definition { get; }

    /// <summary>A flipbook without frames never plays, and draws no random number (ADR-0648).</summary>
    public bool HasFrames => Definition.Frames.Count > 0;

    public bool IsPlaying
    {
        get => _isPlaying;
        set => _isPlaying = value && HasFrames;
    }

    /// <summary>The index of the frame of the sequence, -1 without a frame.</summary>
    public int Frame { get; private set; }

    /// <summary>The index of the image held over the sequence, -1 when none is (ADR-0648).</summary>
    public int HeldImage { get; set; } = -1;

    /// <summary>Seconds since the start of the current cycle.</summary>
    public double TimeSeconds { get; private set; }

    /// <summary>Hold of the current cycle, in seconds.</summary>
    public double HoldSeconds { get; private set; }

    /// <summary>The meshes of the bound model whose texture name is the one of the definition.</summary>
    public RiggedModel.RiggedModelMesh[] Meshes { get; set; } = NoMeshes;

    public void Restart(Random random)
    {
        Frame = HasFrames ? 0 : -1;
        TimeSeconds = 0d;
        DrawHold(random);
    }

    public void DrawHold(Random random)
    {
        if (!HasFrames)
        {
            return;
        }

        double min = Definition.HoldMinSeconds;
        double max = Definition.HoldMaxSeconds;
        HoldSeconds = min + (max - min) * random.NextDouble();
    }

    public void Advance(double elapsedSeconds, Random random)
    {
        if (!IsPlaying || HeldImage >= 0 || !(elapsedSeconds > 0d))
        {
            return;
        }

        double framesSeconds = Definition.FramesSeconds;
        double time = TimeSeconds + elapsedSeconds;

        if (Definition.Mode == TextureFlipbookMode.Once)
        {
            if (time >= framesSeconds)
            {
                TimeSeconds = framesSeconds;
                Frame = Definition.Frames.Count - 1;
                IsPlaying = false;
                return;
            }
        }
        else
        {
            while (time >= framesSeconds + HoldSeconds)
            {
                time -= framesSeconds + HoldSeconds;
                DrawHold(random);
            }
        }

        TimeSeconds = time;
        Frame = Definition.FindFrame(time);
    }
}
