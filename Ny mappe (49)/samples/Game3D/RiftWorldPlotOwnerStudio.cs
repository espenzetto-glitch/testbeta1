#nullable enable

using System;
using System.Globalization;
using System.Linq;
using Raylib_cs;
using RiftWorld.WorldPlots;
using SpacetimeDB.Types;
using Rl = Raylib_cs.Raylib;

namespace RiftWorld.Net;

/// <summary>
/// Player-scoped mini editor for plots owned by the current SpacetimeDB identity.
/// It is deliberately not a global Admin role. Every write is sent through the
/// existing RiftWorldCommandBus and remains subject to server-side owner checks.
/// </summary>
public static class RiftWorldPlotOwnerStudio
{
    private static readonly Color Backdrop = new(10, 14, 23, 246);
    private static readonly Color Surface = new(20, 26, 38, 255);
    private static readonly Color SurfaceAlt = new(27, 35, 49, 255);
    private static readonly Color Accent = new(207, 166, 91, 255);
    private static readonly Color Text = new(235, 237, 241, 255);
    private static readonly Color Muted = new(150, 162, 180, 255);
    private static readonly Color Green = new(102, 207, 137, 255);
    private static readonly Color Red = new(222, 105, 96, 255);

    private static readonly string[] SubjectTypes =
        { "item", "key", "rarity", "player", "prefab", "entity", "tag" };

    private static string _identity = string.Empty;
    private static readonly System.Collections.Generic.HashSet<string> KnownOwnedPlots = new(StringComparer.Ordinal);
    private static bool _ownershipSnapshotReady;
    private static bool _open;
    private static int _tab;
    private static string _selectedPlotId = string.Empty;
    private static string _status = "Your personal plot tools are ready.";
    private static string _focusedField = string.Empty;

    private static string _ruleId = "owner-rule-001";
    private static string _subjectType = "item";
    private static string _matchValue = string.Empty;
    private static string _effect = "deny";
    private static string _ruleMessage = "This item is not permitted inside this plot.";
    private static bool _ruleEnabled = true;
    private static string _rulePlotDraft = string.Empty;

    private static string _objectId = "my-plot-object-001";
    private static string _prefabId = "Cube";
    private static string _objectX = "0";
    private static string _objectY = "0";
    private static string _objectZ = "0";
    private static string _selectedObjectId = string.Empty;

    private static string _collaboratorIdentity = string.Empty;
    private static bool _collaboratorCanBuild = true;

    public static bool IsOpen => _open;

