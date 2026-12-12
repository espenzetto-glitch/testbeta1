#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Game3D.RiftWorldDynamicAdmin;

/// <summary>
/// Single state owner for all Admin Studio sub-editors. UI navigation is local;
/// domain operations leave through one typed C# 15 union transport.
/// </summary>
public sealed class RiftWorldAdminWorkspaceController
{
    private readonly IRiftWorldAdminOperationTransport _transport;

    public RiftWorldAdminWorkspaceController(IRiftWorldAdminOperationTransport transport)
        => _transport = transport ?? throw new ArgumentNullException(nameof(transport));

    public RiftWorldAdminWorkspaceState State { get; private set; } = RiftWorldAdminWorkspaceState.Initial;
    public event Action<RiftWorldAdminWorkspaceState>? StateChanged;

    public IReadOnlyList<AdminEditorDescriptor> VisibleEditors
    {
        get
        {
            if (string.IsNullOrWhiteSpace(State.SearchText)) return RiftWorldAdminEditorCatalog.All;
            return RiftWorldAdminEditorCatalog.All
                .Where(x => x.Title.Contains(State.SearchText, StringComparison.OrdinalIgnoreCase) ||
                            x.Group.Contains(State.SearchText, StringComparison.OrdinalIgnoreCase) ||
                            x.Description.Contains(State.SearchText, StringComparison.OrdinalIgnoreCase))
                .ToArray();
        }
    }

    public async ValueTask<RiftWorldAdminOperationResult> DispatchAsync(
        RiftWorldAdminWorkspaceCommand command,
        CancellationToken cancellationToken = default)
    {
        switch (command)
        {
            case SelectAdminEditorCommand select:
                if (!RiftWorldAdminEditorCatalog.TryGet(select.EditorId, out var selected))
                    return new AdminOperationValidationError($"Unknown Admin Studio editor '{select.EditorId}'.");
                UpdateState(State with { SelectedEditorId = selected.Id, StatusMessage = $"Opened {selected.Title} editor." });
                return new AdminOperationAccepted("workspace", $"Opened {selected.Title}.");

            case SetAdminWorkspaceSearchCommand search:
                var normalizedSearch = (search.SearchText ?? string.Empty).Trim();
                if (normalizedSearch.Length > 80)
                    return new AdminOperationValidationError("Search text cannot exceed 80 characters.");
                UpdateState(State with { SearchText = normalizedSearch });
                return new AdminOperationAccepted("workspace", "Editor list filter updated.");

            case SetAdminWorkspaceScaleCommand scale:
                if (!float.IsFinite(scale.Scale))
                    return new AdminOperationValidationError("UI scale must be a finite number.");
                var clampedScale = Math.Clamp(scale.Scale, 0.75f, 1.75f);
                UpdateState(State with { UiScale = clampedScale, StatusMessage = $"Workspace scale: {clampedScale:P0}." });
                return new AdminOperationAccepted("workspace", "Workspace scale updated.");

            case RefreshSelectedAdminEditorCommand:
                return await ExecuteAsync(new RefreshAdminEditorOperation(State.SelectedEditorId), cancellationToken);

            case ExecuteAdminOperationCommand execute:
                return await ExecuteAsync(execute.Operation, cancellationToken);

            default:
                throw new ArgumentOutOfRangeException(nameof(command), "Unknown C# 15 union case.");
        }
    }

    private async ValueTask<RiftWorldAdminOperationResult> ExecuteAsync(
        RiftWorldAdminOperation operation,
        CancellationToken cancellationToken)
    {
        var validationError = RiftWorldAdminOperationRouting.Validate(operation);
        if (validationError is not null)
            return new AdminOperationValidationError(validationError);

        var editorId = RiftWorldAdminOperationRouting.EditorFor(operation);
        if (!RiftWorldAdminEditorCatalog.TryGet(editorId, out var editor))
            return new AdminOperationValidationError($"No installed sub-editor owns operation '{editorId}'.");

        UpdateState(State with { IsBusy = true, StatusMessage = $"Sending {editor.Title} operation..." });
        RiftWorldAdminOperationResult result;
        try
        {
            result = await _transport.ExecuteAsync(operation, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            UpdateState(State with { IsBusy = false, StatusMessage = "Operation cancelled." });
            throw;
        }
        catch (Exception ex)
        {
            result = new AdminOperationRejected("transport.exception", ex.Message);
        }

        var (message, correlationId) = result switch
        {
            AdminOperationAccepted accepted => (accepted.Message, accepted.CorrelationId),
            AdminOperationRejected rejected => (rejected.Message, (string?)null),
            AdminOperationOffline offline => (offline.Message, (string?)null),
            AdminOperationConflict conflict => (conflict.Message, (string?)null),
            AdminOperationValidationError invalid => (invalid.Message, (string?)null)
        };

        UpdateState(State with
        {
            IsBusy = false,
            StatusMessage = message,
            LastCorrelationId = correlationId
        });
        return result;
    }

    private void UpdateState(RiftWorldAdminWorkspaceState next)
    {
        State = next;
        StateChanged?.Invoke(next);
    }
}
