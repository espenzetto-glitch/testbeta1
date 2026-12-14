// RIFTWORLD_WORLD_PLOT_GATE_PERMISSION_ENGINE_V1
#nullable enable
using System;
using System.Globalization;
using System.Linq;
using System.Reflection;
using SpacetimeDB;

// ADDITIVE EXTENSION for the existing RiftWorld SpacetimeDB module.
// This file reuses Module.WorldPlotParcel, Module.WorldPlotAdmin and
// Module.PlayerCharacter. It does not create another plot database or wallet.
//
// Access is evaluated here on the server. A committed admission reducer is NOT
// itself an approval: clients must read WorldPlotGateAdmissionResult.Approved.

public sealed record WorldPlotGateSavePolicyServerCommand(
    string PlotId, bool Enabled, string AccessMode, uint MinimumPlayerLevel,
    bool AllowVisitorsToBuild, bool AllowVisitorsToUseStations, bool AllowVisitorsToOpenStorage);
public sealed record WorldPlotGateSetMemberServerCommand(string PlotId, string MemberIdentity, string Role);
public sealed record WorldPlotGateRemoveMemberServerCommand(string PlotId, string MemberIdentity);
public sealed record WorldPlotGateCreateInvitationServerCommand(
    string PlotId, string InvitationId, string TargetIdentity, uint DurationMinutes, string Role);
public sealed record WorldPlotGateRevokeInvitationServerCommand(string PlotId, string InvitationId);

public union WorldPlotGatePermissionServerCommand(
    WorldPlotGateSavePolicyServerCommand,
    WorldPlotGateSetMemberServerCommand,
    WorldPlotGateRemoveMemberServerCommand,
    WorldPlotGateCreateInvitationServerCommand,
    WorldPlotGateRevokeInvitationServerCommand);

public static partial class Module
{
    [SpacetimeDB.Table(Accessor = "WorldPlotGatePolicy", Public = true)]
    public partial struct WorldPlotGatePolicy
    {
        [SpacetimeDB.PrimaryKey] public string PlotId;
        public bool Enabled;
        // public | members | invite-only | private
        public string AccessMode;
        public uint MinimumPlayerLevel;
        public bool AllowVisitorsToBuild;
        public bool AllowVisitorsToUseStations;
        public bool AllowVisitorsToOpenStorage;
        public long UpdatedUnixMicroseconds;
        public string UpdatedBy;
    }

    [SpacetimeDB.Table(Accessor = "WorldPlotGateMember", Public = true)]
    public partial struct WorldPlotGateMember
    {
        [SpacetimeDB.PrimaryKey] public string MemberId;
        public string PlotId;
        public string MemberIdentity;
        // visitor | builder | manager
        public string Role;
        public string GrantedBy;
        public long UpdatedUnixMicroseconds;
    }

    [SpacetimeDB.Table(Accessor = "WorldPlotGateInvitation", Public = true)]
    public partial struct WorldPlotGateInvitation
    {
        [SpacetimeDB.PrimaryKey] public string InvitationId;
        public string PlotId;
        public string TargetIdentity;
        // visitor | builder | manager
        public string Role;
        public string InvitedBy;
        public long CreatedUnixMicroseconds;
        public long ExpiresUnixMicroseconds;
        public bool Revoked;
    }

    [SpacetimeDB.Table(Accessor = "WorldPlotGateAdmissionResult", Public = true)]
    public partial struct WorldPlotGateAdmissionResult
    {
        [SpacetimeDB.PrimaryKey] public string RequestId;
        public string PlotId;
        public bool Approved;
        public string Message;
        public long ExpiresUnixMicroseconds;
    }

    [SpacetimeDB.Table(Accessor = "WorldPlotGateAudit", Public = true)]
    public partial struct WorldPlotGateAudit
    {
        [SpacetimeDB.PrimaryKey, SpacetimeDB.AutoInc] public ulong Id;
        public string PlotId;
        public string ActorIdentity;
        public string Action;
        public bool Allowed;
        public string Message;
        public long CreatedUnixMicroseconds;
    }

