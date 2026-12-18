#nullable enable
// RIFTWORLD_PLOT_AI_NPC_STUDIO_V1
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using Raylib_cs;
using SpacetimeDB;
using SpacetimeDB.Types;
using Rl = Raylib_cs.Raylib;

namespace Game3D;

/// <summary>
/// NPC authoring page for the existing F6 per-plot NavMesh workspace.
/// Uses only the existing shared DbConnection; it never opens another connection.
/// </summary>
public static class RiftWorldPlotAiNpcStudio
{
    private static readonly Dictionary<string, string> SelectedNpcByPlot = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, bool> GoalModeByPlot = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, long> LastEnsureByPlot = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, string> StatusByPlot = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, long> StatusAtByPlot = new(StringComparer.Ordinal);

    public static void Draw(DbConnection connection, WorldPlotParcel plot, float x, float y,
        float width, float height, Vector2 mouse)
    {
        Heading(x, y, "PLOT NPC MANAGEMENT");
        y += 27;
        TextDim(x, y, "Spawn persistent NPCs that share this plot's server NavMesh. NPC movement is advanced by the existing Maincloud AI schedule.");
        y += 28;

        var entitlement = connection.Db.WorldPlotAiEditorEntitlement.Iter()
            .FirstOrDefault(row => SameIdentity(row.Identity.ToString(), plot.Owner.ToString()));
        if (entitlement is null || !entitlement.Enabled)
        {
            MessageBox(x, y, width, "PLOT AI EDITOR ENTITLEMENT REQUIRED", "A root administrator must enable this identity's Plot AI entitlement.");
            return;
        }

        var navmesh = connection.Db.WorldPlotAiNavmesh.Iter()
            .FirstOrDefault(row => string.Equals(row.PlotId, plot.PlotId, StringComparison.Ordinal));
        if (navmesh is null || string.IsNullOrWhiteSpace(navmesh.PlotId))
        {
            long now = Environment.TickCount64;
            if (!LastEnsureByPlot.TryGetValue(plot.PlotId, out long last) || now - last > 2500)
            {
                LastEnsureByPlot[plot.PlotId] = now;
                try { connection.Reducers.EnsureWorldPlotAi(plot.PlotId); }
                catch (Exception ex) { SetStatus(plot.PlotId, "NavMesh setup failed: " + ex.GetBaseException().Message); }
            }
            MessageBox(x, y, width, "INITIALIZING PLOT NAVMESH", "The NPC system uses the existing 24 x 16 plot grid. Reopen this page after the row arrives.");
            DrawStatus(plot.PlotId, x, y + 102, width);
            return;
        }

        var npcs = connection.Db.WorldPlotAiNpc.Iter()
            .Where(row => row.PlotId == plot.PlotId && SameIdentity(row.Owner.ToString(), plot.Owner.ToString()))
            .OrderBy(row => row.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(row => row.NpcId, StringComparer.Ordinal)
            .ToList();

        if (!SelectedNpcByPlot.TryGetValue(plot.PlotId, out string? selectedId) ||
            !npcs.Any(row => string.Equals(row.NpcId, selectedId, StringComparison.Ordinal)))
        {
            selectedId = npcs.FirstOrDefault()?.NpcId ?? string.Empty;
            SelectedNpcByPlot[plot.PlotId] = selectedId;
        }
        if (!GoalModeByPlot.ContainsKey(plot.PlotId)) GoalModeByPlot[plot.PlotId] = false;

        float spawnY = y;
        float spawnW = 112;
        if (Button(new Rectangle(x, spawnY, spawnW, 30), "+ GUARD", mouse, true, false))
            Spawn(connection, plot, navmesh, npcs, "guard");
        if (Button(new Rectangle(x + 120, spawnY, spawnW, 30), "+ WORKER", mouse, true, false))
            Spawn(connection, plot, navmesh, npcs, "worker");
        if (Button(new Rectangle(x + 240, spawnY, spawnW, 30), "+ VILLAGER", mouse, true, false))
            Spawn(connection, plot, navmesh, npcs, "villager");
        TextDim(x + 370, spawnY + 9, npcs.Count.ToString(CultureInfo.InvariantCulture) + " / 16 NPCs");

        float panelY = spawnY + 43;
        float leftW = MathF.Min(252, width * 0.38f);
        float rightX = x + leftW + 14;
        float rightW = MathF.Max(160, width - leftW - 14);
        float panelH = MathF.Max(220, height - 78);

        Rl.DrawRectangleRounded(new Rectangle(x, panelY, leftW, panelH), 0.035f, 6, new Color(14, 22, 36, 255));
        Rl.DrawRectangleLinesEx(new Rectangle(x, panelY, leftW, panelH), 1, new Color(71, 91, 117, 255));
        Heading(x + 10, panelY + 9, "PLOT NPCs");
        TextDim(x + 10, panelY + 31, "Select an NPC to configure it.");

        if (npcs.Count == 0)
        {
            TextDim(x + 12, panelY + 68, "No NPCs yet. Spawn a Guard, Worker or Villager above.");
        }
        else
        {
            float rowY = panelY + 56;
            float rowH = MathF.Min(25, (panelH - 68) / Math.Max(1, npcs.Count));
            foreach (WorldPlotAiNpc npc in npcs.Take(16))
            {
                bool selected = string.Equals(npc.NpcId, selectedId, StringComparison.Ordinal);
                Rectangle row = new(x + 8, rowY, leftW - 16, rowH - 2);
                Rl.DrawRectangleRounded(row, 0.08f, 4,
                    selected ? new Color(64, 77, 98, 255) : new Color(24, 35, 52, 255));
                Rl.DrawRectangleLinesEx(row, 1, selected ? new Color(220, 184, 110, 255) : new Color(56, 72, 92, 255));
                string state = npc.Enabled ? "ACTIVE" : "PAUSED";
                string label = Clip(npc.DisplayName, 17) + "  ·  " + npc.NpcType.ToUpperInvariant();
                Rl.DrawText(label, (int)row.X + 7, (int)row.Y + 4, 10, Color.White);
                Rl.DrawText(state, (int)(row.X + row.Width - 55), (int)row.Y + 4, 8,
                    npc.Enabled ? new Color(117, 222, 165, 255) : new Color(159, 169, 184, 255));
                if (Rl.CheckCollisionPointRec(mouse, row) && Rl.IsMouseButtonPressed(MouseButton.Left))
                {
                    SelectedNpcByPlot[plot.PlotId] = npc.NpcId;
                    GoalModeByPlot[plot.PlotId] = false;
                    selectedId = npc.NpcId;
                }
                rowY += rowH;
            }
        }

        Rl.DrawRectangleRounded(new Rectangle(rightX, panelY, rightW, panelH), 0.035f, 6, new Color(14, 22, 36, 255));
        Rl.DrawRectangleLinesEx(new Rectangle(rightX, panelY, rightW, panelH), 1, new Color(71, 91, 117, 255));

        WorldPlotAiNpc? selectedNpc = npcs.FirstOrDefault(row => string.Equals(row.NpcId, selectedId, StringComparison.Ordinal));
        if (selectedNpc is null || string.IsNullOrWhiteSpace(selectedNpc.NpcId))
        {
            Heading(rightX + 12, panelY + 12, "NPC CONTROLS");
            TextDim(rightX + 12, panelY + 43, "Select an NPC or spawn one to begin.");
            DrawStatus(plot.PlotId, rightX + 10, panelY + panelH - 28, rightW - 20);
            return;
        }

        var npcSelected = selectedNpc;
        Heading(rightX + 12, panelY + 10, Clip(npcSelected.DisplayName, 30).ToUpperInvariant());
        TextDim(rightX + 12, panelY + 33,
            npcSelected.NpcType.ToUpperInvariant() + "  ·  " + npcSelected.Behaviour.ToUpperInvariant() +
            "  ·  CELL " + npcSelected.CellX + "," + npcSelected.CellY + "  ·  STEPS " + npcSelected.StepCounter);

        float actionY = panelY + 55;
        float actionW = MathF.Min(130, (rightW - 34) / 2f);
        if (Button(new Rectangle(rightX + 10, actionY, actionW, 29), npcSelected.Enabled ? "PAUSE NPC" : "START NPC",
            mouse, true, npcSelected.Enabled))
        {
            try
            {
                connection.Reducers.SetWorldPlotAiNpcEnabled(plot.PlotId, npcSelected.NpcId, !npcSelected.Enabled);
                SetStatus(plot.PlotId, npcSelected.Enabled ? "NPC pause requested." : "NPC start requested.");
            }
            catch (Exception ex) { SetStatus(plot.PlotId, "NPC start/pause failed: " + ex.GetBaseException().Message); }
        }

        string nextBehaviour = npcSelected.Behaviour switch
        {
            "patrol" => "wander",
            "wander" => "sentry",
            _ => "patrol"
        };
        if (Button(new Rectangle(rightX + 20 + actionW, actionY, actionW, 29), "MODE: " + npcSelected.Behaviour.ToUpperInvariant(),
            mouse, true, false))
        {
            try
            {
                connection.Reducers.SetWorldPlotAiNpcBehaviour(plot.PlotId, npcSelected.NpcId, nextBehaviour);
                SetStatus(plot.PlotId, "NPC behaviour changed to " + nextBehaviour + ".");
            }
            catch (Exception ex) { SetStatus(plot.PlotId, "Behaviour change failed: " + ex.GetBaseException().Message); }
        }

        float goalY = actionY + 37;
        bool goalMode = GoalModeByPlot[plot.PlotId];
        if (Button(new Rectangle(rightX + 10, goalY, actionW, 29), goalMode ? "CANCEL GOAL" : "SET GOAL",
            mouse, true, goalMode))
        {
            GoalModeByPlot[plot.PlotId] = !goalMode;
            goalMode = !goalMode;
            SetStatus(plot.PlotId, goalMode ? "Click a walkable grid cell to assign a destination." : "Goal selection cancelled.");
        }
        if (Button(new Rectangle(rightX + 20 + actionW, goalY, actionW, 29), "DELETE NPC", mouse, true, false))
        {
            try
            {
                connection.Reducers.DeleteWorldPlotAiNpc(plot.PlotId, npcSelected.NpcId);
                SelectedNpcByPlot[plot.PlotId] = string.Empty;
                GoalModeByPlot[plot.PlotId] = false;
                SetStatus(plot.PlotId, "NPC removal requested.");
            }
            catch (Exception ex) { SetStatus(plot.PlotId, "Delete failed: " + ex.GetBaseException().Message); }
        }

        float mapTop = goalY + 42;
        float mapCell = MathF.Min((rightW - 24) / Math.Max(1, (int)navmesh.Columns),
            (panelH - (mapTop - panelY) - 38) / Math.Max(1, (int)navmesh.Rows));
        mapCell = Math.Clamp(mapCell, 6f, 17f);
        float mapW = mapCell * navmesh.Columns;
        float mapH = mapCell * navmesh.Rows;
        float mapX = rightX + MathF.Max(10, (rightW - mapW) * 0.5f);
        float mapY = mapTop;

        Rl.DrawRectangle((int)mapX - 2, (int)mapY - 2, (int)mapW + 4, (int)mapH + 4, new Color(7, 12, 20, 255));
        for (int row = 0; row < (int)navmesh.Rows; row++)
        for (int col = 0; col < (int)navmesh.Columns; col++)
        {
            int index = row * (int)navmesh.Columns + col;
            bool blocked = index < navmesh.BlockedMask.Length && navmesh.BlockedMask[index] == '1';
            var cellRect = new Rectangle(mapX + col * mapCell, mapY + row * mapCell, mapCell - 1, mapCell - 1);
            Rl.DrawRectangleRec(cellRect, blocked ? new Color(87, 55, 59, 255) : new Color(34, 54, 70, 255));
        }

        foreach (WorldPlotAiNpc npc in npcs)
        {
            float nx = mapX + (npc.CellX + 0.5f) * mapCell;
            float ny = mapY + (npc.CellY + 0.5f) * mapCell;
            bool selected = string.Equals(npc.NpcId, npcSelected.NpcId, StringComparison.Ordinal);
            Color dot = selected ? new Color(255, 198, 100, 255) : NpcColor(npc.NpcType);
            Rl.DrawCircleV(new Vector2(nx, ny), selected ? MathF.Max(4, mapCell * 0.34f) : MathF.Max(3, mapCell * 0.25f), dot);
        }

        float gx = mapX + (npcSelected.TargetX + 0.5f) * mapCell;
        float gy = mapY + (npcSelected.TargetY + 0.5f) * mapCell;
        Rl.DrawCircleLines((int)gx, (int)gy, MathF.Max(4, mapCell * 0.38f), new Color(255, 220, 145, 255));
        Rl.DrawText(goalMode ? "CLICK A WALKABLE CELL TO SET NPC DESTINATION" : "GRID · BLOCKED CELLS RED · SELECTED NPC GOLD",
            (int)rightX + 11, (int)(mapY + mapH + 8), 9, goalMode ? new Color(255, 210, 140, 255) : new Color(156, 174, 194, 255));

        if (goalMode && Rl.IsMouseButtonPressed(MouseButton.Left) && !Rl.IsMouseButtonDown(MouseButton.Right) &&
            mouse.X >= mapX && mouse.Y >= mapY && mouse.X < mapX + mapW && mouse.Y < mapY + mapH)
        {
            int cellX = (int)((mouse.X - mapX) / mapCell);
            int cellY = (int)((mouse.Y - mapY) / mapCell);
            try
            {
                connection.Reducers.SetWorldPlotAiNpcGoal(plot.PlotId, npcSelected.NpcId, cellX, cellY);
                GoalModeByPlot[plot.PlotId] = false;
                SetStatus(plot.PlotId, "NPC destination sent to Maincloud.");
            }
            catch (Exception ex) { SetStatus(plot.PlotId, "Goal update failed: " + ex.GetBaseException().Message); }
        }

        DrawStatus(plot.PlotId, rightX + 10, panelY + panelH - 22, rightW - 20);
    }

    private static void Spawn(DbConnection connection, WorldPlotParcel plot, WorldPlotAiNavmesh navmesh,
        IReadOnlyList<WorldPlotAiNpc> current, string type)
    {
        if (current.Count >= 16)
        {
            SetStatus(plot.PlotId, "This plot already has 16 NPCs.");
            return;
        }

        if (!FindFreeCell(navmesh, current, out int cellX, out int cellY))
        {
            SetStatus(plot.PlotId, "No free walkable spawn cell was found.");
            return;
        }

        int ordinal = current.Count(row => string.Equals(row.NpcType, type, StringComparison.OrdinalIgnoreCase)) + 1;
        string name = type switch
        {
            "guard" => "Guard " + ordinal,
            "worker" => "Worker " + ordinal,
            _ => "Villager " + ordinal
        };
        string npcId = Guid.NewGuid().ToString("N");
        try
        {
            connection.Reducers.SpawnWorldPlotAiNpc(plot.PlotId, npcId, name, type, cellX, cellY);
            SelectedNpcByPlot[plot.PlotId] = npcId;
            SetStatus(plot.PlotId, name + " spawn requested. It will appear after Maincloud sync.");
        }
        catch (Exception ex) { SetStatus(plot.PlotId, "NPC spawn failed: " + ex.GetBaseException().Message); }
    }

    private static bool FindFreeCell(WorldPlotAiNavmesh navmesh, IReadOnlyList<WorldPlotAiNpc> npcs, out int cellX, out int cellY)
    {
        int columns = (int)navmesh.Columns;
        int rows = (int)navmesh.Rows;
        int centerX = columns / 2;
        int centerY = rows / 2;
        for (int radius = 0; radius < Math.Max(columns, rows); radius++)
        {
            for (int y = 0; y < rows; y++)
            for (int x = 0; x < columns; x++)
            {
                if (Math.Max(Math.Abs(x - centerX), Math.Abs(y - centerY)) != radius) continue;
                int index = y * columns + x;
                if (index >= navmesh.BlockedMask.Length || navmesh.BlockedMask[index] != '0') continue;
                if (npcs.Any(npc => npc.CellX == x && npc.CellY == y)) continue;
                cellX = x;
                cellY = y;
                return true;
            }
        }
        cellX = 0;
        cellY = 0;
        return false;
    }

    private static Color NpcColor(string type) => type switch
    {
        "guard" => new Color(110, 161, 224, 255),
        "worker" => new Color(103, 205, 146, 255),
        _ => new Color(226, 164, 104, 255)
    };

    private static void DrawStatus(string plotId, float x, float y, float width)
    {
        if (!StatusByPlot.TryGetValue(plotId, out string? status) || string.IsNullOrWhiteSpace(status)) return;
        if (!StatusAtByPlot.TryGetValue(plotId, out long at) || Environment.TickCount64 - at > 7000) return;
        Rl.DrawText(Clip(status, Math.Max(20, (int)(width / 6))), (int)x, (int)y, 9, new Color(216, 205, 171, 255));
    }

    private static void SetStatus(string plotId, string value)
    {
        StatusByPlot[plotId] = value;
        StatusAtByPlot[plotId] = Environment.TickCount64;
    }

    private static void MessageBox(float x, float y, float width, string title, string message)
    {
        Rl.DrawRectangleRounded(new Rectangle(x, y + 12, width, 104), 0.06f, 7, new Color(34, 27, 28, 255));
        Rl.DrawRectangleLinesEx(new Rectangle(x, y + 12, width, 104), 1.5f, new Color(175, 91, 81, 255));
        Rl.DrawText(title, (int)x + 14, (int)y + 30, 15, new Color(245, 177, 159, 255));
        Rl.DrawText(Clip(message, 100), (int)x + 14, (int)y + 62, 11, new Color(210, 203, 203, 255));
    }

    private static bool Button(Rectangle rect, string label, Vector2 mouse, bool enabled, bool active)
    {
        bool hot = enabled && Rl.CheckCollisionPointRec(mouse, rect);
        Color fill = !enabled ? new Color(24, 29, 38, 255) : active ? new Color(92, 75, 43, 255) : hot ? new Color(53, 75, 99, 255) : new Color(29, 43, 62, 255);
        Rl.DrawRectangleRounded(rect, 0.12f, 5, fill);
        Rl.DrawRectangleLinesEx(rect, 1, enabled ? new Color(143, 158, 181, 255) : new Color(70, 77, 90, 255));
        int size = 10;
        while (size > 8 && Rl.MeasureText(label, size) > rect.Width - 8) size--;
        Rl.DrawText(label, (int)(rect.X + (rect.Width - Rl.MeasureText(label, size)) * 0.5f),
            (int)(rect.Y + (rect.Height - size) * 0.5f), size,
            enabled ? Color.White : new Color(111, 119, 132, 255));
        return hot && Rl.IsMouseButtonPressed(MouseButton.Left);
    }

    private static bool SameIdentity(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    private static string Clip(string value, int max) => value.Length <= max ? value : value[..Math.Max(1, max - 1)] + "…";
    private static void Heading(float x, float y, string value) => Rl.DrawText(value, (int)x, (int)y, 18, new Color(230, 209, 164, 255));
    private static void TextDim(float x, float y, string value) => Rl.DrawText(value, (int)x, (int)y, 10, new Color(151, 169, 191, 255));
}
