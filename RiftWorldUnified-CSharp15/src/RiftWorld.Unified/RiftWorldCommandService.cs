namespace RiftWorld.Unified;

/// <summary>
/// Authoritative plot business rules. Invoke from existing SpacetimeDB reducers
/// inside their current reducer transaction. The store adapter must map to the
/// existing tables; this service does not create replacement database tables.
/// </summary>
public sealed class RiftWorldCommandService(IRiftWorldStore store)
{
    private const int MaxIdentityLength = 128;
    private const int MaxRuleTextLength = 256;
    private const int MaxObjectNameLength = 128;
    private const PlotPermission KnownPermissions =
        PlotPermission.Enter | PlotPermission.Build | PlotPermission.Manage;

    private readonly IRiftWorldStore _store = store ?? throw new ArgumentNullException(nameof(store));

    public RiftWorldCommandResult Execute(RiftWorldCommand command)
    {
        return _store.ExecuteTransaction<RiftWorldCommandResult>(tx => command switch
        {
            PurchaseWorldPlotCommand value => Purchase(tx, value),
            RequestWorldPlotGateEntryCommand value => RequestGateEntry(tx, value),
            ConfigureWorldPlotGateCommand value => ConfigureGate(tx, value),
            UpsertWorldPlotGateRuleCommand value => UpsertGateRule(tx, value),
            DeleteWorldPlotGateRuleCommand value => DeleteGateRule(tx, value),
            InviteWorldPlotCollaboratorCommand value => InviteCollaborator(tx, value),
            SetWorldPlotCollaboratorPermissionCommand value => SetCollaboratorPermission(tx, value),
            RemoveWorldPlotCollaboratorCommand value => RemoveCollaborator(tx, value),
            PlaceWorldPlotObjectCommand value => PlaceObject(tx, value),
            MoveWorldPlotObjectCommand value => MoveObject(tx, value),
            DeleteWorldPlotObjectCommand value => DeleteObject(tx, value),
            null => new CommandRejected("invalid_command", "The command was empty."),
        });
    }

    private static RiftWorldCommandResult Purchase(
        IRiftWorldTransaction tx,
        PurchaseWorldPlotCommand command)
    {
        if (!TryBeginOperation(tx, command.OperationId, out var early))
            return early;

        if (!TryGetActor(tx, out var actor, out var actorError))
            return actorError;

        var plot = tx.FindPlot(command.PlotId);
        if (plot is null)
            return Reject("plot_not_found", "The plot does not exist.");
        if (plot.Owned || !string.IsNullOrWhiteSpace(plot.OwnerIdentity))
            return Reject("already_owned", "This plot already has an owner.");
        if (!plot.IsForSale)
            return Reject("not_for_sale", "This plot is not for sale.");
        if (plot.IsLocked)
            return Reject("plot_locked", "This plot is locked and cannot be purchased.");

        var player = tx.FindPlayer(actor);
        if (player is null)
            return Reject("player_not_found", "Your player record could not be found.");
        if (player.Gold < plot.PriceGold)
            return Reject("insufficient_gold", "You do not have enough gold to purchase this plot.");

        // Both writes occur inside the same SpacetimeDB reducer transaction.
        var remainingGold = player.Gold - plot.PriceGold;
        var updatedPlayer = player with { Gold = remainingGold };
        var updatedPlot = plot with
        {
            OwnerIdentity = actor,
            Owned = true,
            IsForSale = false,
            Revision = NextRevision(plot.Revision)
        };

        tx.SavePlayer(updatedPlayer);
        tx.SavePlot(updatedPlot);
        tx.MarkOperationProcessed(command.OperationId);
        return new PlotPurchased(updatedPlot, remainingGold);
    }

