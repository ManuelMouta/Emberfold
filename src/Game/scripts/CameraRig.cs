using Godot;

namespace Banished2.Game;

/// <summary>
/// The player's camera. Like the original game it always looks down at a
/// point on the ground and never shows the horizon: that single constraint is
/// what makes a big map affordable (no distant scenery, one shadow range).
/// </summary>
public partial class CameraRig : Node3D
{
    public const float MinDistance = 14f;
    public const float MaxDistance = 230f;

    private const float MinPitchDegrees = 38f;
    private const float MaxPitchDegrees = 66f;
    private const float Smoothing = 12f;

    private Camera3D _camera = null!;
    private Func<float, float, float> _heightAt = (_, _) => 0f;
    private Vector2 _mapSize;

    private Vector3 _focus;
    private Vector3 _targetFocus;
    private float _yaw;
    private float _targetYaw;
    private float _distance = 60f;
    private float _targetDistance = 60f;

    /// <summary>When false the player cannot move the camera (used by the benchmark).</summary>
    public bool InputEnabled { get; set; } = true;

    public float Distance => _distance;

    public Camera3D Camera => _camera;

    public void Setup(Vector2 mapSize, Func<float, float, float> heightAt)
    {
        _mapSize = mapSize;
        _heightAt = heightAt;
        _camera = new Camera3D { Fov = 42f, Near = 1f, Far = 900f, Current = true };
        AddChild(_camera);
    }

    /// <summary>Moves the camera instantly, without smoothing.</summary>
    public void JumpTo(float worldX, float worldZ, float distance, float yawDegrees)
    {
        _targetFocus = new Vector3(worldX, _heightAt(worldX, worldZ), worldZ);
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

        _targetFocus.X = Math.Clamp(_targetFocus.X, 0f, _mapSize.X);
        _targetFocus.Z = Math.Clamp(_targetFocus.Z, 0f, _mapSize.Y);
        _targetFocus.Y = _heightAt(_targetFocus.X, _targetFocus.Z);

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
            case InputEventMouseButton { Pressed: true } button:
                if (button.ButtonIndex == MouseButton.WheelUp)
                {
                    Zoom(0.9f);
                }
                else if (button.ButtonIndex == MouseButton.WheelDown)
                {
                    Zoom(1.1f);
                }

                break;

            // macOS trackpad: two-finger scroll and pinch.
            case InputEventPanGesture pan:
                Zoom(1f + (pan.Delta.Y * 0.03f));
                break;
            case InputEventMagnifyGesture magnify:
                Zoom(1f / magnify.Factor);
                break;

            case InputEventMouseMotion motion when (motion.ButtonMask & MouseButtonMask.Middle) != 0:
                _targetYaw -= motion.Relative.X * 0.006f;
                break;
        }
    }

    private void Zoom(float factor) =>
        _targetDistance = Math.Clamp(_targetDistance * factor, MinDistance, MaxDistance);

    private void ReadKeyboard(float dt)
    {
        var move = Vector2.Zero;
        if (Input.IsPhysicalKeyPressed(Key.W) || Input.IsPhysicalKeyPressed(Key.Up))
        {
            move.Y -= 1f;
        }

        if (Input.IsPhysicalKeyPressed(Key.S) || Input.IsPhysicalKeyPressed(Key.Down))
        {
            move.Y += 1f;
        }

        if (Input.IsPhysicalKeyPressed(Key.A) || Input.IsPhysicalKeyPressed(Key.Left))
        {
            move.X -= 1f;
        }

        if (Input.IsPhysicalKeyPressed(Key.D) || Input.IsPhysicalKeyPressed(Key.Right))
        {
            move.X += 1f;
        }

        if (move != Vector2.Zero)
        {
            // Pan speed follows the zoom so the ground moves at the same pace on screen.
            Vector2 step = move.Normalized().Rotated(-_targetYaw) * _targetDistance * 0.9f * dt;
            _targetFocus.X += step.X;
            _targetFocus.Z += step.Y;
        }

        if (Input.IsPhysicalKeyPressed(Key.Q))
        {
            _targetYaw += 1.6f * dt;
        }

        if (Input.IsPhysicalKeyPressed(Key.E))
        {
            _targetYaw -= 1.6f * dt;
        }
    }

    private void ApplyTransform()
    {
        // Zoomed out the camera looks more steeply down, as in the original.
        float zoom = Mathf.InverseLerp(MinDistance, MaxDistance, _distance);
        float pitch = Mathf.DegToRad(Mathf.Lerp(MinPitchDegrees, MaxPitchDegrees, Mathf.Sqrt(zoom)));

        var offset = new Vector3(0f, Mathf.Sin(pitch), Mathf.Cos(pitch)) * _distance;
        _camera.Position = _focus + offset.Rotated(Vector3.Up, _yaw);
        _camera.LookAt(_focus, Vector3.Up);
    }
}
