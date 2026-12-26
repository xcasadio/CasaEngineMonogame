using CasaEngine.Framework.Application;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Cameras;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.Framework.DebugTools.Internal;

/// <summary>
/// The free camera of the debug tools: another viewpoint for the picture of the game view (<see cref="RenderView.ViewpointOverride"/>),
/// never for the camera the game reads. It belongs to the game, not to a view, so it stays where it is across worlds, and it is
/// flown with the gestures of the editor viewport, in real time. No allocation per frame.
/// </summary>
internal sealed class FreeCamera
{
    internal const float DefaultSpeed = 10f;

    // Below this length of its horizontal part, a view direction is vertical and no longer says which way the camera heads.
    private const float VerticalTolerance = 1e-4f;

    private readonly CasaEngineGame _game;
    private readonly ViewportCameraNavigation _navigation = new() { FlySpeed = DefaultSpeed };

    // The distance to the pivot is the speed, so that panning and the wheel grow with it; the eye is what stays.
    private ViewportCameraState _state;
    private bool _hasPose;

    // The view that holds the viewpoint, or null.
    private RenderView _view;

    private KeyboardState _previousKeyboard;
    private MouseState _previousMouse;
    private bool _hasPreviousInput;

    public FreeCamera(CasaEngineGame game)
    {
        _game = game;
        _navigation.MinDistance = _navigation.MinFlySpeed;
        _navigation.MaxDistance = _navigation.MaxFlySpeed;
    }

    public float MinSpeed => _navigation.MinFlySpeed;

    public float MaxSpeed => _navigation.MaxFlySpeed;

    public bool IsOn { get; private set; }

    /// <summary>True when the keyboard and the mouse are the camera's.</summary>
    public bool IsCapturing => IsOn && _game.GameManager?.GameViews.Count > 0;

    /// <summary>World units per second.</summary>
    public float Speed
    {
        get => _navigation.FlySpeed;
        set
        {
            _navigation.FlySpeed = value;
            if (_hasPose)
            {
                SetEye(_state.Eye);
            }
        }
    }

    public void SetOn(bool isOn)
    {
        if (IsOn == isOn)
        {
            return;
        }

        IsOn = isOn;
        ForgetInput();
        if (isOn)
        {
            var view = TargetView();
            EnsurePose(view);
            Show(_hasPose ? view : null);
        }
        else
        {
            Show(null);
        }
    }

    /// <summary>Off, and the next time it starts from the viewpoint of the game again.</summary>
    public void Reset()
    {
        SetOn(false);
        _hasPose = false;
        Speed = DefaultSpeed;
    }

    /// <summary>Where the camera is, or would start from.</summary>
    public Vector3 Position => Pose().Eye;

    /// <summary>Degrees, from -180 to 180, growing to the right.</summary>
    public float Yaw => Math.Clamp(MathHelper.ToDegrees(MathHelper.WrapAngle(Pose().Yaw)), -180f, 180f);

    /// <summary>Degrees, from -90 to 90, growing upwards.</summary>
    public float Pitch => Math.Clamp(MathHelper.ToDegrees(Pose().Pitch), -90f, 90f);

    // The pose is only written while the camera is on: a session that ends restores the values it began with.
    public void SetPosition(Vector3 position)
    {
        if (IsOn && _hasPose)
        {
            SetEye(position);
            Show(_view);
        }
    }

    public void SetYaw(float degrees)
    {
        if (IsOn && _hasPose)
        {
            Vector3 eye = _state.Eye;
            _state.Yaw = MathHelper.ToRadians(degrees);
            SetEye(eye);
            Show(_view);
        }
    }

    public void SetPitch(float degrees)
    {
        if (IsOn && _hasPose)
        {
            Vector3 eye = _state.Eye;
            _state.Pitch = MathHelper.ToRadians(degrees);
            SetEye(eye);
            Show(_view);
        }
    }

    /// <summary>
    /// One frame: moves with the devices when they are given to a view of the game, then puts the viewpoint on the active view of
    /// the game.
    /// </summary>
    public void Update(in KeyboardState keyboard, in MouseState mouse, bool hasInput, float elapsedSeconds)
    {
        if (!IsOn)
        {
            return;
        }

        var view = TargetView();
        EnsurePose(view);
        if (!_hasPose)
        {
            return;
        }

        if (hasInput)
        {
            Navigate(keyboard, mouse, elapsedSeconds);
        }
        else
        {
            ForgetInput();
        }

        Show(view);
    }

