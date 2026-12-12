using Emberfold.Sim;
using Emberfold.Sim.Buildings;
using Emberfold.Sim.Data;
using Emberfold.Game.UI;
using Emberfold.Sim.Entities;
using Godot;

namespace Emberfold.Game;

public enum Tool
{
    None,
    Gather,
    CancelGather,
    Place,
}

/// <summary>
/// What the left mouse button does: select villagers, buildings and cells, or
/// use the active tool (gather, cancel gather, place a building). Every change
/// to the game goes out as a command; the preview uses the same placement
/// rules as the simulation.
/// </summary>
/// <remarks>
/// Placing: fixed-size buildings follow the cursor and are placed with a
/// click (T rotates); resizable areas (stockpiles, fields) are dragged; roads
/// and bridges are dragged as straight lines.
/// </remarks>
public sealed class Interaction(Simulation simulation, TerrainPicker picker, CameraRig camera, VillagerView villagers, BuildingView buildings, FeatureView features, ShaderMaterial terrain)
{
    private readonly ObjectPicker _objects = new(simulation, picker, villagers, buildings, features);

    private const int DefaultAreaSize = 4;

    private static readonly StringName ToolRectParam = "tool_rect";
    private static readonly StringName ToolColorParam = "tool_color";
    private static readonly StringName WorkCircleParam = "work_circle";
    private static readonly StringName SelectedCellParam = "selected_cell";
    private static readonly StringName HoverCellParam = "hover_cell";
    private static readonly StringName HoverRectParam = "hover_rect";
    private static readonly StringName SelectedRectParam = "selected_rect";
    private static readonly Vector2 NoCell = new(-1, -1);
    private static readonly Color GatherColor = new(0.95f, 0.75f, 0.2f, 0.45f);
    private static readonly Color CancelColor = new(0.6f, 0.6f, 0.65f, 0.45f);
    private static readonly Color ValidColor = new(0.3f, 0.85f, 0.35f, 0.5f);
    private static readonly Color InvalidColor = new(0.9f, 0.25f, 0.2f, 0.5f);

    private Vector2I? _dragStart;
    private Vector2I? _dragEnd;
    private Vector2I? _hover;
    private Vector2 _shownHoverCell = NoCell;
    private Vector4 _shownHoverRect;
    private Vector4 _shownSelectedRect;
    private (int Hovered, int Selected) _shownFeatures = (-1, -1);

    public Tool ActiveTool { get; private set; }

    /// <summary>Building being placed when the tool is <see cref="Tool.Place"/>.</summary>
    public BuildingDef? PlaceDef { get; private set; }

    /// <summary>Quarter turns applied to the building being placed.</summary>
    public int Rotation { get; private set; }

    /// <summary>The selected cell of ground, or the cell of the selected tree, bush or rock (see <see cref="HasFeatureSelected"/>).</summary>
    public Vector2I? SelectedCell { get; private set; }

    /// <summary>A tree, bush or rock is selected, rather than the ground.</summary>
    public bool HasFeatureSelected { get; private set; }

    /// <summary>What the cursor points at; nothing while a tool is in use or the cursor is off the map.</summary>
    public MapObject Hovered { get; private set; } = MapObject.None;

    public EntityId SelectedVillager { get; private set; } = EntityId.None;

    public EntityId SelectedBuilding { get; private set; } = EntityId.None;

    /// <summary>Why the placement preview is red, or Ok.</summary>
    public PlacementResult PlacementState { get; private set; } = PlacementResult.Ok;

    /// <summary>Raised with a message for the player (rejected placement...).</summary>
    public event Action<string>? Message;

    public bool HasVillagerSelected => simulation.Villagers.Store.Slots.IsAlive(SelectedVillager);

    public bool HasBuildingSelected => simulation.Buildings.Slots.IsAlive(SelectedBuilding);

    public void SetTool(Tool tool)
    {
        ActiveTool = ActiveTool == tool && tool != Tool.Place ? Tool.None : tool;
        if (ActiveTool != Tool.Place)
        {
            PlaceDef = null;
        }

        _dragStart = null;
        _dragEnd = null;
        UpdatePreview();
    }

