using CasaEngine.Core.Logging;
using CasaEngine.Framework.Rendering.Captures;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Interpolation;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Effects;

// The named images of an effect that plays (ADR-0568).
public sealed partial class VisualEffectRuntime
{
    private readonly List<CaptureState> _captures = new();

    /// <summary>The image <paramref name="name"/> of this play, or null when the effect has none or when nothing can take it.</summary>
    internal SceneCapture FindCapture(string name) => FindCaptureState(name)?.Image?.Image;

    private CaptureState FindCaptureState(string name)
    {
        for (int index = 0; index < _captures.Count; index++)
        {
            if (string.Equals(_captures[index].Data.Name, name, StringComparison.Ordinal))
            {
                return _captures[index];
            }
        }

        return null;
    }

    // Before the elements are built, so that an effect never finds its own by their names.
    private bool ResolveCaptures(Vector3 up, out string failure)
    {
        for (int index = 0; index < _asset.Captures.Count; index++)
        {
            VisualEffectCapture data = _asset.Captures[index];
            var state = new CaptureState(data);
            if (!ResolveCaptureTargets(state, out failure) || !TryCreateAnchor(data.Camera.Anchor, up, out state.Anchor, out failure))
            {
                failure = $"effect '{_label}', captures.{data.Name}: {failure}";
                return false;
            }

            _captures.Add(state);
        }

        failure = null;
        return true;
    }

    private bool ResolveCaptureTargets(CaptureState state, out string failure)
    {
        failure = null;
        VisualEffectCapture data = state.Data;
        if (data.Group != null)
        {
            return true;
        }

        state.Targets = new Entity[data.Targets.Count];
        for (int index = 0; index < state.Targets.Length; index++)
        {
            if (!TryResolveTarget(data.Targets[index], childPath: null, out state.Targets[index], out failure))
            {
                return false;
            }

            if (state.Targets[index].IsEffectElement)
            {
                failure = $"the entity '{data.Targets[index]}' is an element of a visual effect: an image never shows one.";
                return false;
            }
        }

        return true;
    }

    // Once the elements are built: an image is taken on the clock of the first mesh that shows it.
    private void RequestCaptures()
    {
        SceneCaptureService service = _world.Game?.SceneCaptures;
        for (int index = 0; index < _captures.Count; index++)
        {
            CaptureState state = _captures[index];
            VisualEffectCapture data = state.Data;
            RenderInterpolationClock clock = _stepsPerSecond > 0 && _pendingReleases != null ? _directorClock : null;
            for (int elementIndex = 0; elementIndex < _elements.Count; elementIndex++)
            {
                if (_elements[elementIndex] is { Element: VisualEffectMeshElement mesh } element && UsesCapture(mesh, data.Name))
                {
                    clock = state.Users.Count == 0 ? element.Render?.Clock : clock;
                    state.Users.Add(element);
                }
            }

            if (service != null)
            {
                Vector3 background = data.Background ?? Vector3.Zero;
                var description = new SceneCaptureDescription(
                    $"{_label}.{data.Name}",
                    _world,
                    state.Targets,
                    CreateCamera(data.Camera),
                    data.PixelWidth,
                    data.PixelHeight,
                    data.Transparent ? null : new Color(background),
                    data.Group,
                    data.Update == VisualEffectCaptureUpdate.EveryFrame && state.Users.Count > 0);
                state.Image = new EffectCaptureState(service, description, clock);
                if (clock != null)
                {
                    // This state only holds the image until the last step of the meshes that show it was drawn.
                    state.Render = new EffectElementRenderState(_world, clock, this, null, null, null) { Capture = state.Image };
                    RenderClockElementCount++;
                }
            }

            foreach (ElementState user in state.Users)
            {
                var mesh = (VisualEffectMeshElement)user.Element;
                if (string.Equals(mesh.TextureCapture, data.Name, StringComparison.Ordinal))
                {
                    user.Draw.ShowImage(state.Image?.Image);
                }

                if (string.Equals(mesh.Anchor?.Capture, data.Name, StringComparison.Ordinal))
                {
                    user.Draw.ViewPlacement.Image = state.Image?.Image;
                }
            }
        }
    }

    private static bool UsesCapture(VisualEffectMeshElement mesh, string name)
        => string.Equals(mesh.TextureCapture, name, StringComparison.Ordinal) || string.Equals(mesh.Anchor?.Capture, name, StringComparison.Ordinal);

    // Its place comes at the start of the image.
    private static SceneCaptureCamera CreateCamera(VisualEffectCaptureCamera camera)
        => camera.Type == VisualEffectCaptureCameraType.View
            ? SceneCaptureCamera.OfView(Vector3.Zero, camera.Width, camera.Height)
            : new SceneCaptureCamera(Vector3.Zero, ComposeRotation(camera.RotationDegrees), camera.Width, camera.Height, camera.Near ?? 0f, camera.Far ?? 0f);

    // After the elements of the step, whose ends say whether an image is still shown.
    private void UpdateCaptures(double time)
    {
        for (int index = 0; index < _captures.Count; index++)
        {
            CaptureState state = _captures[index];
            if (!AtOrAfter(time, state.Data.StartSeconds))
            {
                continue;
            }

            if (state.Image == null)
            {
                if (!state.Warned)
                {
                    state.Warned = true;
                    Logs.WriteWarning($"Visual effect '{_label}', captures.{state.Data.Name}: nothing draws images here; the meshes that show it are not drawn.");
                }

                continue;
            }

            AnchorState anchor = state.Anchor;
            if (!anchor.HasLast || (anchor.Follow && state.Data.Update == VisualEffectCaptureUpdate.EveryFrame))
            {
                if (anchor.TryRead(_world, out AnchorPlacement placement, out _))
                {
                    anchor.Last = placement;
                    anchor.HasLast = true;
                }
                else if (!state.Warned)
                {
                    state.Warned = true;
                    string outcome = anchor.HasLast ? "its camera keeps its last place" : "the image waits";
                    Logs.WriteWarning($"Visual effect '{_label}', captures.{state.Data.Name}: {anchor.ReadFailure}; {outcome}.");
                }
            }

            if (anchor.HasLast)
            {
                state.Image.Show(state.IsShown, anchor.Last.Position, anchor.InheritBoneRotation ? anchor.Last.Rotation : Quaternion.Identity);
            }
        }
    }

    // With the elements: the last steps of the ones drawn on a clock still show their image (ADR-0378).
    private void EndCaptures(bool deferDrawnElements)
    {
        for (int index = _captures.Count - 1; index >= 0; index--)
        {
            CaptureState state = _captures[index];
            if (state.Render == null)
            {
                state.Image?.Release();
            }
            else if (deferDrawnElements)
            {
                state.Render.MarkEnded();
                _pendingReleases.Add(state.Render);
            }
            else
            {
                state.Render.Release();
            }
        }

        _captures.Clear();
    }

    private sealed class CaptureState(VisualEffectCapture data)
    {
        public VisualEffectCapture Data { get; } = data;

        /// <summary>The meshes that show the image or stand on its frame.</summary>
        public List<ElementState> Users { get; } = new();

        public Entity[] Targets;
        public AnchorState Anchor;
        public EffectCaptureState Image;
        public EffectElementRenderState Render;
        public bool Warned;

        /// <summary>True while a mesh shows the image, or is still to show it.</summary>
        public bool IsShown
        {
            get
            {
                for (int index = 0; index < Users.Count; index++)
                {
                    if (Users[index].Phase != ElementPhase.Ended)
                    {
                        return true;
                    }
                }

                return false;
            }
        }
    }
}
