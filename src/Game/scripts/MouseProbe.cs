using Godot;

namespace Emberfold.Game;

/// <summary>
/// A mouse for the interface tour: it moves and clicks through the same input
/// path as the real one, so a control covered by another is found out.
/// </summary>
public sealed class MouseProbe(Node host)
{
    private SignalAwaiter NextFrame() => host.ToSignal(host.GetTree(), SceneTree.SignalName.ProcessFrame);

    private Vector2 ToWindow(Vector2 canvas) => host.GetViewport().GetFinalTransform() * canvas;

    /// <summary>Moves the cursor to a point of the interface (canvas coordinates).</summary>
    public async Task Move(Vector2 canvas, MouseButtonMask held = 0)
    {
        Vector2 at = ToWindow(canvas);

        // With how far it moved, as a real mouse reports: an open list ignores a pointer that never moves.
        Vector2 moved = at - _last;
        _last = at;
        Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at, Relative = moved, ScreenRelative = moved, Velocity = moved * 60f, ScreenVelocity = moved * 60f, ButtonMask = held });
        await NextFrame();
    }

    private Vector2 _last;

    public async Task Button(Vector2 canvas, bool pressed, MouseButton button = MouseButton.Left)
    {
        Vector2 at = ToWindow(canvas);
        Input.ParseInputEvent(new InputEventMouseButton
        {
            Position = at,
            GlobalPosition = at,
            ButtonIndex = button,
            Pressed = pressed,
            ButtonMask = pressed && button == MouseButton.Left ? MouseButtonMask.Left : 0,
        });
        await NextFrame();
    }

    public async Task Click(Vector2 canvas, MouseButton button = MouseButton.Left)
    {
        await Move(canvas);
        await Button(canvas, true, button);
        await Button(canvas, false, button);
        await NextFrame();
    }

    public Task Click(Control control) => Click(control.GetGlobalRect().GetCenter());

    /// <summary>What the cursor is over after moving there; null for the map.</summary>
    public async Task<Control?> Under(Vector2 canvas)
    {
        await Move(canvas);
        return host.GetViewport().GuiGetHoveredControl();
    }

    /// <summary>
    /// Every enabled button on screen that the mouse cannot reach, with what is
    /// in the way. Buttons scrolled out of their list are skipped.
    /// </summary>
    public async Task<List<string>> Unreachable(Node root)
    {
        var buttons = new List<BaseButton>();
        Collect(root, buttons);
        var blocked = new List<string>();
        foreach (BaseButton button in buttons)
        {
            if (!GodotObject.IsInstanceValid(button) || !button.IsVisibleInTree() || button.Disabled || ScrolledAway(button))
            {
                continue;
            }

            Control? under = await Under(button.GetGlobalRect().GetCenter());
            if (under != button && (under is null || !button.IsAncestorOf(under)))
            {
                blocked.Add($"{Describe(button)} <- {(under is null ? "map" : Describe(under))}");
            }
        }

        return blocked;
    }

    public static string Describe(Control control)
    {
        string text = control is Godot.Button b ? $" \"{b.Text}\"" : string.Empty;
        var path = new List<string>();
        for (Node? node = control; node is not null && node is not Window && path.Count < 4; node = node.GetParent())
        {
            string name = node.Name;
            path.Insert(0, name.StartsWith('@') ? node.GetClass() : name);
        }

        return string.Join('/', path) + text;
    }

    private static bool ScrolledAway(Control control)
    {
        for (Node? node = control.GetParent(); node is not null; node = node.GetParent())
        {
            if (node is ScrollContainer scroll && !scroll.GetGlobalRect().HasPoint(control.GetGlobalRect().GetCenter()))
            {
                return true;
            }
        }

        return false;
    }

    private static void Collect(Node node, List<BaseButton> into)
    {
        if (node is BaseButton button)
        {
            into.Add(button);
        }

        foreach (Node child in node.GetChildren())
        {
            Collect(child, into);
        }
    }
}
