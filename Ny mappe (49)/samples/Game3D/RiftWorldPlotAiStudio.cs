#nullable enable
// RIFTWORLD_PLOT_AI_STUDIO_CLIENT_V1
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
/// Native C# plot-owner editor for the server-authoritative Plot AI cursor.
/// All state comes from the existing NetClient-owned DbConnection cache.
/// This class never creates a connection and does not capture 1-8 action-bar keys.
/// </summary>
public static class RiftWorldPlotAiStudio
{
    private enum Tool { Wall, Erase, Goal }
    private sealed class CursorVisualState
    {
        public bool Initialized;
        public ulong StepCounter;
        public long StartedAt;
        public Vector2 From;
        public Vector2 To;
        public Vector2 Current;
    }

    private static readonly Dictionary<string, Tool> Tools = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, CursorVisualState> CursorVisuals = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, long> LastEnsureRequest = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, long> LastEnsureAllRequest = new(StringComparer.Ordinal);
    private static string _status = "Ready.";
    private static long _statusAt;

    public static void Draw(
        DbConnection connection,
        WorldPlotParcel plot,
        float x,
        float y,
        float width,
        float height,
        Vector2 mouse)
    {
        Heading(x, y, "SERVER-AUTHORITATIVE NAVMESH & AI CURSOR");
        y += 30;
        TextDim(x, y, "PLOT  " + plot.PlotId + "    BOUNDS  X " + F(plot.MinX) + "–" + F(plot.MaxX) +
            "    Z " + F(plot.MinZ) + "–" + F(plot.MaxZ));
        y += 22;

        WorldPlotAiEditorEntitlement? entitlement = connection.Db.WorldPlotAiEditorEntitlement.Iter()
            .FirstOrDefault(row => SameIdentity(row.Identity.ToString(), plot.Owner.ToString()));
        if (entitlement is null || !entitlement.Enabled)
        {
            Rl.DrawRectangleRounded(new Rectangle(x, y + 12, width, 130), 0.06f, 7, new Color(34, 27, 28, 255));
            Rl.DrawRectangleLinesEx(new Rectangle(x, y + 12, width, 130), 1.5f, new Color(175, 91, 81, 255));
            Rl.DrawText("ACTION BAR EDITOR ENTITLEMENT REQUIRED", (int)x + 16, (int)y + 30, 18, new Color(245, 177, 159, 255));
            Rl.DrawText("A RiftWorld root administrator must grant this identity the Plot AI / Action Bar Editor entitlement.",
                (int)x + 16, (int)y + 62, 13, new Color(210, 203, 203, 255));
            Rl.DrawText("The server checks this entitlement again on every configuration reducer and AI tick.",
                (int)x + 16, (int)y + 87, 12, new Color(177, 185, 198, 255));
            return;
        }

        RequestEnsureAllOwnedPlots(connection, plot.Owner.ToString());

        WorldPlotAiNavmesh? navmesh = connection.Db.WorldPlotAiNavmesh.Iter()
            .FirstOrDefault(row => string.Equals(row.PlotId, plot.PlotId, StringComparison.Ordinal));
        WorldPlotAiAgent? agent = connection.Db.WorldPlotAiAgent.Iter()
            .FirstOrDefault(row => string.Equals(row.PlotId, plot.PlotId, StringComparison.Ordinal));

        if (navmesh is null || agent is null)
        {
            RequestEnsure(connection, plot.PlotId);
            Rl.DrawRectangleRounded(new Rectangle(x, y + 18, width, 92), 0.05f, 7, new Color(24, 35, 51, 255));
            Rl.DrawText("CREATING THIS PLOT'S PRIVATE NAVMESH AND AI CURSOR…", (int)x + 16, (int)y + 40, 15, Color.White);
            Rl.DrawText("The first setup is stored in Maincloud. No other plot is modified.",
                (int)x + 16, (int)y + 67, 12, new Color(162, 181, 205, 255));
            return;
        }

        var mesh = navmesh;
        var cursor = agent;
        if (!Tools.ContainsKey(plot.PlotId)) Tools[plot.PlotId] = Tool.Wall;

        float controlsY = y + 5;
        float buttonH = 30;
        float gap = 7;
        float bx = x;
        float startW = 106;
        if (Button(new Rectangle(bx, controlsY, startW, buttonH), cursor.Enabled ? "PAUSE AI" : "START AI", mouse, true, cursor.Enabled))
        {
            try
            {
                connection.Reducers.SetWorldPlotAiEnabled(plot.PlotId, !cursor.Enabled);
                SetStatus(cursor.Enabled ? "AI cursor pause requested." : "AI cursor start requested.");
            }
            catch (Exception ex) { SetStatus("Start/pause failed: " + ex.GetBaseException().Message); }
        }
        bx += startW + gap;

        float modeW = 112;
        string modeLabel = string.Equals(cursor.Behaviour, "sentry", StringComparison.OrdinalIgnoreCase) ? "MODE: SENTRY" : "MODE: WANDER";
        if (Button(new Rectangle(bx, controlsY, modeW, buttonH), modeLabel, mouse, true, false))
        {
            string next = string.Equals(cursor.Behaviour, "sentry", StringComparison.OrdinalIgnoreCase) ? "wander" : "sentry";
            try { connection.Reducers.SetWorldPlotAiBehaviour(plot.PlotId, next); SetStatus("AI behaviour changed to " + next + "."); }
            catch (Exception ex) { SetStatus("Behaviour change failed: " + ex.GetBaseException().Message); }
        }
        bx += modeW + gap;

        float toolW = 82;
        if (Button(new Rectangle(bx, controlsY, toolW, buttonH), "WALL TOOL", mouse, true, Tools[plot.PlotId] == Tool.Wall)) Tools[plot.PlotId] = Tool.Wall;
        bx += toolW + 5;
        if (Button(new Rectangle(bx, controlsY, toolW, buttonH), "ERASE", mouse, true, Tools[plot.PlotId] == Tool.Erase)) Tools[plot.PlotId] = Tool.Erase;
        bx += toolW + 5;
        if (Button(new Rectangle(bx, controlsY, toolW, buttonH), "SET GOAL", mouse, true, Tools[plot.PlotId] == Tool.Goal)) Tools[plot.PlotId] = Tool.Goal;
        bx += toolW + 5;
        if (Button(new Rectangle(bx, controlsY, 94, buttonH), "RESET GRID", mouse, true, false))
        {
            try { connection.Reducers.ResetWorldPlotAiNavmesh(plot.PlotId); SetStatus("Navmesh reset requested."); }
            catch (Exception ex) { SetStatus("Grid reset failed: " + ex.GetBaseException().Message); }
        }

        string state = cursor.Enabled ? "RUNNING ON MAINcloud" : "PAUSED";
        string behaviour = string.Equals(cursor.Behaviour, "sentry", StringComparison.OrdinalIgnoreCase) ? "SENTRY" : "AUTONOMOUS WANDER";
        Rl.DrawText("AI  " + state + "    " + behaviour + "    SERVER STEPS  " + cursor.StepCounter.ToString(CultureInfo.InvariantCulture),
            (int)x, (int)(controlsY + 39), 11, cursor.Enabled ? new Color(112, 220, 161, 255) : new Color(188, 190, 198, 255));

        float mapTop = controlsY + 60;
        float availableH = MathF.Max(120, height - 95);
        float cell = MathF.Min((width - 12) / Math.Max(1, (int)mesh.Columns), (availableH - 4) / Math.Max(1, (int)mesh.Rows));
        cell = Math.Clamp(cell, 8f, 26f);
        float mapW = cell * mesh.Columns;
        float mapH = cell * mesh.Rows;
        float mapX = x + MathF.Max(0, (width - mapW) * 0.5f);
        float mapY = mapTop;
        var path = ParsePath(cursor.PathCells);

        Rl.DrawRectangle((int)mapX - 2, (int)mapY - 2, (int)mapW + 4, (int)mapH + 4, new Color(8, 13, 21, 255));
        for (int row = 0; row < (int)mesh.Rows; row++)
        for (int col = 0; col < (int)mesh.Columns; col++)
        {
            int index = row * (int)mesh.Columns + col;
            bool blocked = index < mesh.BlockedMask.Length && mesh.BlockedMask[index] == '1';
            bool onPath = path.Contains((col, row));
            var rect = new Rectangle(mapX + col * cell, mapY + row * cell, cell - 1, cell - 1);
            Color fill = blocked ? new Color(77, 62, 64, 255) : onPath ? new Color(34, 105, 93, 255) : new Color(37, 54, 70, 255);
            Rl.DrawRectangleRec(rect, fill);
            if (blocked) Rl.DrawRectangleLinesEx(rect, 1, new Color(148, 102, 96, 255));
        }

        if (cursor.TargetX >= 0 && cursor.TargetY >= 0 && cursor.TargetX < mesh.Columns && cursor.TargetY < mesh.Rows)
        {
            float tx = mapX + (cursor.TargetX + 0.5f) * cell;
            float ty = mapY + (cursor.TargetY + 0.5f) * cell;
            Rl.DrawCircleV(new Vector2(tx, ty), MathF.Max(4, cell * 0.27f), new Color(255, 178, 78, 255));
            Rl.DrawCircleLines((int)tx, (int)ty, MathF.Max(5, cell * 0.34f), new Color(255, 225, 156, 255));
        }

        if (!CursorVisuals.TryGetValue(plot.PlotId, out CursorVisualState? cursorVisual))
        {
            var initialCell = new Vector2(cursor.CellX, cursor.CellY);
            cursorVisual = new CursorVisualState
            {
                Initialized = true,
                StepCounter = cursor.StepCounter,
                StartedAt = Environment.TickCount64,
                From = initialCell,
                To = initialCell,
                Current = initialCell
            };
            CursorVisuals[plot.PlotId] = cursorVisual;
        }
        else if (cursorVisual.StepCounter != cursor.StepCounter)
        {
            cursorVisual.From = cursorVisual.Current;
            cursorVisual.To = new Vector2(cursor.CellX, cursor.CellY);
            cursorVisual.StepCounter = cursor.StepCounter;
            cursorVisual.StartedAt = Environment.TickCount64;
        }
        float cursorLerp = Math.Clamp((Environment.TickCount64 - cursorVisual.StartedAt) / 330f, 0f, 1f);
        cursorVisual.Current = Vector2.Lerp(cursorVisual.From, cursorVisual.To, cursorLerp);
        float cx = mapX + (cursorVisual.Current.X + 0.5f) * cell;
        float cy = mapY + (cursorVisual.Current.Y + 0.5f) * cell;
        Rl.DrawCircleV(new Vector2(cx, cy), MathF.Max(5, cell * 0.34f), new Color(79, 207, 255, 255));
        Rl.DrawCircleLines((int)cx, (int)cy, MathF.Max(7, cell * 0.44f), Color.White);
        Rl.DrawLine((int)(cx - cell * 0.65f), (int)cy, (int)(cx + cell * 0.65f), (int)cy, Color.White);
        Rl.DrawLine((int)cx, (int)(cy - cell * 0.65f), (int)cx, (int)(cy + cell * 0.65f), Color.White);

        Rl.DrawText("CLICK CELLS: " + (Tools[plot.PlotId] switch { Tool.Wall => "PLACE WALL", Tool.Erase => "ERASE WALL", _ => "SET AI DESTINATION" }),
            (int)x, (int)(mapY + mapH + 9), 11, new Color(169, 190, 213, 255));
        Rl.DrawText("BLUE = AI CURSOR   AMBER = GOAL   GREEN = A* ROUTE   RED = BLOCKED", (int)x,
            (int)(mapY + mapH + 27), 10, new Color(150, 164, 183, 255));

        if (Rl.IsMouseButtonPressed(MouseButton.Left) && !Rl.IsMouseButtonDown(MouseButton.Right) &&
            mouse.X >= mapX && mouse.Y >= mapY && mouse.X < mapX + mapW && mouse.Y < mapY + mapH)
        {
            int cellX = (int)((mouse.X - mapX) / cell);
            int cellY = (int)((mouse.Y - mapY) / cell);
            try
            {
                switch (Tools[plot.PlotId])
                {
                    case Tool.Wall:
                        connection.Reducers.SetWorldPlotAiCell(plot.PlotId, cellX, cellY, true);
                        SetStatus("Wall cell update sent to Maincloud.");
                        break;
                    case Tool.Erase:
                        connection.Reducers.SetWorldPlotAiCell(plot.PlotId, cellX, cellY, false);
                        SetStatus("Walkable cell update sent to Maincloud.");
                        break;
                    case Tool.Goal:
                        connection.Reducers.SetWorldPlotAiGoal(plot.PlotId, cellX, cellY);
                        SetStatus("AI destination updated on Maincloud.");
                        break;
                }
            }
            catch (Exception ex) { SetStatus("Cell edit failed: " + ex.GetBaseException().Message); }
        }

        if (!string.IsNullOrWhiteSpace(_status) && Environment.TickCount64 - _statusAt < 6000)
            Rl.DrawText(Clip(_status, 112), (int)x, (int)(y + height - 16), 10, new Color(208, 202, 170, 255));
    }

