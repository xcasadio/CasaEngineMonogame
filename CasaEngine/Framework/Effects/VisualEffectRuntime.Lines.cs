using CasaEngine.Core.Logging;
using CasaEngine.Framework.Particles;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Effects;

/// <summary>The lines of the trail elements (ADR-0409).</summary>
public sealed partial class VisualEffectRuntime
{
    // The element a line names may come after it: the link and the clock are taken once every element is built.
    private bool BindLineSources(EffectAnchorData actionAnchor, out string failure)
    {
        failure = null;
        for (int index = 0; index < _elements.Count; index++)
        {
            ElementState state = _elements[index];
            if (state.Element is not VisualEffectTrailElement { Mode: VisualEffectTrailMode.Line, SourceElement: { } name })
            {
                continue;
            }

            // The validation made sure that the name is that of one mesh or particles element.
            for (int other = 0; other < _elements.Count; other++)
            {
                if (string.Equals(_elements[other].Element.Name, name, StringComparison.Ordinal))
                {
                    state.Source = _elements[other];
                    break;
                }
            }

            // A mesh or a particles element without an anchor takes that of the action, which the validation does not see.
            EffectAnchorData anchor = state.Source?.Element switch
            {
                VisualEffectMeshElement mesh => mesh.Anchor ?? actionAnchor,
                VisualEffectParticlesElement particles => particles.Anchor ?? actionAnchor,
                _ => null,
            };
            if (anchor?.Camera != null)
            {
                failure = $"effect '{_label}', element {index} ({DescribeElement(state.Element)}): source_element '{name}' "
                    + "is anchored to the camera: its frame has no place in the world.";
                return false;
            }

            state.TrailComponent.LineSource = new LineSource(this, state);
            DrawOnRenderClock(state, state.Source?.Render?.Clock);
        }

        return true;
    }

    // One step of a line: its head is moved with what it follows, or is lost.
    private void UpdateLine(ElementState state, double time)
    {
        Vector3 position;
        Quaternion rotation = Quaternion.Identity;
        bool axis = state.Trail.Alignment == RibbonAlignment.Axis;
        if (state.Source is { } source)
        {
            if (!IsShown(source))
            {
                state.TrailComponent.Lose();
                return;
            }

            Matrix world = source.Root.WorldMatrixWithScale;
            position = world.Translation;
            if (axis && !TryReadRigidRotation(world, out rotation))
            {
                rotation = Quaternion.Identity;
            }
        }
        else
        {
            AnchorState anchor = state.Anchor;
            if (!TryReadAnchor(state, anchor, out AnchorPlacement placement))
            {
                if (!anchor.LostWarned)
                {
                    anchor.LostWarned = true;
                    Logs.WriteWarning($"Visual effect '{_label}', element {state.Index} ({DescribeElement(state.Element)}): "
                        + $"{anchor.ReadFailure}; the line adds no point until it can be read.");
                }

                state.TrailComponent.Lose();
                return;
            }

            position = placement.Position;

            // The axes of the width are those of what is followed, without its scale; the world ones for a fixed position.
            if (axis && anchor.Sources != null
                && (!anchor.TryReadRigidFrame(_world, out _, out rotation, out _) || (anchor.Axes != EffectAnchorAxes.Bone && !anchor.TryReadRootAxes(out rotation))))
            {
                rotation = Quaternion.Identity;
            }
        }

        state.TrailComponent.Follow(position, axis ? Vector3.Normalize(Vector3.Transform(state.Trail.WidthAxis, rotation)) : Vector3.Zero, time);
    }

    // An element that ended at this step is read once more, where it arrived.
    private bool IsShown(ElementState source)
        => source.Entity != null
            && (source.Phase == ElementPhase.Active
                ? source.Entity.IsEnabled && (source.VisibleTrack == null || Evaluate(source.VisibleTrack, 1f).X >= 0.5f)
                : source.Phase == ElementPhase.Ended && source.EndStep == _step && source.Entity.IsEnabled);

    /// <summary>Where what a line follows is drawn: the anchor or the element, both read at the render time of the open scope.</summary>
    private sealed class LineSource(VisualEffectRuntime effect, ElementState state) : IEffectLineSource
    {
        public bool TryGetDrawnPosition(out Vector3 position)
        {
            if (state.Source is { } source)
            {
                position = source.Entity != null ? source.Root.WorldMatrixWithScale.Translation : default;
                return source.Entity != null;
            }

            bool read = state.Anchor.TryRead(effect._world, out AnchorPlacement placement, out _);
            position = placement.Position;
            return read;
        }
    }
}
