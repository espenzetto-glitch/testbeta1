#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using RiftWorld.Net;
using SharpEngine.Graphics3D.Editor;
using SpacetimeDB;
using SpacetimeDB.Types;

namespace Game3D;

/// <summary>
/// Additive owner-facing access editor. The existing Gate Monitor remains
/// responsible for its inventory/object rules; this panel adds plot access,
/// member roles and time-limited invitations to that same gate workspace.
/// </summary>
public static class WorldPlotGatePermissionAdmin
{
    private static string _draftPlotId = string.Empty;
    private static bool _enabled = true;
    private static string _accessMode = "public";
    private static string _minimumLevel = "1";
    private static bool _allowVisitorBuild;
    private static bool _allowVisitorUse;
    private static bool _allowVisitorStorage;
    private static string _memberIdentity = string.Empty;
    private static string _memberRole = "visitor";
    private static string _inviteIdentity = string.Empty;
    private static string _inviteRole = "visitor";
    private static string _inviteMinutes = "1440";
    private static string _revokeInvitationId = string.Empty;
    private static string _status = "Plot permissions are ready.";

    public static void DrawPanel(PanelBuilder ui, WorldPlotParcel plot, DbConnection connection)
    {
        NetClient? player = NetClient.Current;
        bool isOwner = player is { Ready: true } && plot.Owned &&
            string.Equals(plot.Owner.ToString(), player.Identity, StringComparison.OrdinalIgnoreCase);
        bool isAdmin = RiftWorldAdminSession.CanAdmin;
        string currentIdentity = player?.Identity ?? string.Empty;
        long managerCheckNow = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 1000L;
        bool isManager = player is { Ready: true } &&
            (ReadRows(connection, "WorldPlotGateMember").Any(row =>
                string.Equals(ReadString(row, "PlotId"), plot.PlotId, StringComparison.Ordinal) &&
                string.Equals(ReadString(row, "MemberIdentity"), currentIdentity, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(ReadString(row, "Role"), "manager", StringComparison.OrdinalIgnoreCase)) ||
             ReadRows(connection, "WorldPlotGateInvitation").Any(row =>
                string.Equals(ReadString(row, "PlotId"), plot.PlotId, StringComparison.Ordinal) &&
                string.Equals(ReadString(row, "TargetIdentity"), currentIdentity, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(ReadString(row, "Role"), "manager", StringComparison.OrdinalIgnoreCase) &&
                !ReadBool(row, "Revoked") && ReadLong(row, "ExpiresUnixMicroseconds") > managerCheckNow));

        ui.Separator();
        ui.Heading("WORLD PLOT ACCESS & ROLES  /  " + plot.PlotId);
        if (!isOwner && !isManager && !isAdmin)
        {
            ui.Dim("Only the plot owner, an assigned plot manager or a RiftWorld administrator can edit access policy, members or invitations.");
            return;
        }

        LoadDraftIfNeeded(connection, plot.PlotId);

        ui.Dim("The owner and assigned plot managers control who enters this WorldStreamer plot and which visitor actions are permitted.");
        ui.Toggle("Access policy enabled", ref _enabled);
        ui.Text("Access mode (public / members / invite-only / private)", ref _accessMode);
        ui.Text("Minimum player level (1-1000)", ref _minimumLevel);
        ui.Toggle("Allow visitors to build", ref _allowVisitorBuild);
        ui.Toggle("Allow visitors to use crafting / service stations", ref _allowVisitorUse);
        ui.Toggle("Allow visitors to open storage", ref _allowVisitorStorage);

        if (ui.Button("SAVE PLOT ACCESS POLICY"))
        {
            if (!uint.TryParse(_minimumLevel, NumberStyles.None, CultureInfo.InvariantCulture, out uint level) || level < 1 || level > 1000)
            {
                _status = "Minimum level must be a whole number from 1 to 1000.";
            }
            else
            {
                SetStatus(RiftWorldCommandBus.Dispatch(new WorldPlotGateSavePolicyCommand(
                    plot.PlotId, _enabled, _accessMode.Trim().ToLowerInvariant(), level,
                    _allowVisitorBuild, _allowVisitorUse, _allowVisitorStorage)));
            }
        }

        ui.Separator();
        ui.Heading("MEMBER ACCESS");
        ui.Dim("Paste the player's SpacetimeDB identity. Roles: visitor, builder or manager.");
        ui.Text("Player identity", ref _memberIdentity);
        ui.Text("Role", ref _memberRole);
        if (ui.Button("ADD / UPDATE PLOT MEMBER"))
        {
            SetStatus(RiftWorldCommandBus.Dispatch(new WorldPlotGateSetMemberCommand(
                plot.PlotId, _memberIdentity.Trim(), _memberRole.Trim().ToLowerInvariant())));
        }
        if (ui.Button("REMOVE PLOT MEMBER"))
            SetStatus(RiftWorldCommandBus.Dispatch(new WorldPlotGateRemoveMemberCommand(plot.PlotId, _memberIdentity.Trim())));

        List<object> members = ReadRows(connection, "WorldPlotGateMember")
            .Where(row => ReadString(row, "PlotId") == plot.PlotId)
            .OrderBy(row => ReadString(row, "MemberIdentity"), StringComparer.Ordinal)
            .ToList();
        ui.Label("MEMBERS  " + members.Count);
        foreach (object member in members.Take(20))
            ui.Dim(ReadString(member, "MemberIdentity") + "  /  " + ReadString(member, "Role"));
        if (members.Count > 20) ui.Dim("Showing 20 of " + members.Count + " members.");

        ui.Separator();
        ui.Heading("TIME-LIMITED INVITATIONS");
        ui.Text("Invite player identity", ref _inviteIdentity);
        ui.Text("Invitation role (visitor / builder / manager)", ref _inviteRole);
        ui.Text("Duration in minutes (1-10080)", ref _inviteMinutes);
        if (ui.Button("CREATE INVITATION"))
        {
            if (!uint.TryParse(_inviteMinutes, NumberStyles.None, CultureInfo.InvariantCulture, out uint duration) || duration < 1 || duration > 10080)
                _status = "Invitation duration must be 1 minute to 7 days.";
            else
            {
                string invitationId = Guid.NewGuid().ToString("N");
                SetStatus(RiftWorldCommandBus.Dispatch(new WorldPlotGateCreateInvitationCommand(
                    plot.PlotId, invitationId, _inviteIdentity.Trim(), duration,
                    _inviteRole.Trim().ToLowerInvariant())));
                _revokeInvitationId = invitationId;
            }
        }
        ui.Text("Invitation ID to revoke", ref _revokeInvitationId);
        if (ui.Button("REVOKE INVITATION"))
            SetStatus(RiftWorldCommandBus.Dispatch(new WorldPlotGateRevokeInvitationCommand(plot.PlotId, _revokeInvitationId.Trim())));

        List<object> invitations = ReadRows(connection, "WorldPlotGateInvitation")
            .Where(row => ReadString(row, "PlotId") == plot.PlotId)
            .OrderByDescending(row => ReadLong(row, "ExpiresUnixMicroseconds"))
            .ToList();
        ui.Label("INVITATIONS  " + invitations.Count);
        long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 1000L;
        foreach (object invitation in invitations.Take(20))
        {
            bool revoked = ReadBool(invitation, "Revoked");
            bool expired = ReadLong(invitation, "ExpiresUnixMicroseconds") <= now;
            string state = revoked ? "REVOKED" : expired ? "EXPIRED" : "ACTIVE";
            ui.Dim(ReadString(invitation, "TargetIdentity") + "  /  " + ReadString(invitation, "Role") + "  /  " + state + "  /  " + ReadString(invitation, "InvitationId"));
        }

        ui.Separator();
        List<object> audit = ReadRows(connection, "WorldPlotGateAudit")
            .Where(row => ReadString(row, "PlotId") == plot.PlotId)
            .OrderByDescending(row => ReadLong(row, "CreatedUnixMicroseconds"))
            .Take(12).ToList();
        ui.Label("RECENT GATE DECISIONS  " + audit.Count);
        foreach (object item in audit)
            ui.Dim(ReadString(item, "Action") + "  /  " + (ReadBool(item, "Allowed") ? "ALLOWED" : "DENIED") + "  /  " + ReadString(item, "ActorIdentity") + "  /  " + ReadString(item, "Message"));

        // RIFTWORLD_PLOT_PRESENCE_OWNER_PANEL_V1
        ui.Separator();
        ui.Heading("PLAYERS CURRENTLY INSIDE  /  " + plot.PlotId);
        long presenceNow = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 1000L;
        List<object> occupants = ReadRows(connection, "WorldPlotGateOccupant")
            .Where(row => ReadString(row, "PlotId") == plot.PlotId &&
                          presenceNow - ReadLong(row, "LastSeenUnixMicroseconds") <= 12L * 1000L * 1000L)
            .OrderBy(row => ReadString(row, "DisplayName"), StringComparer.OrdinalIgnoreCase)
            .ToList();
        List<object> blocked = ReadRows(connection, "WorldPlotGateBlock")
            .Where(row => ReadString(row, "PlotId") == plot.PlotId)
            .ToList();

        ui.Label("LIVE OCCUPANTS  " + occupants.Count);
        if (occupants.Count == 0)
            ui.Dim("No players are currently reported inside this plot. Presence updates every few seconds.");

        foreach (object occupant in occupants.Take(30))
        {
            string occupantIdentity = ReadString(occupant, "PlayerIdentity");
            string occupantName = ReadString(occupant, "DisplayName", "Player");
            bool isBlocked = blocked.Any(row => string.Equals(
                ReadString(row, "PlayerIdentity"), occupantIdentity, StringComparison.OrdinalIgnoreCase));
            string position = "XYZ " + ReadString(occupant, "X", "0") + ", " +
                ReadString(occupant, "Y", "0") + ", " + ReadString(occupant, "Z", "0");
            ui.Label(occupantName + "  |  " +
                (occupantIdentity.Length <= 14 ? occupantIdentity : occupantIdentity.Substring(0, 7) + "..." + occupantIdentity.Substring(occupantIdentity.Length - 4)) +
                "  |  " + position + (isBlocked ? "  |  BLOCKED" : ""));
            bool isPlotOwnerIdentity = string.Equals(plot.Owner.ToString(), occupantIdentity, StringComparison.OrdinalIgnoreCase);
            if (isPlotOwnerIdentity)
            {
                ui.Dim("This player is the plot owner and cannot be blocked from their own plot.");
            }
            else if (isBlocked)
            {
                if (ui.Button("UNBLOCK " + occupantName))
                    SetStatus(RiftWorldCommandBus.Dispatch(new WorldPlotGateUnblockPlayerCommand(plot.PlotId, occupantIdentity)));
            }
            else
            {
                if (ui.Button("BLOCK FUTURE ENTRY  /  " + occupantName))
                    SetStatus(RiftWorldCommandBus.Dispatch(new WorldPlotGateBlockPlayerCommand(
                        plot.PlotId, occupantIdentity, "Blocked by the plot owner or manager.")));
            }
        }
        if (occupants.Count > 30) ui.Dim("Showing 30 of " + occupants.Count + " current occupants.");

        List<object> plotBlocks = blocked
            .OrderBy(row => ReadString(row, "PlayerIdentity"), StringComparer.OrdinalIgnoreCase)
            .ToList();
        ui.Label("BLOCKED PLAYERS  " + plotBlocks.Count);
        foreach (object block in plotBlocks.Take(20))
        {
            string blockedIdentity = ReadString(block, "PlayerIdentity");
            ui.Dim(blockedIdentity + "  /  " + ReadString(block, "Reason"));
            if (ui.Button("UNBLOCK IDENTITY  " +
                (blockedIdentity.Length <= 14 ? blockedIdentity : blockedIdentity.Substring(0, 7) + "..." + blockedIdentity.Substring(blockedIdentity.Length - 4))) )
                SetStatus(RiftWorldCommandBus.Dispatch(new WorldPlotGateUnblockPlayerCommand(plot.PlotId, blockedIdentity)));
        }
        ui.Dim("Blocking prevents future admission. It does not teleport or instantly eject a player already inside.");
        ui.Dim("WorldStream position is replicated by the existing player movement flow; precise anti-cheat enforcement depends on the server's movement validation.");        ui.Dim(_status);
        ui.Dim("Friends-only and guild-only modes need a social/guild membership source. This release supports public, members, invite-only and private modes.");
        ui.Dim("Visitor action toggles are policy values. Existing server-side build/use/storage reducers must call RequireWorldPlotGatePermission(ctx, plotId, action) before changing state.");
    }

    private static void LoadDraftIfNeeded(DbConnection connection, string plotId)
    {
        if (string.Equals(_draftPlotId, plotId, StringComparison.Ordinal)) return;
        _draftPlotId = plotId;
        _enabled = true;
        _accessMode = "public";
        _minimumLevel = "1";
        _allowVisitorBuild = false;
        _allowVisitorUse = false;
        _allowVisitorStorage = false;

        object? row = ReadRows(connection, "WorldPlotGatePolicy")
            .FirstOrDefault(item => ReadString(item, "PlotId") == plotId);
        if (row is null) return;
        _enabled = ReadBool(row, "Enabled", true);
        _accessMode = ReadString(row, "AccessMode", "public");
        _minimumLevel = ReadUInt(row, "MinimumPlayerLevel", 1).ToString(CultureInfo.InvariantCulture);
        _allowVisitorBuild = ReadBool(row, "AllowVisitorsToBuild");
        _allowVisitorUse = ReadBool(row, "AllowVisitorsToUseStations");
        _allowVisitorStorage = ReadBool(row, "AllowVisitorsToOpenStorage");
    }

    private static void SetStatus(RiftWorldCommandResult result) =>
        _status = result.Accepted
            ? result.Message + " (queued; wait for the subscribed database update)"
            : "ACCESS ERROR: " + result.Message;

    private static List<object> ReadRows(DbConnection connection, string tableName)
    {
        try
        {
            Type dbType = connection.Db.GetType();
            object? table = dbType.GetProperty(tableName, BindingFlags.Instance | BindingFlags.Public)?.GetValue(connection.Db)
                ?? dbType.GetField(tableName, BindingFlags.Instance | BindingFlags.Public)?.GetValue(connection.Db);
            if (table is null) return new List<object>();
            MethodInfo? iter = table.GetType().GetMethod("Iter", BindingFlags.Instance | BindingFlags.Public,
                binder: null, types: Type.EmptyTypes, modifiers: null);
            if (iter?.Invoke(table, null) is not IEnumerable rows) return new List<object>();
            var result = new List<object>();
            foreach (object? item in rows)
                if (item is not null) result.Add(item);
            return result;
        }
        catch (Exception ex)
        {
            _status = "Could not read " + tableName + ": " + ex.GetBaseException().Message;
            return new List<object>();
        }
    }

    private static object? GetMember(object row, string name)
    {
        Type type = row.GetType();
        return type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public)?.GetValue(row)
            ?? type.GetField(name, BindingFlags.Instance | BindingFlags.Public)?.GetValue(row);
    }

    private static string ReadString(object row, string name, string fallback = "") =>
        Convert.ToString(GetMember(row, name), CultureInfo.InvariantCulture) ?? fallback;
    private static bool ReadBool(object row, string name, bool fallback = false)
    {
        object? value = GetMember(row, name);
        return value is null ? fallback : Convert.ToBoolean(value, CultureInfo.InvariantCulture);
    }
    private static uint ReadUInt(object row, string name, uint fallback = 0)
    {
        object? value = GetMember(row, name);
        try { return value is null ? fallback : Convert.ToUInt32(value, CultureInfo.InvariantCulture); }
        catch { return fallback; }
    }
    private static long ReadLong(object row, string name, long fallback = 0)
    {
        object? value = GetMember(row, name);
        try { return value is null ? fallback : Convert.ToInt64(value, CultureInfo.InvariantCulture); }
        catch { return fallback; }
    }
}
