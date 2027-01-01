using CasaEngine.Core.Math;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Animations;

/// <summary>
/// The render pose of a skinned mesh whose entity is drawn interpolated (ADR-0350): the local pose of each joint kept at the
/// two last committed steps, blended at the clock's <see cref="IRenderScope.Alpha"/> while its render scope is open, and
/// turned into the skinning palettes the renderer reads. The animation runtime is only read, never changed: its time, events,
/// signals, root motion and pose stay what the logic posed.
/// </summary>
/// <remarks>
/// A step is captured at commit on a synchronous clock. With deferred capture it is captured at the first drawing after
/// the commit, or at the next commit if there was no drawing. This lets a commit made before the mesh is updated take
/// the pose of its frame. Morph weights are not blended. Outside a render scope the provider gives the logic palettes.
/// The material values of the component (<see cref="SkinnedMaterialValues"/>) are captured with the pose, at the same instant,
/// and drawn by step: the values of the step before until <see cref="IRenderScope.Alpha"/> reaches 1, then those of the last
/// step; the logic values outside a render scope (ADR-0378).
/// A gesture of no duration that places the root notes the placement on the pose (<see cref="NotePlacement"/>). At the capture
/// of its step the pose judges whether its new pose compensates the jump of the root: if it does, the skeleton and the material
/// values are cut with the root and drawn at the pose of the step over the whole interval (ADR-0379). A placement on a step
/// in which the animation changed (a new state, target or graph of the controller since the capture of the step before) is
/// cut whole without that measure, as a drawing without interpolation shows it (ADR-0382).
/// </remarks>
internal sealed class SkinnedMeshRenderPose : ISkinnedMeshPoseProvider, IRenderInterpolated
{
    /// <summary>
    /// The mean jump of the joints under which a placement is not judged, in units of the space of the root's parent: it
    /// sets aside numerical noise and a division by zero; it does not measure what is visible (ADR-0379).
    /// </summary>
    internal const float PlacementMinimumJump = 1e-4f;

    /// <summary>A placement is compensated when cutting the skeleton leaves at most this share of the jump of the root alone (ADR-0379).</summary>
    internal const float PlacementCutRatio = 0.5f;

    private readonly SkinnedMeshAnimationRuntime _runtime;
    private readonly bool _captureSynchronously;
    private readonly SkeletonDefinition _skeleton;
    private readonly BoneTransform[] _previous;
    private readonly BoneTransform[] _current;
    private readonly SkeletonPoseLocal _drawnLocal;
    private readonly SkeletonPoseModel _drawnModel;
    private readonly Matrix[] _palette;
    private readonly Vector4[] _dualQuaternionPalette;
    private readonly SkinnedMeshComponent _materialSource;
    private SkinnedMaterialValues _previousValues;
    private SkinnedMaterialValues _currentValues;
    private readonly SteppedFlipbookImages _images = new();
    private bool _canUseDualQuaternion;
    private bool _pending;
    private bool _pendingKeepPrevious;
    private float? _renderTime;
    private AnimationState _renderTimeState;
    private float? _pendingRenderTime;
    private AnimationState _pendingRenderTimeState;
    private bool _pendingReset;
    private float _pendingFromAlpha = 1f;
    private int _drawnVersion = -1;
    private float _drawnAlpha;
    private readonly Vector3[] _placementJoints;
    private PlacementNote _note;
    private PlacementNote _pendingNote;

    // The animation of the controller at the last capture of a step (ADR-0382): the state it plays, or the target of its
    // cross-fade, and its graph. Compared by reference, at each CaptureStep only.
    private AnimationState _capturedAnimationState;
    private IAnimationGraphNode _capturedAnimationGraph;

    // A placement of the root noted in a step, judged at the capture of the step's pose (ADR-0379). FromAlpha, KeepPrevious
    // and Commit are those of the commit of the step, kept with the note while its capture waits in deferred mode, and so is
    // AnimationChanged, read at that commit (ADR-0382).
    private struct PlacementNote
    {
        public bool IsSet;
        public RenderTransformSample RootPrevious;
        public RenderTransformSample RootCurrent;
        public RenderTransformSample RootPlaced;
        public Matrix MeshToRoot;
        public bool KeepPrevious;
        public float FromAlpha;
        public int Commit;
        public bool AnimationChanged;
    }