    private static long WorldPlotGateNowMicroseconds(ReducerContext ctx) =>
        Convert.ToInt64(ctx.Timestamp.MicrosecondsSinceUnixEpoch, CultureInfo.InvariantCulture);

    private static string WorldPlotGateMemberKey(string plotId, string identity) =>
        plotId.Length.ToString(CultureInfo.InvariantCulture) + ":" + plotId + identity;

    private static void WorldPlotGateValidatePlotId(string plotId)
    {
        if (string.IsNullOrWhiteSpace(plotId) || plotId.Length > 64)
            throw new Exception("A valid plot ID (1-64 characters) is required.");
    }

    private static void WorldPlotGateValidateIdentity(string identity)
    {
        if (string.IsNullOrWhiteSpace(identity) || identity.Length < 3 || identity.Length > 128 ||
            identity.Any(char.IsWhiteSpace))
            throw new Exception("Paste a valid SpacetimeDB player identity.");
    }

    private static bool WorldPlotGateIsAdmin(ReducerContext ctx) =>
        ctx.Db.WorldPlotAdmin.Iter().Any(row => row.Identity == ctx.Sender);

    private static WorldPlotParcel WorldPlotGateFindPlot(ReducerContext ctx, string plotId)
    {
        WorldPlotGateValidatePlotId(plotId);
        var plot = ctx.Db.WorldPlotParcel.Iter().FirstOrDefault(row => row.PlotId == plotId);
        if (string.IsNullOrWhiteSpace(plot.PlotId))
            throw new Exception("World plot was not found: " + plotId);
        return plot;
    }

    private static WorldPlotGatePolicy? WorldPlotGateFindPolicy(ReducerContext ctx, string plotId)
    {
        foreach (var row in ctx.Db.WorldPlotGatePolicy.Iter())
            if (row.PlotId == plotId) return row;
        return null;
    }

    private static WorldPlotGateMember? WorldPlotGateFindMember(ReducerContext ctx, string plotId, string identity)
    {
        string id = WorldPlotGateMemberKey(plotId, identity);
        foreach (var row in ctx.Db.WorldPlotGateMember.Iter())
            if (row.MemberId == id) return row;
        return null;
    }

    private static WorldPlotGateInvitation? WorldPlotGateFindInvitation(
        ReducerContext ctx, string plotId, string identity, long now)
    {
        var invitation = ctx.Db.WorldPlotGateInvitation.Iter().FirstOrDefault(row =>
            row.PlotId == plotId && row.TargetIdentity == identity && !row.Revoked &&
            row.ExpiresUnixMicroseconds > now);
        return string.IsNullOrWhiteSpace(invitation.InvitationId) ? null : invitation;
    }

    private static string WorldPlotGateNormalizeRole(string role)
    {
        string value = (role ?? string.Empty).Trim().ToLowerInvariant();
        // RIFTWORLD_LIVE_PLOT_VISITORS_BLOCK_ROLE_V1
        if (value is not ("visitor" or "builder" or "manager" or "blocked"))
            throw new Exception("Role must be visitor, builder, manager or blocked.");
        return value;
    }

    private static void WorldPlotGateRequireManager(ReducerContext ctx, string plotId)
    {
        var plot = WorldPlotGateFindPlot(ctx, plotId);
        string sender = ctx.Sender.ToString();
        bool owner = plot.Owned && plot.Owner == ctx.Sender;
        bool admin = WorldPlotGateIsAdmin(ctx);
        if (owner || admin) return;

        var member = WorldPlotGateFindMember(ctx, plotId, sender);
        // RIFTWORLD_LIVE_PLOT_VISITORS_BLOCK_MANAGER_GUARD_V1
        if (member is not null && string.Equals(member.Value.Role, "blocked", StringComparison.OrdinalIgnoreCase))
            throw new Exception("Your access to this plot has been blocked.");
        if (member is not null && string.Equals(member.Value.Role, "manager", StringComparison.OrdinalIgnoreCase))
            return;

        var invitation = WorldPlotGateFindInvitation(ctx, plotId, sender, WorldPlotGateNowMicroseconds(ctx));
        if (invitation is not null && string.Equals(invitation.Value.Role, "manager", StringComparison.OrdinalIgnoreCase))
            return;

        throw new Exception("Only the plot owner, a plot manager or a RiftWorld administrator can manage access.");
    }