    private static RiftWorldCommandResult RequestGateEntry(
        IRiftWorldTransaction tx,
        RequestWorldPlotGateEntryCommand command)
    {
        if (!TryGetActor(tx, out var actor, out var actorError))
            return actorError;

        var plot = tx.FindPlot(command.PlotId);
        if (plot is null)
            return new GateAdmissionDecision(command.PlotId, false, "The plot does not exist.");

        // The verified owner and server administrators always bypass gate rules.
        if (tx.IsWorldAdmin || IsOwner(plot, actor))
            return new GateAdmissionDecision(plot.PlotId, true, "Owner or administrator access approved.");

        // Explicit collaborator access is checked before the gate's item rules.
        if (HasEnterPermission(tx.FindCollaborator(plot.PlotId, actor)?.Permissions ?? PlotPermission.None))
            return new GateAdmissionDecision(plot.PlotId, true, "Collaborator access approved.");

        var monitor = tx.FindGateMonitor(plot.PlotId);
        if (monitor?.Enabled != true)
        {
            return plot.IsLocked
                ? new GateAdmissionDecision(plot.PlotId, false, "This plot is locked.")
                : new GateAdmissionDecision(plot.PlotId, true, "The plot gate is disabled.");
        }

        var player = tx.FindPlayer(actor);
        var matches = tx.FindGateRules(plot.PlotId)
            .Where(rule => rule.Enabled && MatchesRule(rule, actor, player))
            .ToArray();

        // Deny rules take precedence so an allow rule cannot accidentally cancel
        // an explicit security restriction.
        var deny = matches.FirstOrDefault(rule => IsEffect(rule.Effect, "deny"));
        if (deny is not null)
        {
            var message = string.IsNullOrWhiteSpace(deny.Message)
                ? "The gate denied entry."
                : deny.Message;
            return new GateAdmissionDecision(plot.PlotId, false, message);
        }

        var allow = matches.FirstOrDefault(rule => IsEffect(rule.Effect, "allow"));
        if (allow is not null)
            return new GateAdmissionDecision(plot.PlotId, true, "A gate admission rule approved entry.");

        return plot.IsLocked
            ? new GateAdmissionDecision(plot.PlotId, false, "No gate rule grants access to this locked plot.")
            : new GateAdmissionDecision(plot.PlotId, true, "No gate rule denied entry.");
    }

    private static RiftWorldCommandResult ConfigureGate(
        IRiftWorldTransaction tx,
        ConfigureWorldPlotGateCommand command)
    {
        if (!TryBeginOperation(tx, command.OperationId, out var early))
            return early;
        if (!TryGetActor(tx, out var actor, out var actorError))
            return actorError;

        var plot = tx.FindPlot(command.PlotId);
        if (plot is null)
            return Reject("plot_not_found", "The plot does not exist.");
        if (!CanManage(tx, plot, actor))
            return Reject("not_authorized", "Only the owner, an authorized plot manager, or a server administrator can configure this gate.");

        var monitor = tx.FindGateMonitor(plot.PlotId);
        var updatedMonitor = new WorldPlotGateMonitorState(
            plot.PlotId,
            command.Enabled,
            NextRevision(monitor?.Revision ?? 0));
        var updatedPlot = plot with
        {
            IsLocked = command.LockPlot,
            Revision = NextRevision(plot.Revision)
        };

        tx.SaveGateMonitor(updatedMonitor);
        tx.SavePlot(updatedPlot);
        tx.MarkOperationProcessed(command.OperationId);
        return new PlotUpdated(plot.PlotId, "Gate settings updated.", updatedPlot.Revision);
    }