    /// <summary>
    /// Called from GameUi once per frame. A newly-owned plot is detected from the
    /// subscribed WorldPlotParcel table; the panel opens only after ownership is
    /// authoritative in the local database cache.
    /// </summary>
    public static void Draw(NetClient net)
    {
        if (net is null || !net.Ready || net.Conn is null)
            return;

        string identity = NormalizeIdentity(net.Identity);
        if (!string.Equals(identity, _identity, StringComparison.Ordinal))
        {
            _identity = identity;
            KnownOwnedPlots.Clear();
            _ownershipSnapshotReady = false;
            _open = false;
            _selectedPlotId = string.Empty;
            _focusedField = string.Empty;
        }

        var ownedPlots = net.Conn.Db.WorldPlotParcel.Iter()
            .Where(plot => plot.Owned &&
                string.Equals(NormalizeIdentity(plot.Owner.ToString()), identity, StringComparison.Ordinal))
            .OrderBy(plot => plot.PlotId, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (!_ownershipSnapshotReady)
        {
            foreach (var plot in ownedPlots)
                KnownOwnedPlots.Add(plot.PlotId);
            _ownershipSnapshotReady = true;
            if (string.IsNullOrWhiteSpace(_selectedPlotId) && ownedPlots.Count > 0)
                _selectedPlotId = ownedPlots[0].PlotId;
        }
        else
        {
            var newlyOwned = ownedPlots.FirstOrDefault(plot => !KnownOwnedPlots.Contains(plot.PlotId));
            if (newlyOwned is not null)
            {
                _selectedPlotId = newlyOwned.PlotId;
                _tab = 0;
                _open = true;
                _status = "Purchase confirmed by SpacetimeDB. Your Plot Owner Studio is now unlocked.";
            }

            KnownOwnedPlots.Clear();
            foreach (var plot in ownedPlots)
                KnownOwnedPlots.Add(plot.PlotId);
        }

        if (ownedPlots.Count == 0)
        {
            _open = false;
            _selectedPlotId = string.Empty;
            _focusedField = string.Empty;
            return;
        }

        if (!_open)
        {
            DrawLauncher(ownedPlots);
            if (!Rl.IsKeyPressed(KeyboardKey.F11))
                return;

            _selectedPlotId = ownedPlots[0].PlotId;
            _open = true;
        }
        else if (Rl.IsKeyPressed(KeyboardKey.F11))
        {
            _open = false;
            _focusedField = string.Empty;
            return;
        }

        if (Rl.IsKeyPressed(KeyboardKey.Escape))
        {
            if (_focusedField.Length > 0)
                _focusedField = string.Empty;
            else
                _open = false;
        }

        var selectedPlot = ownedPlots.FirstOrDefault(plot =>
            string.Equals(plot.PlotId, _selectedPlotId, StringComparison.Ordinal));
        if (selectedPlot is null)
        {
            selectedPlot = ownedPlots[0];
            _selectedPlotId = selectedPlot.PlotId;
        }

        DrawWindow(net, selectedPlot);
    }

    private static string NormalizeIdentity(string value) =>
        (value ?? string.Empty).Replace("0x", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Trim().ToLowerInvariant();

    private static void DrawLauncher(System.Collections.Generic.IReadOnlyList<WorldPlotParcel> ownedPlots)
    {
        int sw = Rl.GetScreenWidth();
        int sh = Rl.GetScreenHeight();
        var button = new Rectangle(Math.Max(12, sw - 258), Math.Max(12, sh - 52), 246, 38);
        if (Button(button, $"MY PLOT STUDIO  ({ownedPlots.Count})  [F11]", true))
        {
            _selectedPlotId = ownedPlots[0].PlotId;
            _tab = 0;
            _open = true;
        }
    }

    private static void DrawWindow(NetClient net, WorldPlotParcel plot)
    {
        int sw = Rl.GetScreenWidth();
        int sh = Rl.GetScreenHeight();
        float width = Math.Min(760f, Math.Max(360f, sw - 24f));
        float height = Math.Min(560f, Math.Max(400f, sh - 24f));
        float x = (sw - width) * 0.5f;
        float y = (sh - height) * 0.5f;
        var panel = new Rectangle(x, y, width, height);

        Rl.DrawRectangleRec(panel, Backdrop);
        Rl.DrawRectangleLinesEx(panel, 2f, Accent);
        Rl.DrawRectangleRec(new Rectangle(x + 2, y + 2, width - 4, 38), SurfaceAlt);
        Rl.DrawText("RIFTWORLD  /  PERSONAL PLOT OWNER STUDIO", (int)x + 16, (int)y + 12, 17, Accent);

        if (Button(new Rectangle(x + width - 42, y + 7, 30, 27), "X", true))
        {
            _open = false;
            _focusedField = string.Empty;
            return;
        }

        float tabY = y + 48;
        string[] tabs = { "OVERVIEW", "GATE", "BUILD", "TEAM" };
        float tabWidth = Math.Min(160f, (width - 40f) / tabs.Length);
        for (int i = 0; i < tabs.Length; i++)
        {
            if (Button(new Rectangle(x + 16 + i * (tabWidth + 6), tabY, tabWidth, 30), tabs[i], true, _tab == i))
            {
                _tab = i;
                _focusedField = string.Empty;
            }
        }

        Rl.DrawLine((int)x + 14, (int)y + 86, (int)(x + width - 14), (int)y + 86, new Color(75, 84, 101, 255));
        float contentX = x + 20;
        float contentY = y + 100;
        float contentWidth = width - 40;

        switch (_tab)
        {
            case 0: DrawOverview(net, plot, contentX, contentY, contentWidth); break;
            case 1: DrawGate(net, plot, contentX, contentY, contentWidth); break;
            case 2: DrawBuild(net, plot, contentX, contentY, contentWidth); break;
            case 3: DrawTeam(net, plot, contentX, contentY, contentWidth); break;
        }

        Rl.DrawLine((int)x + 14, (int)(y + height - 36), (int)(x + width - 14), (int)(y + height - 36), new Color(75, 84, 101, 255));
        Rl.DrawText(Clip(_status, 100), (int)x + 18, (int)(y + height - 25), 12,
            _status.Contains("ERROR", StringComparison.OrdinalIgnoreCase) ? Red : Muted);
        Rl.DrawText("F11 close  |  Esc close  |  Owner permissions only", (int)(x + width - 292), (int)(y + height - 25), 10, Muted);
    }

    private static void DrawOverview(NetClient net, WorldPlotParcel plot, float x, float y, float width)
    {
        int objectCount = net.Conn!.Db.WorldPlotObject.Iter()
            .Count(item => string.Equals(item.PlotId, plot.PlotId, StringComparison.Ordinal));
        var monitor = net.Conn.Db.WorldPlotGateMonitor.Iter()
            .FirstOrDefault(item => string.Equals(item.PlotId, plot.PlotId, StringComparison.Ordinal));

        Label(x, y, "OWNERSHIP CONFIRMED", Green, 17); y += 34;
        Label(x, y, "PLOT  " + plot.PlotId, Text, 15); y += 26;
        Label(x, y, "SCENE  " + plot.SceneId, Text, 14); y += 25;
        Label(x, y, "OWNER  " + net.Identity, Muted, 12); y += 26;
        Label(x, y, $"BOUNDS  X[{plot.MinX:0.##}, {plot.MaxX:0.##}]  Y[{plot.MinY:0.##}, {plot.MaxY:0.##}]  Z[{plot.MinZ:0.##}, {plot.MaxZ:0.##}]", Text, 13); y += 25;
        Label(x, y, $"BUILD OBJECTS  {objectCount} / {plot.MaxObjects}    REVISION  {plot.Revision}", Text, 13); y += 25;
        Label(x, y, "GATE MONITOR  " + (monitor is null ? "NOT INITIALIZED" : monitor.Enabled ? "ENABLED" : "DISABLED"),
            monitor?.Enabled == true ? Green : Muted, 13);
        y += 46;

        if (Button(new Rectangle(x, y, Math.Min(300, width), 36), "ENTER MY PLOT  /  SERVER GATE", true))
            GameUi.RequestPlotGateEntryFromOwnerStudio(plot.PlotId, plot.SceneId);
        if (Button(new Rectangle(x + Math.Min(316, width * 0.52f), y, Math.Min(250, width * 0.43f), 36), "MANAGE GATE RULES", true))
            _tab = 1;
        y += 52;
        Label(x, y, "This is a plot-scoped owner editor, not a global administrator account.", Muted, 12);
        y += 22;
        Label(x, y, "Every save is sent through the existing C# 15 command bus and checked by the server.", Muted, 12);
    }

    private static void DrawGate(NetClient net, WorldPlotParcel plot, float x, float y, float width)
    {
        var connection = net.Conn!;
        var monitor = connection.Db.WorldPlotGateMonitor.Iter()
            .FirstOrDefault(item => string.Equals(item.PlotId, plot.PlotId, StringComparison.Ordinal));

        Label(x, y, "PLOT GATE MONITOR", Accent, 15);
        y += 28;
        if (monitor is null)
        {
            Label(x, y, "No gate monitor record exists for this plot yet.", Muted, 12);
            if (Button(new Rectangle(x + 330, y - 4, 280, 30), "INITIALIZE MY GATE MONITOR", true))
                SetStatus(global::Game3D.RiftWorldCommandBus.Dispatch(
                    new global::Game3D.WorldPlotGateEnsureCommand(plot.PlotId)),
                    "Gate monitor initialization requested.");
            y += 40;
        }
        else
        {
            Label(x, y, "CURRENT STATE  " + (monitor.Enabled ? "ENABLED" : "DISABLED") + "   REV " + monitor.Revision,
                monitor.Enabled ? Green : Muted, 13);
            if (Button(new Rectangle(x + 330, y - 4, 260, 30), monitor.Enabled ? "DISABLE GATE" : "ENABLE GATE", true))
                SetStatus(global::Game3D.RiftWorldCommandBus.Dispatch(
                    new global::Game3D.WorldPlotGateConfigureCommand(plot.PlotId, !monitor.Enabled)),
                    "Gate monitor change requested.");
            y += 40;
        }

        if (!string.Equals(_rulePlotDraft, plot.PlotId, StringComparison.Ordinal))
        {
            _rulePlotDraft = plot.PlotId;
            _ruleId = "owner-rule-001";
            _subjectType = "item";
            _matchValue = string.Empty;
            _effect = "deny";
            _ruleMessage = "This item is not permitted inside this plot.";
            _ruleEnabled = true;
        }

        float leftWidth = Math.Min(360f, width * 0.49f);
        float rightX = x + leftWidth + 18f;
        float rightWidth = width - leftWidth - 18f;
        float leftY = y;
        float rightY = y;

        Label(x, leftY, "ADD / UPDATE RULE", Accent, 13);
        leftY += 22;
        DrawField("gate-rule-id", "Rule ID", ref _ruleId, x, leftY, leftWidth - 8, 64);
        leftY += 48;
        DrawField("gate-match", "Exact match value", ref _matchValue, x, leftY, leftWidth - 8, 200);
        leftY += 48;
        DrawField("gate-message", "Denial message", ref _ruleMessage, x, leftY, leftWidth - 8, 200);
        leftY += 48;

        float halfButton = (leftWidth - 14f) * 0.5f;
        if (Button(new Rectangle(x, leftY, halfButton, 30), "SUBJECT: " + _subjectType, true))
        {
            int index = Array.IndexOf(SubjectTypes, _subjectType);
            _subjectType = SubjectTypes[(index + 1 + SubjectTypes.Length) % SubjectTypes.Length];
        }
        if (Button(new Rectangle(x + halfButton + 8f, leftY, halfButton, 30), "EFFECT: " + _effect.ToUpperInvariant(), true))
            _effect = string.Equals(_effect, "deny", StringComparison.OrdinalIgnoreCase) ? "allow" : "deny";
        leftY += 38;

        if (Button(new Rectangle(x, leftY, 110, 28), _ruleEnabled ? "RULE ON" : "RULE OFF", true))
            _ruleEnabled = !_ruleEnabled;
        if (Button(new Rectangle(x + 118, leftY, leftWidth - 126, 28), "SAVE GATE RULE", true))
        {
            if (string.IsNullOrWhiteSpace(_ruleId) || string.IsNullOrWhiteSpace(_matchValue))
                _status = "ERROR: Rule ID and exact match value are required.";
            else
                SetStatus(global::Game3D.RiftWorldCommandBus.Dispatch(
                    new global::Game3D.WorldPlotGateUpsertRuleCommand(
                        plot.PlotId, _ruleId.Trim(), _subjectType, _matchValue.Trim(),
                        _effect, _ruleMessage.Trim(), _ruleEnabled)),
                    "Gate rule save requested; waiting for subscribed table update.");
        }
        leftY += 38;
        Label(x, leftY, "Use allow / deny. The server remains the final authority.", Muted, 10);

        Label(rightX, rightY, "EXISTING RULES", Accent, 13);
        rightY += 24;
        var rules = connection.Db.WorldPlotGateRule.Iter()
            .Where(rule => string.Equals(rule.PlotId, plot.PlotId, StringComparison.Ordinal))
            .OrderBy(rule => rule.RuleId, StringComparer.Ordinal)
            .Take(8)
            .ToList();
        if (rules.Count == 0)
        {
            Label(rightX, rightY, "No rules saved yet.", Muted, 12);
            rightY += 22;
        }
        foreach (var rule in rules)
        {
            float deleteWidth = 68f;
            float rowWidth = Math.Max(100f, rightWidth - deleteWidth - 8f);
            string line = $"{rule.RuleId} | {rule.Effect.ToUpperInvariant()} | {rule.SubjectType}={rule.MatchValue}";
            if (Button(new Rectangle(rightX, rightY, rowWidth, 28), Clip(line, 48), true))
            {
                _ruleId = rule.RuleId;
                _subjectType = rule.SubjectType;
                _matchValue = rule.MatchValue;
                _effect = rule.Effect;
                _ruleMessage = rule.Message;
                _ruleEnabled = rule.Enabled;
            }
            if (Button(new Rectangle(rightX + rowWidth + 8f, rightY, deleteWidth, 28), "DELETE", true))
                SetStatus(global::Game3D.RiftWorldCommandBus.Dispatch(
                    new global::Game3D.WorldPlotGateDeleteRuleCommand(plot.PlotId, rule.RuleId)),
                    "Gate rule deletion requested.");
            rightY += 33;
        }
    }

    private static void DrawBuild(NetClient net, WorldPlotParcel plot, float x, float y, float width)
    {
        var connection = net.Conn!;
        Label(x, y, "PLOT BUILD EDITOR", Accent, 15); y += 28;
        Label(x, y, "Place and remove saved plot objects. The server enforces parcel bounds, object limits and revisions.", Muted, 12); y += 28;
        DrawField("build-object-id", "Object ID", ref _objectId, x, y, 260, 96); y += 48;
        DrawField("build-prefab", "Prefab / primitive", ref _prefabId, x + 285, y - 48, 260, 96);
        DrawField("build-x", "Position X", ref _objectX, x, y, 150, 24);
        DrawField("build-y", "Position Y", ref _objectY, x + 175, y, 150, 24);
        DrawField("build-z", "Position Z", ref _objectZ, x + 350, y, 150, 24);
        y += 50;

        if (Button(new Rectangle(x, y, 260, 34), "PLACE / UPDATE OBJECT", true))
        {
            if (string.IsNullOrWhiteSpace(_objectId) || string.IsNullOrWhiteSpace(_prefabId) ||
                !TryFloat(_objectX, out float px) || !TryFloat(_objectY, out float py) || !TryFloat(_objectZ, out float pz))
            {
                _status = "ERROR: Enter a unique object ID, prefab and valid X/Y/Z coordinates.";
            }
            else
            {
                var existing = connection.Db.WorldPlotObject.Iter().FirstOrDefault(item =>
                    string.Equals(item.ObjectId, _objectId.Trim(), StringComparison.Ordinal) &&
                    string.Equals(item.PlotId, plot.PlotId, StringComparison.Ordinal));
                ulong expectedRevision = existing?.Revision ?? 0UL;
                var transform = new PlotTransform(px, py, pz, 0f, 0f, 0f, 1f, 1f, 1f);
                var command = new global::Game3D.WorldPlotOperationCommand(
                    new UpsertPlotObject(plot.PlotId, _objectId.Trim(), _prefabId.Trim(), transform, "{}", expectedRevision));
                SetStatus(global::Game3D.RiftWorldCommandBus.Dispatch(command),
                    "Build save requested; waiting for server replication.");
            }
        }
        y += 45;

        var objects = connection.Db.WorldPlotObject.Iter()
            .Where(item => string.Equals(item.PlotId, plot.PlotId, StringComparison.Ordinal))
            .OrderBy(item => item.ObjectId, StringComparer.Ordinal)
            .Take(5)
            .ToList();
        Label(x, y, $"SAVED OBJECTS  {objects.Count} shown  /  LIMIT {plot.MaxObjects}", Accent, 12); y += 22;
        foreach (var item in objects)
        {
            string caption = $"{item.ObjectId}  |  {item.PrefabId}  |  ({item.X:0.##}, {item.Y:0.##}, {item.Z:0.##})";
            if (Button(new Rectangle(x, y, Math.Min(width - 120, 530), 26), Clip(caption, 76), true))
            {
                _selectedObjectId = item.ObjectId;
                _objectId = item.ObjectId;
                _prefabId = item.PrefabId;
                _objectX = item.X.ToString(CultureInfo.InvariantCulture);
                _objectY = item.Y.ToString(CultureInfo.InvariantCulture);
                _objectZ = item.Z.ToString(CultureInfo.InvariantCulture);
            }
            if (Button(new Rectangle(x + Math.Min(width - 110, 540), y, 92, 26), "DELETE", true))
            {
                try
                {
                    var delete = new DeletePlotObject(plot.PlotId, item.ObjectId, checked((long)item.Revision));
                    SetStatus(global::Game3D.RiftWorldCommandBus.Dispatch(
                        new global::Game3D.WorldPlotOperationCommand(delete)),
                        "Object deletion requested; waiting for server replication.");
                }
                catch (Exception ex)
                {
                    _status = "ERROR: " + ex.GetBaseException().Message;
                }
            }
            y += 30;
        }
    }

    private static void DrawTeam(NetClient net, WorldPlotParcel plot, float x, float y, float width)
    {
        Label(x, y, "PLOT COLLABORATORS", Accent, 15); y += 30;
        Label(x, y, "Invite another SpacetimeDB identity to help build on this plot.", Muted, 12); y += 28;
        DrawField("team-identity", "Collaborator identity", ref _collaboratorIdentity, x, y, Math.Min(width - 20, 500), 128); y += 52;
        if (Button(new Rectangle(x, y, 190, 32), _collaboratorCanBuild ? "BUILD PERMISSION: ON" : "BUILD PERMISSION: OFF", true))
            _collaboratorCanBuild = !_collaboratorCanBuild;
        if (Button(new Rectangle(x + 205, y, 220, 32), "INVITE COLLABORATOR", true))
        {
            if (string.IsNullOrWhiteSpace(_collaboratorIdentity))
                _status = "ERROR: Enter the collaborator's SpacetimeDB identity.";
            else
            {
                var command = new global::Game3D.WorldPlotOperationCommand(
                    new InvitePlotCollaborator(plot.PlotId, _collaboratorIdentity.Trim(), _collaboratorCanBuild));
                SetStatus(global::Game3D.RiftWorldCommandBus.Dispatch(command),
                    "Collaborator invitation requested; server authorization is authoritative.");
            }
        }
        y += 52;
        Label(x, y, "Only the plot owner can invite collaborators. Build permission is checked again by the server for each save.", Muted, 12);
    }

    private static void DrawField(string id, string label, ref string value, float x, float y, float width, int maxLength)
    {
        Rl.DrawText(label, (int)x, (int)y, 11, Muted);
        var box = new Rectangle(x, y + 16, width, 27);
        bool focused = string.Equals(_focusedField, id, StringComparison.Ordinal);
        Rl.DrawRectangleRec(box, Surface);
        Rl.DrawRectangleLinesEx(box, focused ? 2f : 1f, focused ? Accent : new Color(75, 84, 101, 255));

        if (Rl.IsMouseButtonPressed(MouseButton.Left) && Rl.CheckCollisionPointRec(Rl.GetMousePosition(), box))
            _focusedField = id;

        if (focused)
        {
            int code;
            while ((code = Rl.GetCharPressed()) > 0)
            {
                if (code >= 32 && code <= 126 && value.Length < maxLength)
                    value += (char)code;
            }
            if (Rl.IsKeyPressed(KeyboardKey.Backspace) && value.Length > 0)
                value = value[..^1];
            if (Rl.IsKeyPressed(KeyboardKey.Enter))
                _focusedField = string.Empty;
        }

        string shown = value.Length > 42 ? value.Substring(value.Length - 42) : value;
        Rl.DrawText(shown + (focused && (int)(Rl.GetTime() * 2) % 2 == 0 ? "_" : ""),
            (int)box.X + 7, (int)box.Y + 7, 12, Text);
    }

    private static bool Button(Rectangle rectangle, string caption, bool enabled, bool active = false)
    {
        bool hover = enabled && Rl.CheckCollisionPointRec(Rl.GetMousePosition(), rectangle);
        Color fill = !enabled ? new Color(24, 29, 39, 255)
            : active ? new Color(87, 66, 35, 255)
            : hover ? SurfaceAlt : Surface;
        Rl.DrawRectangleRec(rectangle, fill);
        Rl.DrawRectangleLinesEx(rectangle, 1f, enabled ? (hover ? Accent : new Color(90, 100, 119, 255)) : new Color(55, 61, 73, 255));
        int font = 12;
        string text = Clip(caption, Math.Max(10, (int)(rectangle.Width / 7f)));
        int textWidth = Rl.MeasureText(text, font);
        Rl.DrawText(text, (int)(rectangle.X + Math.Max(5, (rectangle.Width - textWidth) * 0.5f)),
            (int)(rectangle.Y + (rectangle.Height - font) * 0.5f), font, enabled ? Text : Muted);
        return enabled && hover && Rl.IsMouseButtonPressed(MouseButton.Left);
    }

    private static void Label(float x, float y, string value, Color color, int fontSize) =>
        Rl.DrawText(Clip(value, 112), (int)x, (int)y, fontSize, color);

    private static string Clip(string value, int max) =>
        value.Length <= max ? value : value.Substring(0, Math.Max(0, max - 3)) + "...";

    private static bool TryFloat(string value, out float result) =>
        float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result) && float.IsFinite(result);

    private static void SetStatus(global::Game3D.RiftWorldCommandResult result, string acceptedMessage) =>
        _status = result.Accepted ? acceptedMessage : "ERROR: " + result.Message;
}