    public SkinnedMeshRenderPose(SkinnedMeshAnimationRuntime runtime, IRenderScope scope, SkinnedMeshComponent materialSource = null)
    {
        _materialSource = materialSource;
        _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        Scope = scope ?? throw new ArgumentNullException(nameof(scope));
        _captureSynchronously = scope is RenderInterpolationClock { CaptureSkinnedPosesSynchronously: true };
        _skeleton = runtime.SkeletonDefinition;
        _previous = new BoneTransform[_skeleton.Count];
        _current = new BoneTransform[_skeleton.Count];
        _drawnLocal = new SkeletonPoseLocal(_skeleton);
        _drawnModel = new SkeletonPoseModel(_skeleton);
        _placementJoints = new Vector3[_skeleton.Count];
        _palette = new Matrix[runtime.SkinningPalette.Length];
        _dualQuaternionPalette = new Vector4[runtime.DualQuaternionSkinningPalette.Length];
        Array.Copy(runtime.SkinningPalette, _palette, _palette.Length);
        runtime.PrepareRenderPoseSampling();
        ReadPose(_current);
        Array.Copy(_current, _previous, _current.Length);
        _currentValues = ReadValues();
        _previousValues = _currentValues;
        if (_materialSource != null)
        {
            _images.Reset(_materialSource);
        }

        HasAnimationChanged();

        if (!_captureSynchronously)
        {
            // The first deferred pose is taken like a reset, once the frame is over.
            _pending = true;
            _pendingKeepPrevious = true;
            _pendingReset = true;
        }
    }

    /// <summary>The render scope of the clock this pose is attached to.</summary>
    public IRenderScope Scope { get; }

    /// <summary>The runtime whose pose this render pose follows.</summary>
    public SkinnedMeshAnimationRuntime Runtime => _runtime;

    internal Matrix GetDrawnJoint(int jointIndex)
    {
        RefreshDrawn();
        return _drawnModel.GetTransform(jointIndex);
    }

    /// <summary>The skinning palette: interpolated inside the render scope, the logic one outside.</summary>
    public Matrix[] SkinningPalette
    {
        get
        {
            if (!Scope.IsRenderScopeOpen)
            {
                return _runtime.SkinningPalette;
            }

            RefreshDrawn();
            return _palette;
        }
    }

    /// <summary>
    /// The material values to draw inside the render scope, those of the drawn step, with the capture of a committed step
    /// still waiting applied first, so that they are of the same step as the pose; false outside the scope, where the logic
    /// values are drawn, and for a pose built without its component.
    /// </summary>
    public bool TryGetDrawnMaterialValues(out SkinnedMaterialValues values)
    {
        if (_materialSource == null || !Scope.IsRenderScopeOpen)
        {
            values = default;
            return false;
        }

        Flush();
        values = Scope.Alpha >= 1f ? _currentValues : _previousValues;
        return true;
    }

    /// <summary>
    /// The held flipbook images to draw inside the render scope, those of the drawn step, like
    /// <see cref="TryGetDrawnMaterialValues"/>; null where the logic images are drawn.
    /// </summary>
    public int[] GetDrawnFlipbookImages()
    {
        if (_materialSource == null || !Scope.IsRenderScopeOpen)
        {
            return null;
        }

        Flush();
        return _images.Drawn(_materialSource, Scope.Alpha >= 1f);
    }

    /// <summary>The dual quaternion palette: interpolated inside the render scope, the logic one outside.</summary>
    public Vector4[] DualQuaternionSkinningPalette
    {
        get
        {
            if (!Scope.IsRenderScopeOpen)
            {
                return _runtime.DualQuaternionSkinningPalette;
            }

            RefreshDrawn();
            return _dualQuaternionPalette;
        }
    }

    /// <summary>Whether the drawn palette can be written as dual quaternions.</summary>
    public bool CanUseDualQuaternionSkinning
    {
        get
        {
            if (!Scope.IsRenderScopeOpen)
            {
                return _runtime.CanUseDualQuaternionSkinning;
            }

            RefreshDrawn();
            return _canUseDualQuaternion;
        }
    }

    /// <summary>The morphed vertices of the last step: morph weights are not interpolated.</summary>
    public VertexBuffer GetVertexBufferOverride(RiggedModel.RiggedModelMesh mesh, GraphicsDevice graphicsDevice, VertexDeclaration vertexDeclaration)
    {
        return _runtime.GetVertexBufferOverride(mesh, graphicsDevice, vertexDeclaration);
    }