    private static RiftWorldCommandResult UpsertGateRule(
        IRiftWorldTransaction tx,
        UpsertWorldPlotGateRuleCommand command)
    {
        if (!TryBeginOperation(tx, command.OperationId, out var early))
            return early;
        if (!TryGetActor(tx, out var actor, out var actorError))
            return actorError;

        var plot = tx.FindPlot(command.PlotId);
        if (plot is null)
            return Reject("plot_not_found", "The plot does not exist.");
        if (!CanManage(tx, plot, actor))
            return Reject("not_authorized", "You do not have permission to manage this plot gate.");
        if (!IsValidText(command.RuleId, MaxIdentityLength) ||
            !IsValidText(command.SubjectType, 32) ||
            !IsValidText(command.MatchValue, MaxRuleTextLength))
            return Reject("invalid_rule", "The gate rule contains missing or oversized fields.");
        if (!IsEffect(command.Effect, "allow") && !IsEffect(command.Effect, "deny"))
            return Reject("invalid_effect", "Gate rule effect must be 'allow' or 'deny'.");
        if (command.Message is null || command.Message.Length > MaxRuleTextLength)
            return Reject("invalid_message", "The gate message is too long.");

        var subject = command.SubjectType.Trim().ToLowerInvariant();
        if (subject is not ("identity" or "item" or "class" or "level"))
            return Reject("invalid_subject", "Supported gate subjects are identity, item, class, and level.");

        var normalizedRuleId = command.RuleId.Trim();
        var current = tx.FindGateRule(plot.PlotId, normalizedRuleId);
        if (subject == "level" && !uint.TryParse(command.MatchValue, out _))
            return Reject("invalid_level", "A level gate rule requires a non-negative whole number.");

        var rule = new WorldPlotGateRuleState(
            plot.PlotId,
            normalizedRuleId,
            subject,
            command.MatchValue.Trim(),
            command.Effect.Trim().ToLowerInvariant(),
            command.Message.Trim(),
            command.Enabled,
            NextRevision(current?.Revision ?? 0));

        tx.SaveGateRule(rule);
        var monitor = tx.FindGateMonitor(plot.PlotId);
        if (monitor is not null)
            tx.SaveGateMonitor(monitor with { Revision = NextRevision(monitor.Revision) });
        tx.MarkOperationProcessed(command.OperationId);
        return new PlotUpdated(plot.PlotId, "Gate rule saved.", rule.Revision);
    }

    private static RiftWorldCommandResult DeleteGateRule(
        IRiftWorldTransaction tx,
        DeleteWorldPlotGateRuleCommand command)
    {
        if (!TryBeginOperation(tx, command.OperationId, out var early))
            return early;
        if (!TryGetActor(tx, out var actor, out var actorError))
            return actorError;

        var plot = tx.FindPlot(command.PlotId);
        if (plot is null)
            return Reject("plot_not_found", "The plot does not exist.");
        if (!CanManage(tx, plot, actor))
            return Reject("not_authorized", "You do not have permission to manage this plot gate.");
        if (!IsValidText(command.RuleId, MaxIdentityLength))
            return Reject("invalid_rule_id", "The gate rule ID is invalid.");
        var ruleId = command.RuleId.Trim();
        if (tx.FindGateRule(plot.PlotId, ruleId) is null)
            return Reject("rule_not_found", "The gate rule does not exist.");

        tx.DeleteGateRule(plot.PlotId, ruleId);
        var monitor = tx.FindGateMonitor(plot.PlotId);
        if (monitor is not null)
            tx.SaveGateMonitor(monitor with { Revision = NextRevision(monitor.Revision) });
        var updatedPlot = plot with { Revision = NextRevision(plot.Revision) };
        tx.SavePlot(updatedPlot);
        tx.MarkOperationProcessed(command.OperationId);
        return new PlotUpdated(plot.PlotId, "Gate rule deleted.", updatedPlot.Revision);
    }

