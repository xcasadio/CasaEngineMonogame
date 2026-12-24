using CasaEngine.Core.Logging;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Scene.CameraOcclusion;

/// <summary>
/// Tests the camera occluders of a world against the camera of each view the world is drawn in (ADR-0394). The game advances
/// it once per draw (<see cref="BeginFrame"/>), before the views are drawn; <see cref="World.World.Draw(in RenderFrame, bool)"/>
/// then tests every active marker for its view and leaves the answer on the marker for the meshes of its entity, for the
/// time of that draw only. A view that edits the world, or a frame without a camera, makes nothing give way.
/// <para/>
/// The state of a marker is kept per camera: two views of the same camera share it. The camera volume of a view is the
/// larger of its own and of the largest one the camera had in the views of the previous frame, so that every view of a
/// camera gives the same answer. Nothing is allocated per frame once each pair of a marker and a camera has been met.
/// </summary>
public sealed class CameraOccluderSystem
{
    /// <summary>A pair of a marker and a camera not tested for this long goes back to the pool.</summary>
    public const float PairExpirySeconds = 2f;

    /// <summary>The kept target of a camera is used only within this angle of the drawn view axis (ADR-0394 D4).</summary>
    public const float KeptTargetToleranceDegrees = 5f;

    private const int DebugCircleSegments = 24;

    // A fading visibility this close to a bound is the bound: the sum of the steps of a fade may miss it by a rounding error.
    private const float VisibilitySnap = 1e-4f;

    private static readonly float KeptTargetMinimumCosine = MathF.Cos(MathHelper.ToRadians(KeptTargetToleranceDegrees));

    private readonly List<CameraOccluderComponent> _occluders = new();
    private readonly List<CameraSlot> _cameras = new();
    private readonly Stack<CameraOcclusionPair> _pairPool = new();
    private long _frame;
    private float _frameSeconds;

    // What the last game view tested, for the debug drawing (World.DisplayCameraOccluders).
    private bool _debugHasView;
    private Vector3 _debugEye;
    private bool _debugHasPoint;
    private Vector3 _debugPoint;
    private float _debugVolumeRadius;

    internal CameraOccluderSystem()
    {
    }

    /// <summary>The active markers of the world, in registration order.</summary>
    public IReadOnlyList<CameraOccluderComponent> Occluders => _occluders;

    /// <summary>Markers tested by the last view drawn.</summary>
    public int LastViewOccludersTested { get; private set; }

    /// <summary>Triangles tested by the last view drawn.</summary>
    public int LastViewTrianglesTested { get; private set; }

    /// <summary>Markers whose meshes gave way in the last view drawn.</summary>
    public int LastViewOccludersHidden { get; private set; }

    /// <summary>Markers whose meshes were fading, out or in, in the last view drawn (response <see cref="CameraOccluderResponse.Dither"/>).</summary>
    public int LastViewOccludersFaded { get; private set; }

    /// <summary>
    /// The visibility the meshes of <paramref name="occluder"/> had in the last view of <paramref name="camera"/>: 1 drawn, 0
    /// given way, in between while they fade (response <see cref="CameraOccluderResponse.Dither"/>); 1 when the pair was never
    /// tested or has expired.
    /// </summary>
    public float GetVisibility(CameraOccluderComponent occluder, CameraComponent camera)
    {
        if (occluder == null)
        {
            return 1f;
        }

        List<CameraOcclusionPair> pairs = occluder.Pairs;
        for (int index = 0; index < pairs.Count; index++)
        {
            if (ReferenceEquals(pairs[index].Camera, camera))
            {
                return pairs[index].Visibility;
            }
        }

        return 1f;
    }

    internal void Register(CameraOccluderComponent occluder)
    {
        if (_occluders.Contains(occluder))
        {
            return;
        }

        _occluders.Add(occluder);
        Entity owner = occluder.Owner;
        if (owner.CameraOccluder == null)
        {
            owner.CameraOccluder = occluder;
        }
        else if (!ReferenceEquals(owner.CameraOccluder, occluder))
        {
            Logs.WriteWarning($"Entity '{owner.Name}' has more than one CameraOccluderComponent; '{occluder.Name}' is ignored (ADR-0394).");
        }
    }