    public Matrix GetMeshNodeTransform(RiggedModel.RiggedModelMesh mesh)
    {
        return _runtime.GetMeshNodeTransform(mesh);
    }

    /// <summary>
    /// Gives the time at which the pose of the next committed step is sampled on the clip of the current state, instead of
    /// the logic pose (ADR-0350). Set before the commit of its step; used for that step only. Ignored when the current state
    /// has been replaced by the time the step is captured, during a cross-fade, with an animation graph or an enabled layer,
    /// where the logic pose is drawn.
    /// </summary>
    public void SetRenderAnimationTime(float seconds)
    {
        _renderTime = seconds;
        _renderTimeState = _runtime.AnimationController.CurrentState;
    }

    /// <summary>
    /// Notes that a gesture of no duration placed the root of the entity in this step (ADR-0379): the states of the root at
    /// the last commit, before the placement resets them (<paramref name="rootPrevious"/>, <paramref name="rootCurrent"/>),
    /// the root as placed (<paramref name="rootPlaced"/>) and the matrix of the mesh in the space of the root. Nothing is
    /// captured: the placement is judged at the capture of the step. Several placements in a step keep the states before
    /// the first one and the root of the last one.
    /// </summary>
    internal void NotePlacement(in RenderTransformSample rootPrevious, in RenderTransformSample rootCurrent, in RenderTransformSample rootPlaced, in Matrix meshToRoot)
    {
        if (!_note.IsSet)
        {
            _note.IsSet = true;
            _note.RootPrevious = rootPrevious;
            _note.RootCurrent = rootCurrent;
        }

        _note.RootPlaced = rootPlaced;
        _note.MeshToRoot = meshToRoot;
    }

    /// <summary>Whether a placement noted in a step has its capture still waiting for the first drawing (deferred mode).</summary>
    internal bool HasPendingPlacement => _pendingNote.IsSet;

    /// <summary>Applies the capture of a committed step still waiting for the first drawing, with the placement it judges.</summary>
    internal void ApplyPendingCapture() => Flush();

    public void CaptureStep(bool keepPrevious, float fromAlpha)
    {
        // The number of the commit of this step: the clock counts it before it captures its targets.
        int commit = Scope is RenderInterpolationClock clock ? clock.CommitCount : 0;

        // Read at the commit, before any flush: a change of animation belongs to the step committed now (ADR-0382).
        bool animationChanged = HasAnimationChanged();
        if (_captureSynchronously)
        {
            AdvancePrevious(keepPrevious, fromAlpha);
            CaptureCurrent(_renderTime, _renderTimeState);
            _renderTime = null;
            _renderTimeState = null;
            if (_note.IsSet)
            {
                PlacementNote note = _note;
                _note = default;
                note.AnimationChanged = animationChanged;
                JudgePlacement(note, keepPrevious, fromAlpha, commit);
            }

            _drawnVersion = -1;
            return;
        }

        // A step still waiting for its pose takes the pose as it is now: no drawing came since it was committed. Its own
        // placement note is judged there, not the one of this step.
        Flush();

        _pending = true;
        _pendingKeepPrevious = keepPrevious;
        _pendingFromAlpha = fromAlpha;
        _pendingRenderTime = _renderTime;
        _pendingRenderTimeState = _renderTimeState;
        _renderTime = null;
        _renderTimeState = null;
        if (_note.IsSet)
        {
            _pendingNote = _note;
            _pendingNote.KeepPrevious = keepPrevious;
            _pendingNote.FromAlpha = fromAlpha;
            _pendingNote.Commit = commit;
            _pendingNote.AnimationChanged = animationChanged;
            _note = default;
            OnPlacementPending();
        }

        _drawnVersion = -1;
    }

    /// <summary>
    /// Draws the pose of the placement until the next step: captures it now in synchronous mode, or once the frame is
    /// over in deferred mode. Uses the render time for the placement if one was provided.
    /// </summary>
    public void Reset()
    {
        if (_captureSynchronously)
        {
            CaptureCurrent(_renderTime, _renderTimeState);
            _renderTime = null;
            _renderTimeState = null;
            Array.Copy(_current, _previous, _current.Length);
            _previousValues = _currentValues;
            _images.Cut();
            _drawnVersion = -1;
            return;
        }

        if (!_pending)
        {
            _pending = true;
            _pendingKeepPrevious = true;
            _pendingFromAlpha = 1f;
            _pendingRenderTime = null;
            _pendingRenderTimeState = null;
        }

        _pendingReset = true;
        _drawnVersion = -1;
    }