    private static RiftWorldCommandResult InviteCollaborator(
        IRiftWorldTransaction tx,
        InviteWorldPlotCollaboratorCommand command)
    {
        if (!TryBeginOperation(tx, command.OperationId, out var early))
            return early;
        if (!TryGetActor(tx, out var actor, out var actorError))
            return actorError;

        var plot = tx.FindPlot(command.PlotId);
        if (plot is null)
            return Reject("plot_not_found", "The plot does not exist.");
        if (!IsOwner(plot, actor) && !tx.IsWorldAdmin)
            return Reject("not_authorized", "Only the plot owner or a server administrator can invite collaborators.");
        if (!IsValidText(command.TargetIdentity, MaxIdentityLength) ||
            string.Equals(command.TargetIdentity, actor, StringComparison.Ordinal))
            return Reject("invalid_identity", "The collaborator identity is invalid.");
        if (!IsValidPermissions(command.Permissions) || command.Permissions == PlotPermission.None)
            return Reject("invalid_permissions", "Choose at least one valid collaborator permission.");

        tx.SaveCollaborator(new WorldPlotCollaboratorState(
            plot.PlotId, command.TargetIdentity.Trim(), command.Permissions));
        var updatedPlot = plot with { Revision = NextRevision(plot.Revision) };
        tx.SavePlot(updatedPlot);
        tx.MarkOperationProcessed(command.OperationId);
        return new PlotUpdated(plot.PlotId, "Collaborator invited.", updatedPlot.Revision);
    }

    private static RiftWorldCommandResult SetCollaboratorPermission(
        IRiftWorldTransaction tx,
        SetWorldPlotCollaboratorPermissionCommand command)
    {
        if (!TryBeginOperation(tx, command.OperationId, out var early))
            return early;
        if (!TryGetActor(tx, out var actor, out var actorError))
            return actorError;

        var plot = tx.FindPlot(command.PlotId);
        if (plot is null)
            return Reject("plot_not_found", "The plot does not exist.");
        if (!IsOwner(plot, actor) && !tx.IsWorldAdmin)
            return Reject("not_authorized", "Only the plot owner or a server administrator can change collaborator permissions.");
        if (!IsValidText(command.TargetIdentity, MaxIdentityLength) ||
            !IsValidPermissions(command.Permissions) || command.Permissions == PlotPermission.None)
            return Reject("invalid_permissions", "The collaborator identity or permissions are invalid.");
        if (tx.FindCollaborator(plot.PlotId, command.TargetIdentity) is null)
            return Reject("collaborator_not_found", "The collaborator is not on this plot.");

        tx.SaveCollaborator(new WorldPlotCollaboratorState(
            plot.PlotId, command.TargetIdentity, command.Permissions));
        var updatedPlot = plot with { Revision = NextRevision(plot.Revision) };
        tx.SavePlot(updatedPlot);
        tx.MarkOperationProcessed(command.OperationId);
        return new PlotUpdated(plot.PlotId, "Collaborator permissions updated.", updatedPlot.Revision);
    }

    private static RiftWorldCommandResult RemoveCollaborator(
        IRiftWorldTransaction tx,
        RemoveWorldPlotCollaboratorCommand command)
    {
        if (!TryBeginOperation(tx, command.OperationId, out var early))
            return early;
        if (!TryGetActor(tx, out var actor, out var actorError))
            return actorError;

        var plot = tx.FindPlot(command.PlotId);
        if (plot is null)
            return Reject("plot_not_found", "The plot does not exist.");
        if (!IsOwner(plot, actor) && !tx.IsWorldAdmin)
            return Reject("not_authorized", "Only the plot owner or a server administrator can remove collaborators.");
        if (!IsValidText(command.TargetIdentity, MaxIdentityLength))
            return Reject("invalid_identity", "The collaborator identity is invalid.");
        var targetIdentity = command.TargetIdentity.Trim();
        if (tx.FindCollaborator(plot.PlotId, targetIdentity) is null)
            return Reject("collaborator_not_found", "The collaborator is not on this plot.");

        tx.DeleteCollaborator(plot.PlotId, targetIdentity);
        var updatedPlot = plot with { Revision = NextRevision(plot.Revision) };
        tx.SavePlot(updatedPlot);
        tx.MarkOperationProcessed(command.OperationId);
        return new PlotUpdated(plot.PlotId, "Collaborator removed.", updatedPlot.Revision);
    }