    internal void Unregister(CameraOccluderComponent occluder)
    {
        if (!_occluders.Remove(occluder))
        {
            return;
        }

        List<CameraOcclusionPair> pairs = occluder.Pairs;
        for (int index = 0; index < pairs.Count; index++)
        {
            Release(pairs[index]);
        }

        pairs.Clear();
        occluder.ResetViewState();

        Entity owner = occluder.Owner;
        if (owner != null && ReferenceEquals(owner.CameraOccluder, occluder))
        {
            owner.CameraOccluder = null;
            for (int index = 0; index < _occluders.Count; index++)
            {
                if (ReferenceEquals(_occluders[index].Owner, owner))
                {
                    owner.CameraOccluder = _occluders[index];
                    break;
                }
            }
        }
    }

    /// <summary>
    /// Advances the state of every marker by <paramref name="elapsedSeconds"/>, the unscaled time of the game frame: once per
    /// draw of the game, before its views are drawn (ADR-0394 D9). A negative or non-finite time counts as zero.
    /// </summary>
    public void BeginFrame(float elapsedSeconds)
    {
        float seconds = float.IsFinite(elapsedSeconds) && elapsedSeconds > 0f ? elapsedSeconds : 0f;
        _frame++;
        _frameSeconds = seconds;

        for (int occluderIndex = 0; occluderIndex < _occluders.Count; occluderIndex++)
        {
            List<CameraOcclusionPair> pairs = _occluders[occluderIndex].Pairs;
            for (int index = pairs.Count - 1; index >= 0; index--)
            {
                CameraOcclusionPair pair = pairs[index];
                pair.SecondsUnseen += seconds;
                if (pair.SecondsUnseen > PairExpirySeconds)
                {
                    pairs.RemoveAt(index);
                    Release(pair);
                    continue;
                }

                if (pair.HadHit)
                {
                    pair.SecondsSinceHit += seconds;
                }
            }
        }

        for (int index = _cameras.Count - 1; index >= 0; index--)
        {
            CameraSlot slot = _cameras[index];
            slot.SecondsUnseen += seconds;
            if (slot.SecondsUnseen > PairExpirySeconds)
            {
                _cameras.RemoveAt(index);
                continue;
            }

            slot.PreviousNearRadius = slot.CurrentNearRadius;
            slot.CurrentNearRadius = 0f;
        }
    }