    private void Navigate(in KeyboardState keyboard, in MouseState mouse, float elapsedSeconds)
    {
        if (!_hasPreviousInput)
        {
            _previousKeyboard = keyboard;
            _previousMouse = mouse;
            _hasPreviousInput = true;
        }

        var buttons = ViewportMouseButtons.None;
        if (mouse.LeftButton == ButtonState.Pressed)
        {
            buttons |= ViewportMouseButtons.Left;
        }

        if (mouse.RightButton == ButtonState.Pressed)
        {
            buttons |= ViewportMouseButtons.Right;
        }

        if (mouse.MiddleButton == ButtonState.Pressed)
        {
            buttons |= ViewportMouseButtons.Middle;
        }

        var input = new ViewportNavigationInput
        {
            Buttons = buttons,
            Alt = keyboard.IsKeyDown(Keys.LeftAlt) || keyboard.IsKeyDown(Keys.RightAlt),
            MouseDeltaX = mouse.X - _previousMouse.X,
            MouseDeltaY = mouse.Y - _previousMouse.Y,
            WheelNotches = (mouse.ScrollWheelValue - _previousMouse.ScrollWheelValue) / 120f,
            Keys = ViewportCameraNavigation.ReadKeys(keyboard, _previousKeyboard, includeLetterKeys: true),
            ElapsedSeconds = elapsedSeconds,
        };

        // The field of view it asks for is dropped: the projection stays the one of the game.
        _navigation.Update(ref _state, input);
        SetEye(_state.Eye);

        _previousKeyboard = keyboard;
        _previousMouse = mouse;
    }

    private void ForgetInput()
    {
        _navigation.Reset();
        _hasPreviousInput = false;
    }

    private void SetEye(Vector3 eye)
    {
        _state.Distance = _navigation.FlySpeed;
        _state.Pivot = eye + _state.Forward * _state.Distance;
    }

    /// <summary>The active view when it shows the game, else the first view of the game.</summary>
    private RenderView TargetView()
    {
        var manager = _game.GameManager;
        if (manager == null)
        {
            return null;
        }

        var views = manager.GameViews;
        var active = manager.ViewManager.ActiveView;
        for (int index = 0; index < views.Count; index++)
        {
            if (ReferenceEquals(views[index], active))
            {
                return active;
            }
        }

        return views.Count > 0 ? views[0] : null;
    }

    private void Show(RenderView view)
    {
        if (_view != null && !ReferenceEquals(_view, view))
        {
            _view.ViewpointOverride = null;
            _view.Invalidate();
        }

        _view = view;
        if (view == null)
        {
            return;
        }

        var upAxis = UpAxisOf(view);
        if (upAxis != _state.UpAxis)
        {
            // The same direction, told against the other vertical.
            Vector3 eye = _state.Eye;
            Vector3 forward = _state.Forward;
            Aim(forward, ScreenUp(), upAxis);
            SetEye(eye);
        }

        Vector3 position = _state.Eye;
        var viewpoint = new ViewpointOverride(Matrix.CreateLookAt(position, position + _state.Forward, ScreenUp()), position);
        if (view.ViewpointOverride != viewpoint)
        {
            view.ViewpointOverride = viewpoint;
            view.Invalidate();
        }
    }

    // Taken from the yaw, so it stays defined when looking straight up or down.
    private Vector3 ScreenUp()
        => Vector3.Cross(ViewportCameraNavigation.ComputeRight(_state.Yaw, _state.UpAxis), _state.Forward);

    private void EnsurePose(RenderView view)
    {
        if (!_hasPose && view?.Camera != null)
        {
            TakeGameViewpoint(view);
            _hasPose = true;
        }
    }

    /// <summary>The pose kept, else the one the camera would start from; zero without a view of the game.</summary>
    private (Vector3 Eye, float Yaw, float Pitch) Pose()
    {
        if (!_hasPose)
        {
            var view = TargetView();
            if (view?.Camera == null)
            {
                return default;
            }

            TakeGameViewpoint(view);
        }

        return (_state.Eye, _state.Yaw, _state.Pitch);
    }

    // Without its shakes and without its roll.
    private void TakeGameViewpoint(RenderView view)
    {
        Matrix camera = Matrix.Invert(view.Camera.UnshakenViewMatrix);
        Aim(Vector3.Normalize(camera.Forward), camera.Up, UpAxisOf(view));
        SetEye(camera.Translation);
    }

    private void Aim(Vector3 forward, Vector3 screenUp, ViewportUpAxis upAxis)
    {
        bool isZUp = upAxis == ViewportUpAxis.Z;
        float vertical = isZUp ? forward.Z : forward.Y;
        float east = forward.X;
        float north = isZUp ? forward.Y : -forward.Z;
        float horizontal = MathF.Sqrt(east * east + north * north);
        if (horizontal < VerticalTolerance)
        {
            // Looking down, the top of the picture is the heading; looking up, it is behind.
            Vector3 heading = vertical < 0f ? screenUp : -screenUp;
            east = heading.X;
            north = isZUp ? heading.Y : -heading.Z;
        }

        _state.UpAxis = upAxis;
        _state.Yaw = MathF.Atan2(east, north);
        _state.Pitch = MathF.Atan2(vertical, horizontal);
    }

    // As the editor viewport does (ADR-0273): the vertical of the rendered space, +Z or else +Y.
    private static ViewportUpAxis UpAxisOf(RenderView view)
    {
        var policy = view.World?.PhysicsWorld?.SpacePolicy;
        if (policy == null)
        {
            return ViewportUpAxis.Y;
        }

        Vector3 up = policy.DeriveRenderPosition(policy.Up) - policy.DeriveRenderPosition(Vector3.Zero);
        return up.Z > MathF.Abs(up.Y) && up.Z > MathF.Abs(up.X) ? ViewportUpAxis.Z : ViewportUpAxis.Y;
    }
}
