using Banished2.Sim;
using Banished2.Sim.Buildings;
using Banished2.Sim.Data;
using Banished2.Sim.Entities;
using Godot;

namespace Banished2.Game;

public enum Tool
{
    None,
    Gather,
    CancelGather,
    Stockpile,
}

/// <summary>
/// What the left mouse button does: select villagers and cells, or drag the
/// rectangle of the active tool (gather, cancel gather, stockpile). Every
/// change to the game goes out as a command; the preview uses the same
/// placement rules as the simulation.
/// </summary>
public sealed class Interaction(Simulation simulation, TerrainPicker picker, CameraRig camera, VillagerView villagers, ShaderMaterial terrain)
{
    private const int DefaultStockpileSize = 4;

    private static readonly StringName ToolRectParam = "tool_rect";
    private static readonly StringName ToolColorParam = "tool_color";
    private static readonly StringName SelectedCellParam = "selected_cell";
    private static readonly Vector2 NoCell = new(-1, -1);
    private static readonly Color GatherColor = new(0.95f, 0.75f, 0.2f, 0.45f);
    private static readonly Color CancelColor = new(0.6f, 0.6f, 0.65f, 0.45f);
    private static readonly Color ValidColor = new(0.3f, 0.85f, 0.35f, 0.5f);
    private static readonly Color InvalidColor = new(0.9f, 0.25f, 0.2f, 0.5f);

    private Vector2I? _dragStart;
    private Vector2I? _dragEnd;

    public Tool ActiveTool { get; private set; }

    public Vector2I? SelectedCell { get; private set; }

    public EntityId SelectedVillager { get; private set; } = EntityId.None;

    /// <summary>Why the stockpile preview is red, or Ok.</summary>
    public PlacementResult PlacementState { get; private set; } = PlacementResult.Ok;

    /// <summary>Raised with a message for the player (rejected placement...).</summary>
    public event Action<string>? Message;

    public bool HasVillagerSelected => simulation.Villagers.Store.Slots.IsAlive(SelectedVillager);

    public void SetTool(Tool tool)
    {
        ActiveTool = ActiveTool == tool ? Tool.None : tool;
        _dragStart = null;
        _dragEnd = null;
        UpdatePreview(null);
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
                    UpdatePreview(press.Position);
                }

                return true;

            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } release when _dragStart is not null:
                _dragEnd = picker.PickCell(camera.Camera, release.Position) ?? _dragEnd;
                Apply();
                _dragStart = null;
                _dragEnd = null;
                UpdatePreview(release.Position);
                return true;

            case InputEventMouseMotion motion when ActiveTool != Tool.None:
                if (_dragStart is not null)
                {
                    _dragEnd = picker.PickCell(camera.Camera, motion.Position) ?? _dragEnd;
                }

                UpdatePreview(motion.Position);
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
            SetTool(Tool.Stockpile);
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
            SetTool(ActiveTool);
            return true;
        }

        if (SelectedCell is not null || HasVillagerSelected)
        {
            ClearSelection();
            return true;
        }

        return false;
    }

    public void ClearSelection()
    {
        SelectedCell = null;
        SelectedVillager = EntityId.None;
        camera.Follow = null;
        terrain.SetShaderParameter(SelectedCellParam, NoCell);
    }

    private void Select(Vector2 screenPosition)
    {
        int villager = villagers.PickVillager(camera.Camera, screenPosition);
        if (villager >= 0)
        {
            SelectedVillager = simulation.Villagers.Store.Slots.IdOf(villager);
            SelectedCell = null;
            terrain.SetShaderParameter(SelectedCellParam, NoCell);
            return;
        }

        SelectedVillager = EntityId.None;
        camera.Follow = null;
        SelectedCell = picker.PickCell(camera.Camera, screenPosition);
        terrain.SetShaderParameter(SelectedCellParam, SelectedCell is { } c ? new Vector2(c.X, c.Y) : NoCell);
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
            case Tool.Stockpile:
                if (PlacementState == PlacementResult.Ok)
                {
                    simulation.Commands.Enqueue(new PlaceBuildingCommand(GameData.StockpileId, x0, y0, x1 - x0 + 1, y1 - y0 + 1));
                }
                else
                {
                    Message?.Invoke(PlacementText(PlacementState));
                }

                break;
        }
    }

    /// <summary>Cells covered by the current drag (inclusive), adjusted to the tool's size rules.</summary>
    private (int X0, int Y0, int X1, int Y1)? CurrentRect(Vector2I? hover = null)
    {
        Vector2I? start = _dragStart ?? hover;
        Vector2I? end = _dragEnd ?? hover;
        if (start is not { } a || end is not { } b)
        {
            return null;
        }

        if (ActiveTool != Tool.Stockpile)
        {
            return (Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
        }

        // Stockpiles: a click gives the default size; a drag sets the size, clamped to the allowed range.
        BuildingDef def = simulation.Data.Building(GameData.StockpileId);
        int width = a == b ? DefaultStockpileSize : Math.Abs(b.X - a.X) + 1;
        int height = a == b ? DefaultStockpileSize : Math.Abs(b.Y - a.Y) + 1;
        width = Math.Clamp(width, def.MinSize, def.MaxSize);
        height = Math.Clamp(height, def.MinSize, def.MaxSize);
        int x0 = b.X >= a.X ? a.X : a.X - width + 1;
        int y0 = b.Y >= a.Y ? a.Y : a.Y - height + 1;
        return (x0, y0, x0 + width - 1, y0 + height - 1);
    }

    private void UpdatePreview(Vector2? mouse)
    {
        Vector2I? hover = mouse is { } position && _dragStart is null ? picker.PickCell(camera.Camera, position) : null;
        if (ActiveTool == Tool.None || CurrentRect(hover) is not { } rect)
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

        if (ActiveTool == Tool.Stockpile)
        {
            BuildingDef def = simulation.Data.Building(GameData.StockpileId);
            PlacementState = simulation.Buildings.CheckPlacement(def, x0, y0, x1 - x0 + 1, y1 - y0 + 1);
            color = PlacementState == PlacementResult.Ok ? ValidColor : InvalidColor;
        }

        terrain.SetShaderParameter(ToolRectParam, new Vector4(x0, y0, x1 + 1, y1 + 1));
        terrain.SetShaderParameter(ToolColorParam, color);
    }

    public static string PlacementText(PlacementResult result) => result switch
    {
        PlacementResult.OutOfMap => "Fora do mapa.",
        PlacementResult.BadSize => "Tamanho não permitido.",
        PlacementResult.Water => "Não se pode construir na água.",
        PlacementResult.Mountain => "Não se pode construir na montanha.",
        PlacementResult.Occupied => "Já há uma construção aqui.",
        PlacementResult.FeatureInTheWay => "Há árvores ou pedras no caminho: marque-as para recolha primeiro.",
        PlacementResult.NotBuildable => "Isto não se pode construir.",
        _ => string.Empty,
    };
}