    /// <summary>
    /// Tests every active marker for the view of <paramref name="frame"/> and leaves the answer on it until
    /// <see cref="EndView"/>. Called by the world at the start of its draw; nothing gives way with
    /// <paramref name="drawHiddenEntities"/> (a view that edits the world) or without a camera.
    /// </summary>
    internal void BeginView(in RenderFrame frame, bool drawHiddenEntities)
    {
        LastViewOccludersTested = 0;
        LastViewTrianglesTested = 0;
        LastViewOccludersHidden = 0;
        LastViewOccludersFaded = 0;

        CameraComponent camera = frame.Camera;
        if (drawHiddenEntities || camera == null || _occluders.Count == 0)
        {
            return;
        }

        CameraSlot slot = GetSlot(camera);
        slot.SecondsUnseen = 0f;
        float nearRadius = CameraOcclusionGeometry.NearPlaneCornerDistance(frame.Projection);
        slot.CurrentNearRadius = MathF.Max(slot.CurrentNearRadius, nearRadius);
        float volumeRadius = MathF.Max(nearRadius, slot.PreviousNearRadius);

        // Without the shakes of the camera (ADR-0417): scenery at the limit would flicker with the picture.
        Vector3 eye = frame.UnshakenCameraPosition;
        if (slot.PointFrame != _frame || slot.PointCutCount != camera.CutCount)
        {
            // Read once per frame, and again after a cut.
            slot.PointFrame = _frame;
            slot.PointCutCount = camera.CutCount;
            slot.HasPoint = TryGetAimedPoint(camera, eye, frame.UnshakenView, out slot.Point);
        }

        _debugHasView = true;
        _debugEye = eye;
        _debugHasPoint = slot.HasPoint;
        _debugPoint = slot.Point;
        _debugVolumeRadius = volumeRadius;

        int triangles = 0;
        for (int index = 0; index < _occluders.Count; index++)
        {
            CameraOccluderComponent occluder = _occluders[index];
            occluder.LastTestedHit = CameraOcclusionHit.None;
            Entity owner = occluder.Owner;
            if (owner == null || !ReferenceEquals(owner.CameraOccluder, occluder) || !owner.IsDrawnVisibleInHierarchy)
            {
                continue;
            }

            Vector3 segmentEnd = default;
            bool hasSegment = occluder.BlockSegment && slot.HasPoint
                && CameraOcclusionGeometry.TryShortenSegment(eye, slot.Point, occluder.TargetClearance, out segmentEnd);
            var probe = new CameraOcclusionProbe(
                hasSegment,
                eye,
                segmentEnd,
                occluder.BlockCameraVolume,
                eye,
                volumeRadius + occluder.CameraRadius);

            LastViewOccludersTested++;
            int meshes = 0;
            CameraOcclusionHit hit = probe.IsEmpty ? CameraOcclusionHit.None : TestEntity(owner, occluder, in probe, ref meshes, ref triangles);
            if (meshes == 0)
            {
                occluder.NoteNoOwnMesh();
            }

            CameraOcclusionPair pair = GetPair(occluder, camera);
            int cuts = camera.CutCount;
            if (pair.Frame != _frame)
            {
                // The fade advances once per frame, by the time since the pair was last drawn, so a camera drawn again after
                // a pause has gone on fading meanwhile; every view of the frame starts from the visibility the previous frame
                // ended with. A picture with no continuity with an earlier one takes its final visibility at once (ADR-0394
                // D11): a new pair (first picture of the camera, a view switched to it, marker enabled again, pair expired) or a
                // cut of the camera.
                pair.SnapThisFrame = pair.Frame < 0 || pair.SeenCutCount != cuts;
                pair.StepSeconds = pair.SecondsUnseen;
                pair.Frame = _frame;
                pair.HitThisFrame = false;
                pair.VolumeHitThisFrame = false;
                pair.StartVisibility = pair.Visibility;
                if (pair.SnapThisFrame)
                {
                    // The hits of an earlier picture do not hold the meshes hidden for show_delay_seconds.
                    pair.HadHit = false;
                }
            }
            else if (pair.SeenCutCount != cuts)
            {
                // A cut between two views of the same frame: only the hits after it count.
                pair.SnapThisFrame = true;
                pair.HitThisFrame = false;
                pair.VolumeHitThisFrame = false;
                pair.HadHit = false;
            }

            pair.SeenCutCount = cuts;
            pair.SecondsUnseen = 0f;
            if (hit != CameraOcclusionHit.None)
            {
                pair.HitThisFrame = true;
                pair.HadHit = true;
                pair.SecondsSinceHit = 0f;
                if ((hit & CameraOcclusionHit.CameraVolume) != 0)
                {
                    pair.VolumeHitThisFrame = true;
                }
            }

            // A hit of any view of the camera during the frame counts for all of them (ADR-0394 D9); after the last hit the
            // meshes stay hidden for show_delay_seconds.
            bool hidden = pair.HitThisFrame || (pair.HadHit && pair.SecondsSinceHit < occluder.ShowDelaySeconds);
            pair.Visibility = pair.SnapThisFrame
                ? (hidden ? 0f : 1f)
                : StepVisibility(pair.StartVisibility, hidden, pair.VolumeHitThisFrame, occluder.Response,
                    occluder.FadeOutSeconds, occluder.FadeInSeconds, pair.StepSeconds);
            occluder.SetViewState(pair.Visibility, hit);
            if (pair.Visibility <= 0f)
            {
                LastViewOccludersHidden++;
            }
            else if (pair.Visibility < 1f)
            {
                LastViewOccludersFaded++;
            }
        }

        LastViewTrianglesTested = triangles;
    }

