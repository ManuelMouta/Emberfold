using Godot;

namespace Emberfold.Game;

/// <summary>
/// The player's camera. Like the original game it always looks down at a
/// point on the ground and never shows the horizon: that single constraint is
/// what makes a big map affordable (no distant scenery, one shadow range).
/// </summary>
/// <remarks>
/// Controls: keyboard actions (see <see cref="InputActions"/>), mouse wheel zooms
/// towards the cursor, right button drags the map (a click without dragging is
/// raised as <see cref="RightClicked"/>), middle button rotates.
/// On a trackpad two fingers pan and a pinch zooms. The left button is left
/// free for tools.
/// </remarks>
public partial class CameraRig : Node3D
{
    public const float MinDistance = 14f;
    public const float MaxDistance = 230f;

    // Action names cached as StringName: a plain string would allocate every frame.
    private static readonly StringName Left = InputActions.CameraLeft;
    private static readonly StringName Right = InputActions.CameraRight;
    private static readonly StringName Forward = InputActions.CameraForward;
    private static readonly StringName Back = InputActions.CameraBack;
    private static readonly StringName RotateLeft = InputActions.CameraRotateLeft;
    private static readonly StringName RotateRight = InputActions.CameraRotateRight;
    private static readonly StringName ZoomIn = InputActions.CameraZoomIn;
    private static readonly StringName ZoomOut = InputActions.CameraZoomOut;

    private const float MinPitchDegrees = 38f;
    private const float MaxPitchDegrees = 66f;
    private const float Smoothing = 12f;

    private Camera3D _camera = null!;
    private TerrainPicker _picker = null!;
    private Vector2 _mapSize;

    private Vector3 _focus;
    private Vector3 _targetFocus;
    private float _yaw;
    private float _targetYaw;
    private float _distance = 60f;
    private float _targetDistance = 60f;
    private Vector3? _dragAnchor;
    private Vector2? _rightPress;

    /// <summary>How far (pixels) the right button may slip and still be a click, not a drag.</summary>
    private const float ClickSlip = 6f;

    /// <summary>The right button was pressed and released in the same place.</summary>
    public event Action? RightClicked;

    /// <summary>When false the player cannot move the camera (used by the benchmark).</summary>
    public bool InputEnabled { get; set; } = true;

    /// <summary>When set, the camera keeps this point in view. Moving the camera by hand stops it.</summary>
    public Func<Vector3>? Follow { get; set; }

    public float Distance => _distance;

    /// <summary>Where the camera is heading (after smoothing it will look at this point).</summary>
    public Vector3 TargetFocus => _targetFocus;

    public float TargetDistance => _targetDistance;

    public float TargetYaw => _targetYaw;

    public Camera3D Camera => _camera;

    public void Setup(Vector2 mapSize, TerrainPicker picker)
    {
        _mapSize = mapSize;
        _picker = picker;
        _camera = new Camera3D { Fov = 42f, Near = 1f, Far = 900f, Current = true };
        AddChild(_camera);
    }

