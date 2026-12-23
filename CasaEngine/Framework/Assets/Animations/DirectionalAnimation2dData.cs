using System.Globalization;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Common;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Assets.Animations;

/// <summary>
/// A set of 2D animations, one per angle around the entity (<c>.directionalAnim2d</c>). The view nearest to the angle of the
/// camera is shown; the first direction of the list drives the time, the events and the collisions, whatever the camera.
/// </summary>
public class DirectionalAnimation2dData : ObjectBase
{
    /// <summary>Two angles nearer than this are the same angle.</summary>
    public const float AngleToleranceDegrees = 0.001f;

    public DirectionalAnimation2dData()
    {
    }

    /// <summary>Additive constructor for callers assigning a deterministic id (see <see cref="ObjectBase(Guid)"/>).</summary>
    public DirectionalAnimation2dData(Guid id) : base(id)
    {
    }

    public List<DirectionalAnimation2dDirection> Directions { get; } = new();

    /// <summary>True once <see cref="DirectionalAnimation2d.ReportTimingDifferences"/> has looked at this set.</summary>
    internal bool TimingDifferencesReported { get; set; }

    /// <summary>
    /// Reads the document. A field that is missing or has the wrong type throws; what the directions say together is checked by
    /// <see cref="CollectErrors"/>, so that the editor can open and repair a set that the runtime refuses.
    /// </summary>
    /// <exception cref="InvalidDataException">A direction cannot be read. The message names the asset and the direction.</exception>
    public override void Load(JObject element)
    {
        base.Load(element);

        Directions.Clear();
        if (element["directions"] is not { } directionsNode)
        {
            return;
        }

        if (directionsNode is not JArray directionsArray)
        {
            throw new InvalidDataException($"Directional animation '{Name}': 'directions' is not a list.");
        }

        for (var index = 0; index < directionsArray.Count; index++)
        {
            Directions.Add(LoadDirection(directionsArray[index], index));
        }
    }

    private DirectionalAnimation2dDirection LoadDirection(JToken node, int index)
    {
        if (node is not JObject directionNode)
        {
            throw new InvalidDataException($"{DescribeDirection(index)} is not an object.");
        }

        if (directionNode["angle_degrees"] is not JValue { Type: JTokenType.Integer or JTokenType.Float } angleNode)
        {
            throw new InvalidDataException($"{DescribeDirection(index)}: 'angle_degrees' is missing or is not a finite number.");
        }

        if (directionNode["animation_id"] is not { } animationNode
            || !Guid.TryParse(animationNode.ToString(), out var animationId))
        {
            throw new InvalidDataException($"{DescribeDirection(index)}: 'animation_id' is missing or is not an id.");
        }

        var flipX = false;
        if (directionNode["flip_x"] is { } flipNode)
        {
            if (flipNode.Type != JTokenType.Boolean)
            {
                throw new InvalidDataException($"{DescribeDirection(index)}: 'flip_x' is not a boolean.");
            }

            flipX = flipNode.Value<bool>();
        }

        return new DirectionalAnimation2dDirection
        {
            AngleDegrees = angleNode.GetSingle(),
            AnimationId = animationId,
            FlipX = flipX,
        };
    }

    /// <summary>
    /// Adds to <paramref name="errors"/> every reason why the runtime refuses this set: no direction, an angle that is not a
    /// finite number, two equal angles, an animation that <paramref name="animationExists"/> does not know.
    /// </summary>
    public void CollectErrors(Func<Guid, bool> animationExists, List<string> errors)
    {
        ArgumentNullException.ThrowIfNull(animationExists);
        ArgumentNullException.ThrowIfNull(errors);

        if (Directions.Count == 0)
        {
            errors.Add($"Directional animation '{Name}' has no direction.");
            return;
        }

        for (var index = 0; index < Directions.Count; index++)
        {
            var direction = Directions[index];
            if (!animationExists(direction.AnimationId))
            {
                errors.Add($"{DescribeDirection(index)}: the animation '{direction.AnimationId}' is not in the asset catalog.");
            }

            if (!float.IsFinite(direction.AngleDegrees))
            {
                errors.Add($"{DescribeDirection(index)}: the angle is not a finite number.");
                continue;
            }

            for (var previousIndex = 0; previousIndex < index; previousIndex++)
            {
                var previousAngle = Directions[previousIndex].AngleDegrees;
                if (float.IsFinite(previousAngle)
                    && DirectionalAnimation2dAngles.Distance(previousAngle, direction.AngleDegrees) < AngleToleranceDegrees)
                {
                    errors.Add(string.Create(CultureInfo.InvariantCulture,
                        $"Directional animation '{Name}': the directions {previousIndex + 1} ({previousAngle}°) and {index + 1} ({direction.AngleDegrees}°) have the same angle."));
                }
            }
        }
    }

    private string DescribeDirection(int index) => $"Directional animation '{Name}', direction {index + 1}";
}