    // Takes the pose of a committed step, now that the frame that committed it is over.
    private void Flush()
    {
        if (!_pending)
        {
            return;
        }

        _pending = false;
        AdvancePrevious(_pendingKeepPrevious, _pendingFromAlpha);

        float? renderTime = _pendingRenderTime;
        AnimationState renderTimeState = _pendingRenderTimeState;
        if (renderTime == null && _pendingReset && _renderTime != null)
        {
            // A reset in a step whose render time is given (before its commit): the reset pose is that of the step too.
            renderTime = _renderTime;
            renderTimeState = _renderTimeState;
        }

        _pendingRenderTime = null;
        _pendingRenderTimeState = null;
        CaptureCurrent(renderTime, renderTimeState);

        if (_pendingReset)
        {
            _pendingReset = false;
            Array.Copy(_current, _previous, _current.Length);
            _previousValues = _currentValues;
            _images.Cut();
        }

        if (_pendingNote.IsSet)
        {
            PlacementNote note = _pendingNote;
            _pendingNote = default;
            JudgePlacement(note, note.KeepPrevious, note.FromAlpha, note.Commit);
        }
    }

    // Once the pose of the step is read: is the body drawn closer to what was drawn at the instant of the commit when the
    // skeleton is cut with the root? Measured in the space of the root's parent, scale included, by the mean distance of the
    // joints (ADR-0379). Cut, the skeleton and the material values are drawn at the pose of the step over the whole interval.
    // When the animation changed in the step, the body is cut as soon as the root alone moves it (ADR-0382): the jump with
    // the cut is not measured.
    private void JudgePlacement(in PlacementNote note, bool keepPrevious, float fromAlpha, int commit)
    {
        // What was drawn at the instant of the commit: the root blended at fromAlpha, as its render state does.
        RenderTransformSample rootBefore = keepPrevious ? note.RootPrevious : RenderTransformSample.Blend(note.RootPrevious, note.RootCurrent, fromAlpha);
        Matrix before = note.MeshToRoot * rootBefore.ToMatrix();
        Matrix placed = note.MeshToRoot * note.RootPlaced.ToMatrix();

        float rootJump = 0f;
        PoseModel(_previous);
        for (int joint = 0; joint < _placementJoints.Length; joint++)
        {
            Vector3 translation = _drawnModel.GetTransform(joint).Translation;
            Vector3 drawn = Vector3.Transform(translation, before);
            _placementJoints[joint] = drawn;
            rootJump += Vector3.Distance(Vector3.Transform(translation, placed), drawn);
        }

        _drawnVersion = -1;
        int count = _placementJoints.Length;
        if (count == 0)
        {
            return;
        }

        float cutJump = 0f;
        if (!note.AnimationChanged)
        {
            PoseModel(_current);
            for (int joint = 0; joint < _placementJoints.Length; joint++)
            {
                cutJump += Vector3.Distance(Vector3.Transform(_drawnModel.GetTransform(joint).Translation, placed), _placementJoints[joint]);
            }
        }

        if (!ShouldCut(rootJump / count, cutJump / count, note.AnimationChanged))
        {
            return;
        }

        Array.Copy(_current, _previous, _current.Length);
        _previousValues = _currentValues;
        _images.Cut();
        _materialSource?.HandFadeOverToRenderPose();
        RequestVisibilityCut(commit);
    }

    /// <summary>
    /// The rule of ADR-0379: the jump of the root alone (<paramref name="rootJump"/>) is over the minimum, and cutting the
    /// skeleton with it leaves at most <see cref="PlacementCutRatio"/> of it (<paramref name="cutJump"/>).
    /// </summary>
    internal static bool IsCompensated(float rootJump, float cutJump)
        => rootJump > PlacementMinimumJump && cutJump <= PlacementCutRatio * rootJump;

    /// <summary>
    /// The rule of ADR-0382 over that of ADR-0379: a placement whose root alone jumps by more than the minimum is cut whole
    /// when the animation changed in its step (<paramref name="cutJump"/> is not read then), or when it is compensated.
    /// </summary>
    internal static bool ShouldCut(float rootJump, float cutJump, bool animationChanged)
        => animationChanged ? rootJump > PlacementMinimumJump : IsCompensated(rootJump, cutJump);

