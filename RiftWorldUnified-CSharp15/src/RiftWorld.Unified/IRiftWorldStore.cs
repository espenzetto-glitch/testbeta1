namespace RiftWorld.Unified;

/// <summary>
/// Server-side transaction boundary. A production implementation must bind
/// ActorIdentity and IsWorldAdmin from the authenticated ReducerContext, never
/// from command parameters supplied by a client.
/// </summary>
public interface IRiftWorldStore
{
    TResult ExecuteTransaction<TResult>(Func<IRiftWorldTransaction, TResult> operation);
}

public interface IRiftWorldTransaction
{
    string ActorIdentity { get; }
    bool IsWorldAdmin { get; }

    WorldPlotState? FindPlot(string plotId);
    void SavePlot(WorldPlotState plot);

    WorldPlayerState? FindPlayer(string identity);
    void SavePlayer(WorldPlayerState player);

    WorldPlotCollaboratorState? FindCollaborator(string plotId, string identity);
    IReadOnlyList<WorldPlotCollaboratorState> FindCollaborators(string plotId);
    void SaveCollaborator(WorldPlotCollaboratorState collaborator);
    void DeleteCollaborator(string plotId, string identity);

    WorldPlotGateMonitorState? FindGateMonitor(string plotId);
    void SaveGateMonitor(WorldPlotGateMonitorState monitor);

    WorldPlotGateRuleState? FindGateRule(string plotId, string ruleId);
    IReadOnlyList<WorldPlotGateRuleState> FindGateRules(string plotId);
    void SaveGateRule(WorldPlotGateRuleState rule);
    void DeleteGateRule(string plotId, string ruleId);

    WorldPlotObjectState? FindPlotObject(string plotId, string objectId);
    IReadOnlyList<WorldPlotObjectState> FindPlotObjects(string plotId);
    void SavePlotObject(WorldPlotObjectState plotObject);
    void DeletePlotObject(string plotId, string objectId);

    // Implementations must scope operation IDs to the authenticated actor.
    bool IsOperationProcessed(string operationId);
    void MarkOperationProcessed(string operationId);
}
