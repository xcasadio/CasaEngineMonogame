using CasaEngine.Core.Math;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Animations;

/// <summary>
/// The render pose of a skinned mesh whose entity is drawn interpolated (ADR-0323): the local pose of each joint kept at the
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
/// step; the logic values outside a render scope (ADR-0351).
/// </remarks>
internal sealed class SkinnedMeshRenderPose : ISkinnedMeshPoseProvider, IRenderInterpolated
{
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
        _palette = new Matrix[runtime.SkinningPalette.Length];
        _dualQuaternionPalette = new Vector4[runtime.DualQuaternionSkinningPalette.Length];
        Array.Copy(runtime.SkinningPalette, _palette, _palette.Length);
        runtime.PrepareRenderPoseSampling();
        ReadPose(_current);
        Array.Copy(_current, _previous, _current.Length);
        _currentValues = ReadValues();
        _previousValues = _currentValues;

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
    /// the logic pose (ADR-0323). Set before the commit of its step; used for that step only. Ignored when the current state
    /// has been replaced by the time the step is captured, during a cross-fade, with an animation graph or an enabled layer,
    /// where the logic pose is drawn.
    /// </summary>
    public void SetRenderAnimationTime(float seconds)
    {
        _renderTime = seconds;
        _renderTimeState = _runtime.AnimationController.CurrentState;
    }

    public void CaptureStep(bool keepPrevious, float fromAlpha)
    {
        if (_captureSynchronously)
        {
            AdvancePrevious(keepPrevious, fromAlpha);
            CaptureCurrent(_renderTime, _renderTimeState);
            _renderTime = null;
            _renderTimeState = null;
            _drawnVersion = -1;
            return;
        }

        // A step still waiting for its pose takes the pose as it is now: no drawing came since it was committed.
        Flush();

        _pending = true;
        _pendingKeepPrevious = keepPrevious;
        _pendingFromAlpha = fromAlpha;
        _pendingRenderTime = _renderTime;
        _pendingRenderTimeState = _renderTimeState;
        _renderTime = null;
        _renderTimeState = null;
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
        }
    }

    private void AdvancePrevious(bool keepPrevious, float fromAlpha)
    {
        if (keepPrevious)
        {
            return;
        }

        // The material values are drawn by step: they take the step before whatever fromAlpha (ADR-0351).
        _previousValues = _currentValues;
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