    // Whether the animation of the controller changed since the last call, which keeps it (ADR-0382): a new state or a new
    // target of a cross-fade (Play, CrossFade, the same clip played again), a new graph, or a stop. The end of a cross-fade
    // keeps the same object, and a seek, a pause, a speed or a layer keep the state. Two reads of properties, no allocation.
    private bool HasAnimationChanged()
    {
        AnimationController controller = _runtime.AnimationController;
        AnimationState state = controller.TargetState ?? controller.CurrentState;
        IAnimationGraphNode graph = controller.GraphRoot;
        bool changed = !ReferenceEquals(state, _capturedAnimationState) || !ReferenceEquals(graph, _capturedAnimationGraph);
        _capturedAnimationState = state;
        _capturedAnimationGraph = graph;
        return changed;
    }

    // The drawn visibility of the root is cut with the body (ADR-0379), by the number of the commit of the step: the
    // pose reaches the root through its component, and the clock through its scope.
    private void RequestVisibilityCut(int commit)
    {
        if (Scope is RenderInterpolationClock clock)
        {
            _materialSource?.Owner?.RootComponent?.CutDrawnVisibility(clock, commit);
        }
    }

    // A placement waits for the first drawing to be judged: a reading of the drawn visibility of the root applies it first.
    private void OnPlacementPending()
    {
        _materialSource?.Owner?.RootComponent?.MarkPlacementCapturePending();
    }

    private void PoseModel(BoneTransform[] pose)
    {
        for (int index = 0; index < pose.Length; index++)
        {
            _drawnLocal.SetTransformDirect(index, pose[index]);
        }

        _drawnLocal.MarkDirtyFrom(0);
        _drawnModel.UpdateFromLocalPose(_drawnLocal);
    }

    private void AdvancePrevious(bool keepPrevious, float fromAlpha)
    {
        if (keepPrevious)
        {
            return;
        }

        // The material values are drawn by step: they take the step before whatever fromAlpha (ADR-0378).
        _previousValues = _currentValues;
        _images.Advance();
        if (fromAlpha >= 1f)
        {
            Array.Copy(_current, _previous, _current.Length);
            return;
        }

        for (int index = 0; index < _current.Length; index++)
        {
            _previous[index] = Blend(_previous[index], _current[index], fromAlpha);
        }
    }

    private void CaptureCurrent(float? renderTime, AnimationState renderTimeState)
    {
        if (renderTime is not float seconds || !_runtime.TrySampleRenderPose(renderTimeState, seconds, _current))
        {
            ReadPose(_current);
        }

        _currentValues = ReadValues();
        if (_materialSource != null)
        {
            _images.Capture(_materialSource);
        }
    }

    private SkinnedMaterialValues ReadValues() => _materialSource?.LogicMaterialValues ?? default;

    private void ReadPose(BoneTransform[] destination)
    {
        var pose = _runtime.LocalPose;
        for (int index = 0; index < destination.Length; index++)
        {
            destination[index] = pose.GetTransform(index);
        }
    }

    private void RefreshDrawn()
    {
        Flush();

        float alpha = Scope.Alpha;
        if (_drawnVersion == Scope.RenderScopeVersion && _drawnAlpha == alpha)
        {
            return;
        }

        _drawnVersion = Scope.RenderScopeVersion;
        _drawnAlpha = alpha;

        for (int index = 0; index < _current.Length; index++)
        {
            var drawn = alpha >= 1f ? _current[index] : alpha <= 0f ? _previous[index] : Blend(_previous[index], _current[index], alpha);
            _drawnLocal.SetTransformDirect(index, drawn);
        }

        _drawnLocal.MarkDirtyFrom(0);
        _drawnModel.UpdateFromLocalPose(_drawnLocal);

        for (int jointIndex = 0; jointIndex < _skeleton.Count; jointIndex++)
        {
            int paletteIndex = _skeleton.GetJoint(jointIndex).SkinPaletteIndex;
            if ((uint)paletteIndex < (uint)_palette.Length)
            {
                _palette[paletteIndex] = _drawnModel.GetSkinningTransform(jointIndex);
            }
        }

        _canUseDualQuaternion = DualQuaternion.TryWriteSkinningPalette(_palette, _dualQuaternionPalette);
    }

    private static BoneTransform Blend(in BoneTransform from, in BoneTransform to, float amount)
    {
        return new BoneTransform(
            Vector3.Lerp(from.Translation, to.Translation, amount),
            Quaternion.Slerp(from.Rotation, to.Rotation, amount),
            Vector3.Lerp(from.Scale, to.Scale, amount));
    }
}