    private static void DispatchWorldPlotGatePermissionCommand(
        ReducerContext ctx, WorldPlotGatePermissionServerCommand command)
    {
        switch (command)
        {
            case WorldPlotGateSavePolicyServerCommand c:
                WorldPlotGateSavePolicyCore(ctx, c);
                break;
            case WorldPlotGateSetMemberServerCommand c:
                WorldPlotGateSetMemberCore(ctx, c);
                break;
            case WorldPlotGateRemoveMemberServerCommand c:
                WorldPlotGateRemoveMemberCore(ctx, c);
                break;
            case WorldPlotGateCreateInvitationServerCommand c:
                WorldPlotGateCreateInvitationCore(ctx, c);
                break;
            case WorldPlotGateRevokeInvitationServerCommand c:
                WorldPlotGateRevokeInvitationCore(ctx, c);
                break;
            default:
                throw new Exception("Unsupported World Plot Gate Permission command.");
        }
    }

    private static void WorldPlotGateSavePolicyCore(ReducerContext ctx, WorldPlotGateSavePolicyServerCommand c)
    {
        WorldPlotGateRequireManager(ctx, c.PlotId);
        string mode = (c.AccessMode ?? string.Empty).Trim().ToLowerInvariant();
        if (mode is not ("public" or "members" or "invite-only" or "private"))
            throw new Exception("Access mode must be public, members, invite-only or private.");
        if (c.MinimumPlayerLevel > 1000)
            throw new Exception("Minimum player level must be between 1 and 1000.");

        var old = WorldPlotGateFindPolicy(ctx, c.PlotId);
        if (old is not null) ctx.Db.WorldPlotGatePolicy.Delete(old.Value);
        ctx.Db.WorldPlotGatePolicy.Insert(new WorldPlotGatePolicy
        {
            PlotId = c.PlotId,
            Enabled = c.Enabled,
            AccessMode = mode,
            MinimumPlayerLevel = Math.Max(1u, c.MinimumPlayerLevel),
            AllowVisitorsToBuild = c.AllowVisitorsToBuild,
            AllowVisitorsToUseStations = c.AllowVisitorsToUseStations,
            AllowVisitorsToOpenStorage = c.AllowVisitorsToOpenStorage,
            UpdatedUnixMicroseconds = WorldPlotGateNowMicroseconds(ctx),
            UpdatedBy = ctx.Sender.ToString()
        });
    }

    private static void WorldPlotGateSetMemberCore(ReducerContext ctx, WorldPlotGateSetMemberServerCommand c)
    {
        WorldPlotGateRequireManager(ctx, c.PlotId);
        WorldPlotGateValidateIdentity(c.MemberIdentity);
        string role = WorldPlotGateNormalizeRole(c.Role);
        if (role == "manager" && !WorldPlotGateIsAdmin(ctx))
        {
            var plot = WorldPlotGateFindPlot(ctx, c.PlotId);
            if (!plot.Owned || plot.Owner != ctx.Sender)
                throw new Exception("Only the plot owner or a RiftWorld administrator can grant manager access.");
        }

        string id = WorldPlotGateMemberKey(c.PlotId, c.MemberIdentity);
        var old = WorldPlotGateFindMember(ctx, c.PlotId, c.MemberIdentity);
        if (old is not null) ctx.Db.WorldPlotGateMember.Delete(old.Value);
        ctx.Db.WorldPlotGateMember.Insert(new WorldPlotGateMember
        {
            MemberId = id,
            PlotId = c.PlotId,
            MemberIdentity = c.MemberIdentity,
            Role = role,
            GrantedBy = ctx.Sender.ToString(),
            UpdatedUnixMicroseconds = WorldPlotGateNowMicroseconds(ctx)
        });
    }