    /// <summary>Starts placing a building; choosing the same one again stops.</summary>
    public void SetPlacement(string buildingId)
    {
        BuildingDef def = simulation.Data.Building(buildingId);
        if (ActiveTool == Tool.Place && PlaceDef == def)
        {
            SetTool(Tool.None);
            return;
        }

        PlaceDef = def;
        ActiveTool = Tool.Place;
        _dragStart = null;
        _dragEnd = null;
        UpdatePreview();
    }

    /// <summary>Handles one input event; returns true when it was used.</summary>
    public bool HandleInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } press:
                if (ActiveTool == Tool.None)
                {
                    Select(press.Position);
                }
                else
                {
                    _dragStart = picker.PickCell(camera.Camera, press.Position);
                    _dragEnd = _dragStart;
                    _hover = _dragStart;
                    UpdatePreview();
                }

                return true;

            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } release when _dragStart is not null:
                _dragEnd = picker.PickCell(camera.Camera, release.Position) ?? _dragEnd;
                Apply();
                _dragStart = null;
                _dragEnd = null;
                UpdatePreview();
                return true;

            case InputEventMouseMotion motion when ActiveTool != Tool.None:
                Vector2I? cell = picker.PickCell(camera.Camera, motion.Position);
                if (_dragStart is not null)
                {
                    _dragEnd = cell ?? _dragEnd;
                }
                else
                {
                    _hover = cell;
                }

                UpdatePreview();
                return false;
        }

        if (@event.IsActionPressed(InputActions.ToolGather))
        {
            SetTool(Tool.Gather);
            return true;
        }

        if (@event.IsActionPressed(InputActions.ToolCancelGather))
        {
            SetTool(Tool.CancelGather);
            return true;
        }

        if (@event.IsActionPressed(InputActions.ToolStockpile))
        {
            SetPlacement(GameData.StockpileId);
            return true;
        }

        if (@event.IsActionPressed(InputActions.ToolHouse))
        {
            SetPlacement("wooden_house");
            return true;
        }

        if (@event.IsActionPressed(InputActions.ToolRoad))
        {
            SetPlacement("dirt_road");
            return true;
        }

        if (@event.IsActionPressed(InputActions.Rotate) && ActiveTool == Tool.Place)
        {
            Rotation = (Rotation + 1) % 4;
            UpdatePreview();
            return true;
        }

        if (@event.IsActionPressed(InputActions.FollowSelected) && HasVillagerSelected)
        {
            EntityId followed = SelectedVillager;
            camera.Follow = () => villagers.PositionOf(followed.Slot);
            return true;
        }

        return false;
    }

    /// <summary>Esc: leave the tool, then clear the selection. Returns false when there was nothing to undo.</summary>
    public bool Cancel()
    {
        if (ActiveTool != Tool.None)
        {
            SetTool(Tool.None);
            return true;
        }

        if (SelectedCell is not null || HasVillagerSelected || HasBuildingSelected)
        {
            ClearSelection();
            return true;
        }

        return false;
    }

    /// <summary>Selects a villager as a click on them would (for the interface tour: pupils inside the school cannot be clicked).</summary>
    public void SelectVillager(int villager)
    {
        ClearSelection();
        SelectedVillager = simulation.Villagers.Store.Slots.IdOf(villager);
    }

    public void ClearSelection()
    {
        SelectedCell = null;
        HasFeatureSelected = false;
        SelectedVillager = EntityId.None;
        SelectedBuilding = EntityId.None;
        camera.Follow = null;
        terrain.SetShaderParameter(SelectedCellParam, NoCell);
        RefreshWorkCircle();
    }

    /// <summary>
    /// Shows the work area (task 7.3) of the building being placed, or else of
    /// the selected one. Same centre and radius as the simulation uses.
    /// </summary>
    private void RefreshWorkCircle()
    {
        if (ActiveTool == Tool.Place && PlaceDef is { WorkDiameter: > 0f } def && CurrentRect() is { } rect)
        {
            (int x0, int y0, int x1, int y1) = rect;
            SetWorkCircle(x0 + ((x1 - x0 + 1) / 2), y0 + ((y1 - y0 + 1) / 2), def.WorkDiameter);
            return;
        }

        if (HasBuildingSelected && simulation.Buildings.DefOf(SelectedBuilding.Slot) is { WorkDiameter: > 0f } selected)
        {
            (int x, int y, int width, int height) = simulation.Buildings.RectOf(SelectedBuilding.Slot);
            SetWorkCircle(x + (width / 2), y + (height / 2), selected.WorkDiameter);
            return;
        }

        terrain.SetShaderParameter(WorkCircleParam, Vector3.Zero);
    }

    private void SetWorkCircle(int x, int y, float diameter) =>
        terrain.SetShaderParameter(WorkCircleParam, new Vector3(x, y, (int)(diameter / 2)));

    /// <summary>Selects the object drawn under a point of the screen, as a whole; the cell only where there is bare ground.</summary>
    private void Select(Vector2 screenPosition)
    {
        ClearSelection();
        MapObject picked = _objects.Pick(camera.Camera, screenPosition);
        switch (picked.Kind)
        {
            case MapObjectKind.Villager:
                SelectedVillager = simulation.Villagers.Store.Slots.IdOf(picked.Index);
                break;
            case MapObjectKind.Building:
                SelectedBuilding = simulation.Buildings.Slots.IdOf(picked.Index);
                RefreshWorkCircle();
                break;
            case MapObjectKind.Feature:
            case MapObjectKind.Ground:
                var cell = new Vector2I(picked.Index % simulation.Grid.Width, picked.Index / simulation.Grid.Width);
                SelectedCell = cell;
                HasFeatureSelected = picked.Is(MapObjectKind.Feature);
                if (!HasFeatureSelected)
                {
                    terrain.SetShaderParameter(SelectedCellParam, new Vector2(cell.X, cell.Y));
                }

                break;
        }
    }

    /// <summary>
    /// Once a frame: what is under the cursor (null when it is not over the map) and what is
    /// selected light up as whole objects. With a tool in hand the cell shows instead.
    /// </summary>
    public void UpdateHover(Vector2? cursor)
    {
        Hovered = cursor is { } at && ActiveTool == Tool.None ? _objects.Pick(camera.Camera, at) : MapObject.None;

        // The selected tree was felled, or the rock taken: there is nothing left to show.
        if (HasFeatureSelected && SelectedCell is { } gone && simulation.Grid.Feature[simulation.Grid.Index(gone.X, gone.Y)] == 0)
        {
            ClearSelection();
        }

        Vector2 cell = NoCell;
        if (cursor is { } point && ActiveTool != Tool.None)
        {
            cell = picker.PickCell(camera.Camera, point) is { } under ? new Vector2(under.X, under.Y) : NoCell;
        }
        else if (Hovered.Is(MapObjectKind.Ground))
        {
            cell = new Vector2(Hovered.Index % simulation.Grid.Width, Hovered.Index / simulation.Grid.Width);
        }

        int selected = HasBuildingSelected ? SelectedBuilding.Slot : -1;
        int hovered = Hovered.As(MapObjectKind.Building);
        buildings.Highlight(hovered, selected);
        Show(HoverCellParam, cell, ref _shownHoverCell);
        Show(HoverRectParam, hovered == selected ? Vector4.Zero : RectOf(hovered), ref _shownHoverRect);
        Show(SelectedRectParam, RectOf(selected), ref _shownSelectedRect);

        int feature = HasFeatureSelected && SelectedCell is { } kept ? simulation.Grid.Index(kept.X, kept.Y) : -1;
        (int Hovered, int Selected) lit = (Hovered.As(MapObjectKind.Feature), feature);
        if (lit != _shownFeatures)
        {
            _shownFeatures = lit;
            features.Highlight(lit.Hovered, lit.Selected);
        }
    }

    private Vector4 RectOf(int building)
    {
        if (building < 0)
        {
            return Vector4.Zero;
        }

        (int x, int y, int width, int height) = simulation.Buildings.RectOf(building);
        return new Vector4(x, y, x + width, y + height);
    }

    /// <summary>Sends a value to the ground's shader when it changed.</summary>
    private void Show(StringName parameter, Vector2 value, ref Vector2 shown)
    {
        if (value != shown)
        {
            shown = value;
            terrain.SetShaderParameter(parameter, value);
        }
    }

    private void Show(StringName parameter, Vector4 value, ref Vector4 shown)
    {
        if (value != shown)
        {
            shown = value;
            terrain.SetShaderParameter(parameter, value);
        }
    }

    private void Apply()
    {
        if (CurrentRect() is not { } rect)
        {
            return;
        }

        (int x0, int y0, int x1, int y1) = rect;
        switch (ActiveTool)
        {
            case Tool.Gather:
                simulation.Commands.Enqueue(new MarkGatherCommand(x0, y0, x1, y1));
                break;
            case Tool.CancelGather:
                simulation.Commands.Enqueue(new CancelGatherCommand(x0, y0, x1, y1));
                break;
            case Tool.Place when PlaceDef is { } def:
                if (PlacementState == PlacementResult.Ok)
                {
                    simulation.Commands.Enqueue(new PlaceBuildingCommand(def.Id, x0, y0, x1 - x0 + 1, y1 - y0 + 1, Rotation));
                    Audio.GameAudio.Play(Audio.Sound.Place);
                }
                else
                {
                    Message?.Invoke(Texts.Placement(PlacementState));
                    Audio.GameAudio.Play(Audio.Sound.Error);
                }

                break;
        }
    }

    /// <summary>Cells covered by the current drag or hover (inclusive), adjusted to the tool's size rules.</summary>
    private (int X0, int Y0, int X1, int Y1)? CurrentRect()
    {
        Vector2I? start = _dragStart ?? _hover;
        Vector2I? end = _dragEnd ?? _hover;
        if (start is not { } a || end is not { } b)
        {
            return null;
        }

        if (ActiveTool != Tool.Place || PlaceDef is not { } def)
        {
            return (Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
        }

        if (def.Shape != PlacementShape.Area)
        {
            // Straight line along the longer direction of the drag.
            int dx = b.X - a.X;
            int dy = b.Y - a.Y;
            if (Math.Abs(dx) >= Math.Abs(dy))
            {
                int length = Math.Clamp(Math.Abs(dx) + 1, 1, def.MaxSize);
                int x0 = dx >= 0 ? a.X : a.X - length + 1;
                return (x0, a.Y, x0 + length - 1, a.Y);
            }
            else
            {
                int length = Math.Clamp(Math.Abs(dy) + 1, 1, def.MaxSize);
                int y0 = dy >= 0 ? a.Y : a.Y - length + 1;
                return (a.X, y0, a.X, y0 + length - 1);
            }
        }

        if (def.Resizable)
        {
            // A click gives the default size; a drag sets the size, clamped to the allowed range.
            int width = a == b ? DefaultAreaSize : Math.Abs(b.X - a.X) + 1;
            int height = a == b ? DefaultAreaSize : Math.Abs(b.Y - a.Y) + 1;
            width = Math.Clamp(width, def.MinSize, def.MaxSize);
            height = Math.Clamp(height, def.MinSize, def.MaxSize);
            int x0 = b.X >= a.X ? a.X : a.X - width + 1;
            int y0 = b.Y >= a.Y ? a.Y : a.Y - height + 1;
            return (x0, y0, x0 + width - 1, y0 + height - 1);
        }

        // Fixed size, centred on the cursor, turned by the current rotation.
        int w = Rotation % 2 == 0 ? def.Width : def.Height;
        int h = Rotation % 2 == 0 ? def.Height : def.Width;
        int left = b.X - (w / 2);
        int top = b.Y - (h / 2);
        return (left, top, left + w - 1, top + h - 1);
    }

    private void UpdatePreview()
    {
        RefreshWorkCircle();
        if (ActiveTool == Tool.None || CurrentRect() is not { } rect)
        {
            terrain.SetShaderParameter(ToolColorParam, new Color(0, 0, 0, 0));
            return;
        }

        (int x0, int y0, int x1, int y1) = rect;
        Color color = ActiveTool switch
        {
            Tool.Gather => GatherColor,
            Tool.CancelGather => CancelColor,
            _ => ValidColor,
        };

        if (ActiveTool == Tool.Place && PlaceDef is { } def)
        {
            PlacementState = simulation.Buildings.CheckPlacement(def, x0, y0, x1 - x0 + 1, y1 - y0 + 1);
            color = PlacementState == PlacementResult.Ok ? ValidColor : InvalidColor;
        }

        terrain.SetShaderParameter(ToolRectParam, new Vector4(x0, y0, x1 + 1, y1 + 1));
        terrain.SetShaderParameter(ToolColorParam, color);
    }
}