    private static RiftWorldCommandResult PlaceObject(
        IRiftWorldTransaction tx,
        PlaceWorldPlotObjectCommand command)
    {
        if (!TryBeginOperation(tx, command.OperationId, out var early))
            return early;
        if (!TryGetActor(tx, out var actor, out var actorError))
            return actorError;

        var plot = tx.FindPlot(command.PlotId);
        if (plot is null)
            return Reject("plot_not_found", "The plot does not exist.");
        if (!CanBuild(tx, plot, actor))
            return Reject("not_authorized", "You do not have build permission on this plot.");
        if (!IsValidText(command.ObjectId, MaxObjectNameLength) ||
            !IsValidText(command.Archetype, MaxObjectNameLength) || !command.Transform.IsValid)
            return Reject("invalid_object", "The plot object ID, archetype, or transform is invalid.");
        if (tx.FindPlotObject(plot.PlotId, command.ObjectId) is not null)
            return Reject("object_exists", "An object with this ID already exists on the plot.");
        if (plot.MaxObjects >= 0 && tx.FindPlotObjects(plot.PlotId).Count >= plot.MaxObjects)
            return Reject("object_limit", "This plot has reached its object limit.");

        tx.SavePlotObject(new WorldPlotObjectState(
            plot.PlotId, command.ObjectId.Trim(), actor, command.Archetype.Trim(), command.Transform, 1));
        var updatedPlot = plot with { Revision = NextRevision(plot.Revision) };
        tx.SavePlot(updatedPlot);
        tx.MarkOperationProcessed(command.OperationId);
        return new PlotUpdated(plot.PlotId, "Plot object placed.", updatedPlot.Revision);
    }

    private static RiftWorldCommandResult MoveObject(
        IRiftWorldTransaction tx,
        MoveWorldPlotObjectCommand command)
    {
        if (!TryBeginOperation(tx, command.OperationId, out var early))
            return early;
        if (!TryGetActor(tx, out var actor, out var actorError))
            return actorError;

        var plot = tx.FindPlot(command.PlotId);
        if (plot is null)
            return Reject("plot_not_found", "The plot does not exist.");
        if (!CanBuild(tx, plot, actor))
            return Reject("not_authorized", "You do not have build permission on this plot.");
        if (!IsValidText(command.ObjectId, MaxObjectNameLength))
            return Reject("invalid_object_id", "The plot object ID is invalid.");
        if (!command.Transform.IsValid)
            return Reject("invalid_transform", "The requested object transform is invalid.");
        var current = tx.FindPlotObject(plot.PlotId, command.ObjectId.Trim());
        if (current is null)
            return Reject("object_not_found", "The plot object does not exist.");

        tx.SavePlotObject(current with
        {
            Transform = command.Transform,
            Revision = NextRevision(current.Revision)
        });
        var updatedPlot = plot with { Revision = NextRevision(plot.Revision) };
        tx.SavePlot(updatedPlot);
        tx.MarkOperationProcessed(command.OperationId);
        return new PlotUpdated(plot.PlotId, "Plot object moved.", updatedPlot.Revision);
    }

    private static RiftWorldCommandResult DeleteObject(
        IRiftWorldTransaction tx,
        DeleteWorldPlotObjectCommand command)
    {
        if (!TryBeginOperation(tx, command.OperationId, out var early))
            return early;
        if (!TryGetActor(tx, out var actor, out var actorError))
            return actorError;

        var plot = tx.FindPlot(command.PlotId);
        if (plot is null)
            return Reject("plot_not_found", "The plot does not exist.");
        if (!CanBuild(tx, plot, actor))
            return Reject("not_authorized", "You do not have build permission on this plot.");
        if (!IsValidText(command.ObjectId, MaxObjectNameLength))
            return Reject("invalid_object_id", "The plot object ID is invalid.");
        var objectId = command.ObjectId.Trim();
        if (tx.FindPlotObject(plot.PlotId, objectId) is null)
            return Reject("object_not_found", "The plot object does not exist.");

        tx.DeletePlotObject(plot.PlotId, objectId);
        var updatedPlot = plot with { Revision = NextRevision(plot.Revision) };
        tx.SavePlot(updatedPlot);
        tx.MarkOperationProcessed(command.OperationId);
        return new PlotUpdated(plot.PlotId, "Plot object deleted.", updatedPlot.Revision);
    }

