using System.Globalization;
using CasaEngine.Core.Logging;

namespace CasaEngine.Framework.Assets.Animations;

/// <summary>
/// A <see cref="DirectionalAnimation2dData"/> with the animation of each of its directions, ready to be played. It holds no
/// playback state, so several components may share it.
/// </summary>
public sealed class DirectionalAnimation2d
{
    //  Under this, two durations differ by the noise of their single-precision keys only.
    private const float DurationToleranceSeconds = 0.0001f;

    private readonly Animation2dData[] _animations;

    /// <param name="directionalAnimation2dData">The set.</param>
    /// <param name="animations">The animation of each direction, in the order of the set.</param>
    /// <exception cref="ArgumentException">The set is refused (see <see cref="DirectionalAnimation2dData.CollectErrors"/>), or
    /// the animations do not match its directions.</exception>
    public DirectionalAnimation2d(DirectionalAnimation2dData directionalAnimation2dData, IReadOnlyList<Animation2dData> animations)
    {
        ArgumentNullException.ThrowIfNull(directionalAnimation2dData);
        ArgumentNullException.ThrowIfNull(animations);

        var errors = new List<string>();
        directionalAnimation2dData.CollectErrors(static _ => true, errors);
        if (errors.Count > 0)
        {
            throw new ArgumentException(string.Join(" ", errors), nameof(directionalAnimation2dData));
        }

        if (animations.Count != directionalAnimation2dData.Directions.Count)
        {
            throw new ArgumentException(
                $"Directional animation '{directionalAnimation2dData.Name}' has {directionalAnimation2dData.Directions.Count} directions, but {animations.Count} animations were given.",
                nameof(animations));
        }

        _animations = new Animation2dData[animations.Count];
        for (var index = 0; index < _animations.Length; index++)
        {
            _animations[index] = animations[index]
                ?? throw new ArgumentException($"Directional animation '{directionalAnimation2dData.Name}', direction {index + 1}: the animation is null.", nameof(animations));
        }

        DirectionalAnimation2dData = directionalAnimation2dData;
        LeadAnimation = new Animation2d(_animations[0]);
    }

    public DirectionalAnimation2dData DirectionalAnimation2dData { get; }

    /// <summary>The animation of the first direction: it drives the time, the events and the collisions, whatever the camera.</summary>
    public Animation2d LeadAnimation { get; }

    /// <summary>The animation of each direction, in the order of the set.</summary>
    public IReadOnlyList<Animation2dData> Animations => _animations;

    /// <summary>
    /// Warns, once for each set loaded, about every direction that does not last as long as the first one or does not play the
    /// same way: the first direction decides, so the others are cut or held on their last image.
    /// </summary>
    internal void ReportTimingDifferences()
    {
        if (DirectionalAnimation2dData.TimingDifferencesReported)
        {
            return;
        }

        DirectionalAnimation2dData.TimingDifferencesReported = true;
        var lead = _animations[0];
        var leadDuration = lead.GetDurationSeconds();
        for (var index = 1; index < _animations.Length; index++)
        {
            var animation = _animations[index];
            var duration = animation.GetDurationSeconds();
            if (MathF.Abs(duration - leadDuration) > DurationToleranceSeconds || animation.AnimationType != lead.AnimationType)
            {
                Logs.WriteWarning(string.Create(CultureInfo.InvariantCulture,
                    $"Directional animation '{DirectionalAnimation2dData.Name}', direction {index + 1}: '{animation.Name}' lasts {duration:0.###} s ({animation.AnimationType}), but the first direction, '{lead.Name}', lasts {leadDuration:0.###} s ({lead.AnimationType}) and decides."));
            }
        }
    }
}