    /// <summary>Adds the counters of the last view drawn to <paramref name="stats"/> (ADR-0394).</summary>
    internal void AddLastViewStats(RenderStats stats)
    {
        if (stats == null)
        {
            return;
        }

        stats.CameraOccludersTested += LastViewOccludersTested;
        stats.CameraOccluderTrianglesTested += LastViewTrianglesTested;
        stats.CameraOccludersHidden += LastViewOccludersHidden;
        stats.CameraOccludersFaded += LastViewOccludersFaded;
    }

    /// <summary>
    /// The visibility of the meshes of a marker after <paramref name="seconds"/> (ADR-0394 D9, D11): with
    /// <see cref="CameraOccluderResponse.Hide"/>, 0 when hidden and 1 otherwise; with <see cref="CameraOccluderResponse.Dither"/>,
    /// <paramref name="start"/> moved linearly towards 0 in <paramref name="fadeOutSeconds"/> while hidden and towards 1 in
    /// <paramref name="fadeInSeconds"/> otherwise, so a fade that turns back starts from the current value. The camera volume
    /// hides at once (D6), and a fade time of 0 is immediate. The bounds are returned exactly.
    /// </summary>
    internal static float StepVisibility(
        float start,
        bool hidden,
        bool cameraVolumeHit,
        CameraOccluderResponse response,
        float fadeOutSeconds,
        float fadeInSeconds,
        float seconds)
    {
        float target = hidden ? 0f : 1f;
        float duration = hidden ? fadeOutSeconds : fadeInSeconds;
        if (response != CameraOccluderResponse.Dither || (hidden && cameraVolumeHit) || !(duration > 0f))
        {
            return target;
        }

        float step = MathF.Max(0f, seconds) / duration;
        float visibility = hidden ? start - step : start + step;
        if (visibility <= VisibilitySnap)
        {
            return 0f;
        }

        return visibility >= 1f - VisibilitySnap ? 1f : visibility;
    }

    /// <summary>
    /// Draws in 3D lines what the last game view tested (ADR-0394 D13): the segment from the eye to the aimed point in yellow,
    /// the camera volume as three circles in cyan, and the bounds of each marked entity touched, red when the camera volume
    /// touched it and orange when only the segment crossed it. A view that edits the world tests nothing: it shows the last game
    /// view. The camera volume is drawn without the <see cref="CameraOccluderComponent.CameraRadius"/> of the markers.
    /// </summary>
    internal void DebugDraw(Line3dRendererComponent lines)
    {
        if (lines == null || !_debugHasView)
        {
            return;
        }

        if (_debugHasPoint)
        {
            lines.AddLine(_debugEye, _debugPoint, Color.Yellow);
        }

        DrawCircle(lines, _debugEye, Vector3.UnitX, Vector3.UnitY, _debugVolumeRadius, Color.Cyan);
        DrawCircle(lines, _debugEye, Vector3.UnitX, Vector3.UnitZ, _debugVolumeRadius, Color.Cyan);
        DrawCircle(lines, _debugEye, Vector3.UnitY, Vector3.UnitZ, _debugVolumeRadius, Color.Cyan);

        for (int index = 0; index < _occluders.Count; index++)
        {
            CameraOccluderComponent occluder = _occluders[index];
            CameraOcclusionHit hit = occluder.LastTestedHit;
            if (hit == CameraOcclusionHit.None || occluder.Owner == null)
            {
                continue;
            }

            Color color = (hit & CameraOcclusionHit.CameraVolume) != 0 ? Color.Red : Color.Orange;
            DrawBox(lines, occluder.Owner.GetBoundingBox(), color);
        }
    }

    private static void DrawCircle(Line3dRendererComponent lines, Vector3 center, Vector3 axisA, Vector3 axisB, float radius, Color color)
    {
        Vector3 previous = center + axisA * radius;
        for (int segment = 1; segment <= DebugCircleSegments; segment++)
        {
            float angle = MathHelper.TwoPi * segment / DebugCircleSegments;
            Vector3 next = center + (axisA * MathF.Cos(angle) + axisB * MathF.Sin(angle)) * radius;
            lines.AddLine(previous, next, color);
            previous = next;
        }
    }