    private static void WorldPlotGateRemoveMemberCore(ReducerContext ctx, WorldPlotGateRemoveMemberServerCommand c)
    {
        WorldPlotGateRequireManager(ctx, c.PlotId);
        WorldPlotGateValidateIdentity(c.MemberIdentity);
        var old = WorldPlotGateFindMember(ctx, c.PlotId, c.MemberIdentity);
        if (old is not null) ctx.Db.WorldPlotGateMember.Delete(old.Value);
    }

    private static void WorldPlotGateCreateInvitationCore(ReducerContext ctx, WorldPlotGateCreateInvitationServerCommand c)
    {
        WorldPlotGateRequireManager(ctx, c.PlotId);
        WorldPlotGateValidateIdentity(c.TargetIdentity);
        if (string.IsNullOrWhiteSpace(c.InvitationId) || c.InvitationId.Length > 64 ||
            c.InvitationId.Any(ch => !char.IsLetterOrDigit(ch) && ch != '-' && ch != '_'))
            throw new Exception("Invitation ID is invalid.");
        if (c.DurationMinutes < 1 || c.DurationMinutes > 10080)
            throw new Exception("Invitation duration must be between 1 minute and 7 days.");

        string role = WorldPlotGateNormalizeRole(c.Role);
        // RIFTWORLD_LIVE_PLOT_VISITORS_BLOCK_INVITATION_GUARD_V1
        if (role == "blocked")
            throw new Exception("Blocked is a membership state, not an invitation role.");
        if (role == "manager" && !WorldPlotGateIsAdmin(ctx))
        {
            var plot = WorldPlotGateFindPlot(ctx, c.PlotId);
            if (!plot.Owned || plot.Owner != ctx.Sender)
                throw new Exception("Only the plot owner or a RiftWorld administrator can invite a manager.");
        }

        long now = WorldPlotGateNowMicroseconds(ctx);
        long expires = checked(now + (long)c.DurationMinutes * 60L * 1_000_000L);
        var old = ctx.Db.WorldPlotGateInvitation.Iter().FirstOrDefault(row => row.InvitationId == c.InvitationId);
        if (!string.IsNullOrWhiteSpace(old.InvitationId))
        {
            if (!string.Equals(old.PlotId, c.PlotId, StringComparison.Ordinal))
                throw new Exception("This invitation ID is already assigned to another plot.");
            ctx.Db.WorldPlotGateInvitation.Delete(old);
        }
        ctx.Db.WorldPlotGateInvitation.Insert(new WorldPlotGateInvitation
        {
            InvitationId = c.InvitationId,
            PlotId = c.PlotId,
            TargetIdentity = c.TargetIdentity,
            Role = role,
            InvitedBy = ctx.Sender.ToString(),
            CreatedUnixMicroseconds = now,
            ExpiresUnixMicroseconds = expires,
            Revoked = false
        });
    }

    private static void WorldPlotGateRevokeInvitationCore(ReducerContext ctx, WorldPlotGateRevokeInvitationServerCommand c)
    {
        WorldPlotGateRequireManager(ctx, c.PlotId);
        var old = ctx.Db.WorldPlotGateInvitation.Iter().FirstOrDefault(row =>
            row.InvitationId == c.InvitationId && row.PlotId == c.PlotId);
        if (string.IsNullOrWhiteSpace(old.InvitationId)) return;
        ctx.Db.WorldPlotGateInvitation.Delete(old);
        old.Revoked = true;
        ctx.Db.WorldPlotGateInvitation.Insert(old);
    }