    private static void RequestEnsureAllOwnedPlots(DbConnection connection, string ownerIdentity)
    {
        long now = Environment.TickCount64;
        if (LastEnsureAllRequest.TryGetValue(ownerIdentity, out long last) && now - last < 5000) return;
        LastEnsureAllRequest[ownerIdentity] = now;
        try { connection.Reducers.EnsureWorldPlotAiForOwnedPlots(); }
        catch (Exception ex) { SetStatus("Could not initialize all owned plots: " + ex.GetBaseException().Message); }
    }

    private static void RequestEnsure(DbConnection connection, string plotId)
    {
        long now = Environment.TickCount64;
        if (LastEnsureRequest.TryGetValue(plotId, out long last) && now - last < 2500) return;
        LastEnsureRequest[plotId] = now;
        try { connection.Reducers.EnsureWorldPlotAi(plotId); }
        catch (Exception ex) { SetStatus("Could not initialize Plot AI: " + ex.GetBaseException().Message); }
    }

    private static bool SameIdentity(string a, string b) =>
        string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static HashSet<(int X, int Y)> ParsePath(string? value)
    {
        var result = new HashSet<(int X, int Y)>();
        if (string.IsNullOrWhiteSpace(value)) return result;
        foreach (string token in value.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] pair = token.Split(',');
            if (pair.Length == 2 && int.TryParse(pair[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int px) &&
                int.TryParse(pair[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int py))
                result.Add((px, py));
        }
        return result;
    }

    private static bool Button(Rectangle rect, string label, Vector2 mouse, bool enabled, bool active)
    {
        bool hot = enabled && Rl.CheckCollisionPointRec(mouse, rect);
        Color fill = !enabled ? new Color(24, 29, 38, 255) : active ? new Color(92, 75, 43, 255) : hot ? new Color(53, 75, 99, 255) : new Color(29, 43, 62, 255);
        Rl.DrawRectangleRounded(rect, 0.12f, 5, fill);
        Rl.DrawRectangleLinesEx(rect, 1, enabled ? new Color(143, 158, 181, 255) : new Color(70, 77, 90, 255));
        int size = 10;
        while (size > 8 && Rl.MeasureText(label, size) > rect.Width - 8) size--;
        Rl.DrawText(label, (int)(rect.X + (rect.Width - Rl.MeasureText(label, size)) * 0.5f), (int)(rect.Y + (rect.Height - size) * 0.5f), size,
            enabled ? Color.White : new Color(111, 119, 132, 255));
        return hot && Rl.IsMouseButtonPressed(MouseButton.Left);
    }

    private static void Heading(float x, float y, string value) => Rl.DrawText(value, (int)x, (int)y, 18, new Color(230, 209, 164, 255));
    private static void TextDim(float x, float y, string value) => Rl.DrawText(value, (int)x, (int)y, 11, new Color(151, 169, 191, 255));
    private static string F(float value) => value.ToString("0.0", CultureInfo.InvariantCulture);
    private static string Clip(string value, int max) => value.Length <= max ? value : value[..Math.Max(1, max - 1)] + "…";
    private static void SetStatus(string value) { _status = value; _statusAt = Environment.TickCount64; }
}