    private static void DrawBox(Line3dRendererComponent lines, BoundingBox box, Color color)
    {
        Vector3 a = box.Min;
        Vector3 b = box.Max;
        Vector3 p000 = a, p100 = new(b.X, a.Y, a.Z), p010 = new(a.X, b.Y, a.Z), p110 = new(b.X, b.Y, a.Z);
        Vector3 p001 = new(a.X, a.Y, b.Z), p101 = new(b.X, a.Y, b.Z), p011 = new(a.X, b.Y, b.Z), p111 = b;
        lines.AddLine(p000, p100, color);
        lines.AddLine(p100, p110, color);
        lines.AddLine(p110, p010, color);
        lines.AddLine(p010, p000, color);
        lines.AddLine(p001, p101, color);
        lines.AddLine(p101, p111, color);
        lines.AddLine(p111, p011, color);
        lines.AddLine(p011, p001, color);
        lines.AddLine(p000, p001, color);
        lines.AddLine(p100, p101, color);
        lines.AddLine(p110, p111, color);
        lines.AddLine(p010, p011, color);
    }

    /// <summary>Gives every marker back its full visibility at the end of a view: outside a world draw nothing gives way.</summary>
    internal void EndView()
    {
        for (int index = 0; index < _occluders.Count; index++)
        {
            _occluders[index].ResetViewState();
        }
    }

    /// <summary>
    /// The point the camera aims at (ADR-0394 D4): the point of a <see cref="CameraOcclusionTargetComponent"/> of the camera's
    /// entity when it has one, kept when it is in front of the eye; else the kept target of a perspective camera, moved into
    /// the world by the drawn world matrix of the camera's parent and kept only within
    /// <see cref="KeptTargetToleranceDegrees"/> of the drawn view axis, since a direct turn of the camera does not clear it;
    /// else no point.
    /// </summary>
    internal static bool TryGetAimedPoint(CameraComponent camera, Vector3 eye, in Matrix view, out Vector3 point)
    {
        Vector3 forward = new Vector3(-view.M13, -view.M23, -view.M33);
        float forwardLength = forward.Length();
        if (!(forwardLength > 0f) || !float.IsFinite(forwardLength))
        {
            point = default;
            return false;
        }

        forward /= forwardLength;

        CameraOcclusionTargetComponent target = camera.Owner?.GetComponent<CameraOcclusionTargetComponent>();
        if (target != null && target.IsActiveInWorld)
        {
            return target.TryGetAimedPoint(camera.Owner.World, out point) && Vector3.Dot(point - eye, forward) > 0f;
        }

        if (camera is PerspectiveCameraComponent perspective && perspective.KeptTarget is Vector3 kept)
        {
            point = Vector3.Transform(kept, camera.ComposeWorldMatrixWithScale(Matrix.Identity));
            Vector3 toPoint = point - eye;
            float distance = toPoint.Length();
            return distance > 0f && float.IsFinite(distance) && Vector3.Dot(toPoint, forward) >= KeptTargetMinimumCosine * distance;
        }

        point = default;
        return false;
    }

    // The meshes of the entity itself: its scene components and those of its component list, with their scene children;
    // child entities are not walked (ADR-0394 D1). The camera volume answers for the whole entity, so its first hit ends the walk.
    private static CameraOcclusionHit TestEntity(Entity entity, CameraOccluderComponent occluder, in CameraOcclusionProbe probe, ref int meshes, ref int triangles)
    {
        CameraOcclusionHit hit = TestTree(entity.RootComponent, occluder, in probe, ref meshes, ref triangles);
        IReadOnlyList<EntityComponent> components = entity.ComponentList;
        for (int index = 0; index < components.Count && (hit & CameraOcclusionHit.CameraVolume) == 0; index++)
        {
            if (components[index] is SceneComponent component && !ReferenceEquals(component, entity.RootComponent))
            {
                hit |= TestTree(component, occluder, in probe, ref meshes, ref triangles);
            }
        }

        return hit;
    }