    private static bool WorldPlotGateTryReadPlayerLevel(object player, out uint level)
    {
        level = 1;
        string[] names = { "Level", "PlayerLevel", "CharacterLevel" };
        Type type = player.GetType();
        foreach (string name in names)
        {
            object? value = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public)?.GetValue(player)
                ?? type.GetField(name, BindingFlags.Instance | BindingFlags.Public)?.GetValue(player);
            if (value is null) continue;
            try
            {
                level = Convert.ToUInt32(value, CultureInfo.InvariantCulture);
                return true;
            }
            catch { return false; }
        }
        return false;
    }

    private static string WorldPlotGateGetRole(ReducerContext ctx, string plotId, string identity, long now)
    {
        var member = WorldPlotGateFindMember(ctx, plotId, identity);
        // RIFTWORLD_LIVE_PLOT_VISITORS_BLOCK_PRECEDENCE_V1
        if (member is not null && string.Equals(member.Value.Role, "blocked", StringComparison.OrdinalIgnoreCase))
            return "blocked";
        var invitation = WorldPlotGateFindInvitation(ctx, plotId, identity, now);

        // A time-limited manager grant must elevate an existing visitor/builder
        // membership until it expires. Otherwise keep the permanent member role.
        if (invitation is not null && string.Equals(invitation.Value.Role, "manager", StringComparison.OrdinalIgnoreCase))
            return "manager";
        if (member is not null && !string.IsNullOrWhiteSpace(member.Value.Role))
            return member.Value.Role.ToLowerInvariant();
        if (invitation is not null && !string.IsNullOrWhiteSpace(invitation.Value.Role))
            return invitation.Value.Role.ToLowerInvariant();
        return "visitor";
    }

    private static bool WorldPlotGateEvaluateAccess(
        ReducerContext ctx, string plotId, out string message, out string role)
    {
        message = string.Empty;
        role = "visitor";
        var plot = WorldPlotGateFindPlot(ctx, plotId);
        bool admin = WorldPlotGateIsAdmin(ctx);
        bool owner = plot.Owned && plot.Owner == ctx.Sender;
        if (admin || owner)
        {
            role = "manager";
            message = admin ? "RiftWorld administrator access approved." : "Plot owner access approved.";
            return true;
        }

        string identity = ctx.Sender.ToString();
        object? player = null;
        foreach (var row in ctx.Db.PlayerCharacter.Iter())
        {
            if (row.Identity == ctx.Sender) { player = row; break; }
        }
        if (player is null)
        {
            message = "A registered player character is required to enter this plot.";
            return false;
        }

        // RIFTWORLD_LIVE_PLOT_VISITORS_BLOCK_ADMISSION_V1
        long now = WorldPlotGateNowMicroseconds(ctx);
        role = WorldPlotGateGetRole(ctx, plotId, identity, now);
        if (string.Equals(role, "blocked", StringComparison.OrdinalIgnoreCase))
        {
            message = "The plot owner has blocked your access.";
            return false;
        }

        WorldPlotGatePolicy? policyValue = WorldPlotGateFindPolicy(ctx, plotId);
        if (policyValue is null || !policyValue.Value.Enabled)
        {
            message = "This plot has no active access restriction.";
            return true;
        }

        WorldPlotGatePolicy policy = policyValue.Value;

        if (policy.MinimumPlayerLevel > 1)
        {
            if (!WorldPlotGateTryReadPlayerLevel(player, out uint playerLevel))
            {
                message = "This plot requires level " + policy.MinimumPlayerLevel + ", but the server PlayerCharacter schema does not expose a readable Level field.";
                return false;
            }
            if (playerLevel < policy.MinimumPlayerLevel)
            {
                message = "Requires level " + policy.MinimumPlayerLevel + ". Your level is " + playerLevel + ".";
                return false;
            }
        }

        string mode = (policy.AccessMode ?? string.Empty).ToLowerInvariant();
        bool hasMember = WorldPlotGateFindMember(ctx, plotId, identity) is not null;
        bool hasInvite = WorldPlotGateFindInvitation(ctx, plotId, identity, now) is not null;
        bool allowed = mode switch
        {
            "public" => true,
            "members" => hasMember || role == "manager",
            "invite-only" => hasMember || hasInvite,
            "private" => role == "manager",
            _ => false
        };

        message = allowed
            ? "Plot access approved by the " + mode + " policy."
            : mode switch
            {
                "members" => "This plot is restricted to its approved members.",
                "invite-only" => "This plot requires an active invitation from its owner or manager.",
                "private" => "This plot is private. Only the owner, managers and administrators may enter.",
                _ => "The plot has an invalid access mode. Entry is blocked."
            };
        return allowed;
    }

    /// <summary>
    /// Enforcement helper for existing server-side plot reducers.
    /// Call this inside the reducer that performs the write/action; a client-side
    /// preview or a separate permission-check request is not a security boundary.
    /// Supported actions: enter, build, use, storage, manage.
    /// </summary>
    public static void RequireWorldPlotGatePermission(ReducerContext ctx, string plotId, string action)
    {
        string normalizedAction = (action ?? string.Empty).Trim().ToLowerInvariant();
        if (normalizedAction is not ("enter" or "build" or "use" or "storage" or "manage"))
            throw new Exception("Unknown plot permission action: " + action);

        // Validate the plot even when no policy is enabled; never let a missing
        // policy row turn a non-existent plot into an authorized operation.
        WorldPlotGateFindPlot(ctx, plotId);
        // RIFTWORLD_LIVE_PLOT_VISITORS_BLOCK_PERMISSION_GUARD_V1
        var membership = WorldPlotGateFindMember(ctx, plotId, ctx.Sender.ToString());
        if (membership is not null && string.Equals(membership.Value.Role, "blocked", StringComparison.OrdinalIgnoreCase))
            throw new Exception("The plot owner has blocked your access.");

        // No saved policy means legacy plot behaviour remains unchanged.
        var policy = WorldPlotGateFindPolicy(ctx, plotId);
        if (policy is null || !policy.Value.Enabled) return;

        if (!WorldPlotGateEvaluateAccess(ctx, plotId, out string accessMessage, out string role))
            throw new Exception(accessMessage);

        if (role == "manager" || normalizedAction == "enter") return;
        bool visitor = role == "visitor";
        bool allowed = normalizedAction switch
        {
            "build" => role == "builder" || (visitor && policy.Value.AllowVisitorsToBuild),
            "use" => role == "builder" || (visitor && policy.Value.AllowVisitorsToUseStations),
            "storage" => visitor && policy.Value.AllowVisitorsToOpenStorage,
            "manage" => false,
            _ => false
        };
        if (!allowed)
            throw new Exception("Your plot role (" + role + ") does not permit the '" + action + "' action.");
    }

    private static void WorldPlotGatePruneAudit(ReducerContext ctx, string plotId, long now)
    {
        const long retentionMicroseconds = 30L * 24L * 60L * 60L * 1_000_000L;
        long cutoff = now - retentionMicroseconds;
        var expired = ctx.Db.WorldPlotGateAudit.Iter()
            .Where(row => row.PlotId == plotId && row.CreatedUnixMicroseconds < cutoff)
            .ToList();
        foreach (var row in expired) ctx.Db.WorldPlotGateAudit.Delete(row);

        var excess = ctx.Db.WorldPlotGateAudit.Iter()
            .Where(row => row.PlotId == plotId)
            .OrderByDescending(row => row.CreatedUnixMicroseconds)
            .Skip(199)
            .ToList();
        foreach (var row in excess) ctx.Db.WorldPlotGateAudit.Delete(row);
    }

    private static void WorldPlotGateWriteAudit(ReducerContext ctx, string plotId, string action, bool allowed, string message)
    {
        WorldPlotGatePruneAudit(ctx, plotId, WorldPlotGateNowMicroseconds(ctx));
        ctx.Db.WorldPlotGateAudit.Insert(new WorldPlotGateAudit
        {
            Id = 0,
            PlotId = plotId,
            ActorIdentity = ctx.Sender.ToString(),
            Action = action,
            Allowed = allowed,
            Message = message.Length > 256 ? message.Substring(0, 256) : message,
            CreatedUnixMicroseconds = WorldPlotGateNowMicroseconds(ctx)
        });
    }

    private static void WorldPlotGatePruneAdmissionResults(ReducerContext ctx, long now)
    {
        var expired = ctx.Db.WorldPlotGateAdmissionResult.Iter()
            .Where(row => row.ExpiresUnixMicroseconds <= now).ToList();
        foreach (var row in expired) ctx.Db.WorldPlotGateAdmissionResult.Delete(row);

        var excess = ctx.Db.WorldPlotGateAdmissionResult.Iter()
            .OrderByDescending(row => row.ExpiresUnixMicroseconds)
            .Skip(499)
            .ToList();
        foreach (var row in excess) ctx.Db.WorldPlotGateAdmissionResult.Delete(row);
    }

    [SpacetimeDB.Reducer]
    public static void OwnerSaveWorldPlotGatePolicy(
        ReducerContext ctx, string plotId, bool enabled, string accessMode, uint minimumPlayerLevel,
        bool allowVisitorsToBuild, bool allowVisitorsToUseStations, bool allowVisitorsToOpenStorage) =>
        DispatchWorldPlotGatePermissionCommand(ctx, new WorldPlotGateSavePolicyServerCommand(
            plotId, enabled, accessMode, minimumPlayerLevel,
            allowVisitorsToBuild, allowVisitorsToUseStations, allowVisitorsToOpenStorage));

    [SpacetimeDB.Reducer]
    public static void OwnerSetWorldPlotGateMember(ReducerContext ctx, string plotId, string memberIdentity, string role) =>
        DispatchWorldPlotGatePermissionCommand(ctx, new WorldPlotGateSetMemberServerCommand(plotId, memberIdentity, role));

    [SpacetimeDB.Reducer]
    public static void OwnerRemoveWorldPlotGateMember(ReducerContext ctx, string plotId, string memberIdentity) =>
        DispatchWorldPlotGatePermissionCommand(ctx, new WorldPlotGateRemoveMemberServerCommand(plotId, memberIdentity));

    [SpacetimeDB.Reducer]
    public static void OwnerCreateWorldPlotGateInvitation(
        ReducerContext ctx, string plotId, string invitationId, string targetIdentity, uint durationMinutes, string role) =>
        DispatchWorldPlotGatePermissionCommand(ctx, new WorldPlotGateCreateInvitationServerCommand(
            plotId, invitationId, targetIdentity, durationMinutes, role));

    [SpacetimeDB.Reducer]
    public static void OwnerRevokeWorldPlotGateInvitation(ReducerContext ctx, string plotId, string invitationId) =>
        DispatchWorldPlotGatePermissionCommand(ctx, new WorldPlotGateRevokeInvitationServerCommand(plotId, invitationId));

    /// <summary>
    /// V2 gate decision endpoint. It always writes an explicit allow/deny row;
    /// clients must not interpret reducer commit status as an admission decision.
    /// The Game3D bridge also runs the existing RequestWorldPlotGateEntry reducer
    /// so pre-existing Gate Monitor inventory/object rules remain in force.
    /// </summary>
    [SpacetimeDB.Reducer]
    public static void RequestWorldPlotGateAdmission(ReducerContext ctx, string plotId, string requestId)
    {
        WorldPlotGateValidatePlotId(plotId);
        WorldPlotGateFindPlot(ctx, plotId);
        if (string.IsNullOrWhiteSpace(requestId) || requestId.Length > 64 ||
            requestId.Any(ch => !char.IsLetterOrDigit(ch) && ch != '-' && ch != '_'))
            throw new Exception("Gate request ID is invalid.");

        long now = WorldPlotGateNowMicroseconds(ctx);
        WorldPlotGatePruneAdmissionResults(ctx, now);
        var duplicate = ctx.Db.WorldPlotGateAdmissionResult.Iter().FirstOrDefault(row => row.RequestId == requestId);
        if (!string.IsNullOrWhiteSpace(duplicate.RequestId))
            throw new Exception("This gate request ID has already been used.");

        bool approved;
        string message;
        string role;
        try         {             // RIFTWORLD_LIVE_STATE_GATE_ADMISSION_V1
                         approved = WorldPlotGateEvaluateAccess(ctx, plotId, out message, out role);             if (approved)             {                 RequireWorldPlotGatePermission(ctx, plotId, "enter");                 var gateMonitor = FindWorldPlotGateMonitor(ctx, plotId);                 if (gateMonitor is not null && gateMonitor.Value.Enabled)                 {                     foreach (var item in ctx.Db.InventoryItem.Iter().Where(i => i.Owner == ctx.Sender))                     {                         if (IsWorldPlotGateDenied(ctx, plotId, "item", item.Name, out string denialMessage))                             throw new Exception(denialMessage + " Entry denied because your inventory contains '" + item.Name + "'.");                         if (IsWorldPlotGateDenied(ctx, plotId, "rarity", item.Rarity, out denialMessage))                             throw new Exception(denialMessage + " Entry denied because your inventory contains rarity '" + item.Rarity + "'.");                     }                     RequireWorldPlotGatePolicy(ctx, plotId);                 }                 message = string.IsNullOrWhiteSpace(message) ? "Gate admission approved." : message;             }         }         catch (Exception ex) { approved = false; message = ex.GetBaseException().Message; }

        ctx.Db.WorldPlotGateAdmissionResult.Insert(new WorldPlotGateAdmissionResult
        {
            RequestId = requestId,
            PlotId = plotId,
            Approved = approved,
            Message = message,
            ExpiresUnixMicroseconds = checked(now + 120L * 1_000_000L)
        });
        WorldPlotGateWriteAudit(ctx, plotId, "enter", approved, message);
    }

    /// <summary>Server-side action check for UI feedback; actual write reducers must call RequireWorldPlotGatePermission.</summary>
    [SpacetimeDB.Reducer]
    public static void RequestWorldPlotGateActionPermission(ReducerContext ctx, string plotId, string requestId, string action)
    {
        WorldPlotGateValidatePlotId(plotId);
        WorldPlotGateFindPlot(ctx, plotId);
        if (string.IsNullOrWhiteSpace(requestId) || requestId.Length > 64)
            throw new Exception("Gate request ID is invalid.");
        bool allowed;
        string message;
        try
        {
            RequireWorldPlotGatePermission(ctx, plotId, action);
            allowed = true;
            message = "The server permits the '" + action + "' action.";
        }
        catch (Exception ex)
        {
            allowed = false;
            message = ex.GetBaseException().Message;
        }
        long now = WorldPlotGateNowMicroseconds(ctx);
        WorldPlotGatePruneAdmissionResults(ctx, now);
        var duplicate = ctx.Db.WorldPlotGateAdmissionResult.Iter().FirstOrDefault(row => row.RequestId == requestId);
        if (!string.IsNullOrWhiteSpace(duplicate.RequestId))
            throw new Exception("This gate request ID has already been used.");
        ctx.Db.WorldPlotGateAdmissionResult.Insert(new WorldPlotGateAdmissionResult
        {
            RequestId = requestId,
            PlotId = plotId,
            Approved = allowed,
            Message = message,
            ExpiresUnixMicroseconds = checked(now + 120L * 1_000_000L)
        });
        WorldPlotGateWriteAudit(ctx, plotId, action, allowed, message);
    }
}