    /// <summary>Moves the camera instantly, without smoothing.</summary>
    public void JumpTo(float worldX, float worldZ, float distance, float yawDegrees)
    {
        _targetFocus = new Vector3(worldX, _picker.HeightAt(worldX, worldZ), worldZ);
        _focus = _targetFocus;
        _targetDistance = Math.Clamp(distance, MinDistance, MaxDistance);
        _distance = _targetDistance;
        _targetYaw = Mathf.DegToRad(yawDegrees);
        _yaw = _targetYaw;
        ApplyTransform();
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (InputEnabled)
        {
            ReadKeyboard(dt);
        }

        if (Follow is { } follow)
        {
            Vector3 target = follow();
            _targetFocus.X = target.X;
            _targetFocus.Z = target.Z;
        }

        _targetFocus.X = Math.Clamp(_targetFocus.X, 0f, _mapSize.X);
        _targetFocus.Z = Math.Clamp(_targetFocus.Z, 0f, _mapSize.Y);
        _targetFocus.Y = _picker.HeightAt(_targetFocus.X, _targetFocus.Z);

        // Frame-rate independent exponential smoothing.
        float blend = 1f - Mathf.Exp(-Smoothing * dt);
        _focus = _focus.Lerp(_targetFocus, blend);
        _distance = Mathf.Lerp(_distance, _targetDistance, blend);
        _yaw = Mathf.Lerp(_yaw, _targetYaw, blend);
        ApplyTransform();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!InputEnabled)
        {
            return;
        }

        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp, Pressed: true } wheel:
                ZoomAt(wheel.Position, 0.88f);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelDown, Pressed: true } wheel:
                ZoomAt(wheel.Position, 1.13f);
                break;

            case InputEventMouseButton { ButtonIndex: MouseButton.Right } button:
                _dragAnchor = button.Pressed ? _picker.PickPoint(_camera, button.Position) : null;
                bool click = !button.Pressed && _rightPress is { } from && from.DistanceTo(button.Position) <= ClickSlip;
                _rightPress = button.Pressed ? button.Position : null;
                if (click)
                {
                    RightClicked?.Invoke();
                }

                break;
            case InputEventMouseMotion motion when (motion.ButtonMask & MouseButtonMask.Right) != 0:
                // A hand that shakes a little while clicking does not move the map.
                if (_rightPress is { } press && press.DistanceTo(motion.Position) > ClickSlip)
                {
                    _rightPress = null;
                }

                if (_rightPress is null && _dragAnchor is { } anchor)
                {
                    DragTo(anchor, motion.Position);
                }

                break;
            case InputEventMouseMotion motion when (motion.ButtonMask & MouseButtonMask.Middle) != 0:
                _targetYaw -= motion.Relative.X * 0.006f;
                break;

            // macOS trackpad: two fingers move the map, a pinch zooms.
            case InputEventPanGesture pan:
                Pan(pan.Delta * _targetDistance * 0.012f);
                break;
            case InputEventMagnifyGesture magnify:
                ZoomAt(magnify.Position, 1f / magnify.Factor);
                break;
        }
    }

    /// <summary>Zooms keeping the ground point under the cursor in place.</summary>
    private void ZoomAt(Vector2 screenPosition, float factor)
    {
        float oldDistance = _targetDistance;
        _targetDistance = Math.Clamp(_targetDistance * factor, MinDistance, MaxDistance);
        if (_picker.PickPoint(_camera, screenPosition) is { } point)
        {
            float pull = 1f - (_targetDistance / oldDistance);
            _targetFocus.X += (point.X - _targetFocus.X) * pull;
            _targetFocus.Z += (point.Z - _targetFocus.Z) * pull;
        }
    }

    /// <summary>Moves the camera so that <paramref name="anchor"/> stays under the cursor.</summary>
    private void DragTo(Vector3 anchor, Vector2 screenPosition)
    {
        Follow = null;
        if (_picker.PickPoint(_camera, screenPosition) is { } point)
        {
            _targetFocus.X += anchor.X - point.X;
            _targetFocus.Z += anchor.Z - point.Z;
            _focus.X += anchor.X - point.X;
            _focus.Z += anchor.Z - point.Z;
        }
    }

    /// <summary>Moves the focus by a screen-space offset (right/down positive).</summary>
    private void Pan(Vector2 screenOffset)
    {
        Follow = null;
        Vector2 step = screenOffset.Rotated(-_targetYaw);
        _targetFocus.X += step.X;
        _targetFocus.Z += step.Y;
    }

    private void ReadKeyboard(float dt)
    {
        Vector2 move = Input.GetVector(Left, Right, Forward, Back);
        if (move != Vector2.Zero)
        {
            // Pan speed follows the zoom so the ground moves at the same pace on screen.
            Pan(move * _targetDistance * 0.9f * dt);
        }

        float rotate = Input.GetAxis(RotateRight, RotateLeft);
        _targetYaw += rotate * 1.6f * dt;

        float zoom = Input.GetAxis(ZoomIn, ZoomOut);
        if (zoom != 0f)
        {
            _targetDistance = Math.Clamp(_targetDistance * (1f + (zoom * 1.5f * dt)), MinDistance, MaxDistance);
        }
    }

    private void ApplyTransform()
    {
        // Zoomed out the camera looks more steeply down, as in the original.
        float zoom = Mathf.InverseLerp(MinDistance, MaxDistance, _distance);
        float pitch = Mathf.DegToRad(Mathf.Lerp(MinPitchDegrees, MaxPitchDegrees, Mathf.Sqrt(zoom)));

        var offset = new Vector3(0f, Mathf.Sin(pitch), Mathf.Cos(pitch)) * _distance;
        Vector3 eye = _focus + offset.Rotated(Vector3.Up, _yaw);

        // Mountain ridges can stand between the eye and the ground it looks at:
        // the eye rises until the line of sight clears them.
        const float Clearance = 1.5f;
        for (int step = 1; step <= 4; step++)
        {
            float t = step * 0.25f;
            Vector3 along = _focus.Lerp(eye, t);
            float needed = _picker.HeightAt(along.X, along.Z) + Clearance;
            if (along.Y < needed)
            {
                eye.Y = _focus.Y + ((needed - _focus.Y) / t);
            }
        }

        _camera.Position = eye;
        _camera.LookAt(_focus, Vector3.Up);
    }
}