    private static CameraOcclusionHit TestTree(SceneComponent component, CameraOccluderComponent occluder, in CameraOcclusionProbe probe, ref int meshes, ref int triangles)
    {
        if (component == null)
        {
            return CameraOcclusionHit.None;
        }

        var hit = CameraOcclusionHit.None;
        bool byTriangles = occluder.Test == CameraOccluderTest.Triangles;
        if (component is StaticModelSubMeshComponent subMesh && subMesh.ModelMesh != null)
        {
            meshes++;
            if (byTriangles && subMesh.ModelMesh.PrimitiveType != PrimitiveType.TriangleList)
            {
                occluder.NoteBoundsOnly(subMesh.Name);
            }

            Matrix world = subMesh.WorldMatrixWithScale;
            hit |= CameraOcclusionGeometry.TestStaticMesh(in probe, subMesh.ModelMesh, in world, byTriangles, ref triangles);
        }
        else if (component is SkinnedMeshComponent skinned && skinned.SkinnedMesh != null)
        {
            meshes++;
            if (byTriangles)
            {
                occluder.NoteBoundsOnly(skinned.Name);
            }

            hit |= CameraOcclusionGeometry.TestWorldBox(in probe, skinned.GetBoundingBox());
        }

        List<SceneComponent> children = component.Children;
        for (int index = 0; index < children.Count && (hit & CameraOcclusionHit.CameraVolume) == 0; index++)
        {
            hit |= TestTree(children[index], occluder, in probe, ref meshes, ref triangles);
        }

        return hit;
    }

    private CameraSlot GetSlot(CameraComponent camera)
    {
        for (int index = 0; index < _cameras.Count; index++)
        {
            if (ReferenceEquals(_cameras[index].Camera, camera))
            {
                return _cameras[index];
            }
        }

        var slot = new CameraSlot { Camera = camera, PointFrame = -1 };
        _cameras.Add(slot);
        return slot;
    }

    private CameraOcclusionPair GetPair(CameraOccluderComponent occluder, CameraComponent camera)
    {
        List<CameraOcclusionPair> pairs = occluder.Pairs;
        for (int index = 0; index < pairs.Count; index++)
        {
            if (ReferenceEquals(pairs[index].Camera, camera))
            {
                return pairs[index];
            }
        }

        CameraOcclusionPair pair = _pairPool.Count > 0 ? _pairPool.Pop() : new CameraOcclusionPair();
        pair.Camera = camera;
        pair.Frame = -1;
        pairs.Add(pair);
        return pair;
    }

    private void Release(CameraOcclusionPair pair)
    {
        pair.Camera = null;
        pair.Frame = -1;
        pair.HitThisFrame = false;
        pair.HadHit = false;
        pair.SecondsSinceHit = 0f;
        pair.SecondsUnseen = 0f;
        pair.VolumeHitThisFrame = false;
        pair.SnapThisFrame = false;
        pair.SeenCutCount = 0;
        pair.StepSeconds = 0f;
        pair.StartVisibility = 1f;
        pair.Visibility = 1f;
        _pairPool.Push(pair);
    }

    private sealed class CameraSlot
    {
        public CameraComponent Camera;
        public float CurrentNearRadius;
        public float PreviousNearRadius;
        public float SecondsUnseen;
        public long PointFrame;
        public int PointCutCount;
        public bool HasPoint;
        public Vector3 Point;
    }
}

/// <summary>The state of a camera occluder for one camera (ADR-0394 D9).</summary>
internal sealed class CameraOcclusionPair
{
    public CameraComponent Camera;
    public long Frame = -1;
    public bool HitThisFrame;
    public bool HadHit;
    public float SecondsSinceHit;
    public float SecondsUnseen;
    public bool VolumeHitThisFrame;
    public bool SnapThisFrame;
    public int SeenCutCount;
    public float StepSeconds;
    public float StartVisibility = 1f;
    public float Visibility = 1f;
}