    private static bool TryBeginOperation(
        IRiftWorldTransaction tx,
        string operationId,
        out RiftWorldCommandResult response)
    {
        if (!IsValidText(operationId, 128))
        {
            response = new CommandRejected("invalid_operation_id", "A valid operation ID is required.");
            return false;
        }
        if (tx.IsOperationProcessed(operationId))
        {
            response = new CommandAccepted("Duplicate operation ignored; it was already processed.");
            return false;
        }
        response = default;
        return true;
    }

    private static bool TryGetActor(
        IRiftWorldTransaction tx,
        out string actor,
        out RiftWorldCommandResult response)
    {
        actor = tx.ActorIdentity?.Trim() ?? string.Empty;
        if (actor.Length == 0)
        {
            response = new CommandRejected("unauthenticated", "The request has no authenticated player identity.");
            return false;
        }
        response = default;
        return true;
    }

    private static bool CanBuild(IRiftWorldTransaction tx, WorldPlotState plot, string actor)
    {
        if (tx.IsWorldAdmin || IsOwner(plot, actor))
            return true;
        var permission = tx.FindCollaborator(plot.PlotId, actor)?.Permissions ?? PlotPermission.None;
        return (permission & (PlotPermission.Build | PlotPermission.Manage)) != 0;
    }

    private static bool CanManage(IRiftWorldTransaction tx, WorldPlotState plot, string actor)
    {
        if (tx.IsWorldAdmin || IsOwner(plot, actor))
            return true;
        var permission = tx.FindCollaborator(plot.PlotId, actor)?.Permissions ?? PlotPermission.None;
        return (permission & PlotPermission.Manage) != 0;
    }

    private static bool HasEnterPermission(PlotPermission permission) =>
        (permission & (PlotPermission.Enter | PlotPermission.Build | PlotPermission.Manage)) != 0;

    private static bool IsOwner(WorldPlotState plot, string actor) =>
        !string.IsNullOrWhiteSpace(plot.OwnerIdentity) &&
        string.Equals(plot.OwnerIdentity, actor, StringComparison.Ordinal);

    private static bool IsValidPermissions(PlotPermission permissions) =>
        (permissions & ~KnownPermissions) == 0;

    private static bool IsValidText(string? value, int maxLength) =>
        !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= maxLength;

    private static bool IsEffect(string? value, string expected) =>
        string.Equals(value?.Trim(), expected, StringComparison.OrdinalIgnoreCase);

    private static bool MatchesRule(
        WorldPlotGateRuleState rule,
        string actor,
        WorldPlayerState? player)
    {
        return rule.SubjectType.ToLowerInvariant() switch
        {
            "identity" => string.Equals(rule.MatchValue, actor, StringComparison.Ordinal),
            "item" => player?.InventoryTags.Any(item =>
                string.Equals(item, rule.MatchValue, StringComparison.OrdinalIgnoreCase)) == true,
            "class" => string.Equals(player?.ClassName, rule.MatchValue, StringComparison.OrdinalIgnoreCase),
            "level" => uint.TryParse(rule.MatchValue, out var requiredLevel) &&
                       player is not null && player.Level >= requiredLevel,
            _ => false,
        };
    }

    private static uint NextRevision(uint revision) =>
        revision == uint.MaxValue ? uint.MaxValue : revision + 1;

    private static CommandRejected Reject(string code, string message) => new(code, message);
}
