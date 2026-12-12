using Godot;

namespace Emberfold.Game;

/// <summary>
/// Names of every input action and their default keys. Code only ever asks
/// for actions, never for physical keys, so the key-binding screen (task 7.4)
/// can change them without touching gameplay code.
/// </summary>
public static class InputActions
{
    public const string CameraForward = "camera_forward";
    public const string CameraBack = "camera_back";
    public const string CameraLeft = "camera_left";
    public const string CameraRight = "camera_right";
    public const string CameraRotateLeft = "camera_rotate_left";
    public const string CameraRotateRight = "camera_rotate_right";
    public const string CameraZoomIn = "camera_zoom_in";
    public const string CameraZoomOut = "camera_zoom_out";
    public const string Pause = "game_pause";
    public const string Speed1 = "game_speed_1";
    public const string Speed2 = "game_speed_2";
    public const string Speed3 = "game_speed_3";
    public const string CycleOverlay = "view_cycle_overlay";
    public const string ToggleGrid = "view_toggle_grid";
    public const string ToggleDebug = "view_toggle_debug";
    public const string QuickSave = "game_quick_save";
    public const string QuickLoad = "game_quick_load";
    public const string Menu = "game_menu";
    public const string ToolGather = "tool_gather";
    public const string ToolCancelGather = "tool_cancel_gather";
    public const string ToolStockpile = "tool_stockpile";
    public const string FollowSelected = "camera_follow_selected";
    public const string ToolHouse = "tool_house";
    public const string ToolRoad = "tool_road";
    public const string Rotate = "tool_rotate";
    public const string ToggleProfessions = "view_toggle_professions";
    public const string ToggleEventLog = "view_toggle_event_log";
    public const string ToggleStatistics = "view_toggle_statistics";
    public const string ToggleAchievements = "view_toggle_achievements";
    public const string ToggleVillage = "view_toggle_village";
    public const string ToggleHelp = "view_toggle_help";

    /// <summary>Registers the default bindings of actions that have none. Safe to call more than once.</summary>
    public static void RegisterDefaults()
    {
        Add(CameraForward, Key.W, Key.Up);
        Add(CameraBack, Key.S, Key.Down);
        Add(CameraLeft, Key.A, Key.Left);
        Add(CameraRight, Key.D, Key.Right);
        Add(CameraRotateLeft, Key.Q);
        Add(CameraRotateRight, Key.E);
        Add(CameraZoomIn, Key.Equal, Key.KpAdd);
        Add(CameraZoomOut, Key.Minus, Key.KpSubtract);
        Add(Pause, Key.Space);
        Add(Speed1, Key.Key1);
        Add(Speed2, Key.Key2);
        Add(Speed3, Key.Key3);
        Add(CycleOverlay, Key.O);
        Add(ToggleGrid, Key.G);
        Add(ToggleDebug, Key.F3);
        Add(QuickSave, Key.F5);
        Add(QuickLoad, Key.F9);
        Add(Menu, Key.Escape);
        Add(ToolGather, Key.R);
        Add(ToolCancelGather, Key.X);
        Add(ToolStockpile, Key.P);
        Add(FollowSelected, Key.F);
        Add(ToolHouse, Key.H);
        Add(ToolRoad, Key.N);
        Add(Rotate, Key.T);
        Add(ToggleProfessions, Key.J);
        Add(ToggleEventLog, Key.L);
        Add(ToggleStatistics, Key.K);
        Add(ToggleAchievements, Key.C);
        Add(ToggleVillage, Key.V);
        Add(ToggleHelp, Key.F1);
    }

    private static void Add(string action, params Key[] keys)
    {
        if (!InputMap.HasAction(action))
        {
            InputMap.AddAction(action);
        }
        else if (InputMap.ActionGetEvents(action).Count > 0)
        {
            return; // already bound (by default or by the player)
        }

        foreach (Key key in keys)
        {
            InputMap.ActionAddEvent(action, new InputEventKey { PhysicalKeycode = key });
        }
    }
}
