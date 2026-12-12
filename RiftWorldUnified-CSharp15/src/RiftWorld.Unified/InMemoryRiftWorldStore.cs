namespace RiftWorld.Unified;

/// <summary>
/// Test-only in-memory database. Never use this as the production SpacetimeDB store.
/// </summary>
public sealed class InMemoryRiftWorldDatabase
{
    internal readonly object Gate = new();
    internal MemoryState State = new();

    public void SeedPlot(WorldPlotState plot) => Seed(state => state.Plots[plot.PlotId] = plot);
    public void SeedPlayer(WorldPlayerState player) => Seed(state => state.Players[player.Identity] = player with
    {
        InventoryTags = player.InventoryTags.ToArray()
    });
    public void SeedCollaborator(WorldPlotCollaboratorState collaborator) =>
        Seed(state => state.Collaborators[(collaborator.PlotId, collaborator.Identity)] = collaborator);
    public void SeedGateMonitor(WorldPlotGateMonitorState monitor) =>
        Seed(state => state.GateMonitors[monitor.PlotId] = monitor);
    public void SeedGateRule(WorldPlotGateRuleState rule) =>
        Seed(state => state.GateRules[(rule.PlotId, rule.RuleId)] = rule);

    private void Seed(Action<MemoryState> action)
    {
        lock (Gate)
        {
            var copy = State.Clone();
            action(copy);
            State = copy;
        }
    }
}

public sealed class InMemoryRiftWorldStore : IRiftWorldStore
{
    private readonly InMemoryRiftWorldDatabase _database;
    private readonly bool _isWorldAdmin;

    public InMemoryRiftWorldStore(
        InMemoryRiftWorldDatabase database,
        string actorIdentity,
        bool isWorldAdmin = false)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        ActorIdentity = actorIdentity ?? string.Empty;
        _isWorldAdmin = isWorldAdmin;
    }

    public string ActorIdentity { get; }

    public InMemoryRiftWorldStore AsActor(string identity, bool isWorldAdmin = false) =>
        new(_database, identity, isWorldAdmin);

    public TResult ExecuteTransaction<TResult>(Func<IRiftWorldTransaction, TResult> operation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        lock (_database.Gate)
        {
            var working = _database.State.Clone();
            var transaction = new MemoryTransaction(working, ActorIdentity, _isWorldAdmin);
            var result = operation(transaction);
            _database.State = working;
            return result;
        }
    }

    private sealed class MemoryTransaction(
        MemoryState state,
        string actorIdentity,
        bool isWorldAdmin) : IRiftWorldTransaction
    {
        public string ActorIdentity { get; } = actorIdentity;
        public bool IsWorldAdmin { get; } = isWorldAdmin;

        public WorldPlotState? FindPlot(string plotId) =>
            state.Plots.GetValueOrDefault(plotId);
        public void SavePlot(WorldPlotState plot) => state.Plots[plot.PlotId] = plot;

        public WorldPlayerState? FindPlayer(string identity) =>
            state.Players.GetValueOrDefault(identity);
        public void SavePlayer(WorldPlayerState player) => state.Players[player.Identity] = player with
        {
            InventoryTags = player.InventoryTags.ToArray()
        };

        public WorldPlotCollaboratorState? FindCollaborator(string plotId, string identity) =>
            state.Collaborators.GetValueOrDefault((plotId, identity));
        public IReadOnlyList<WorldPlotCollaboratorState> FindCollaborators(string plotId) =>
            state.Collaborators.Values.Where(value => value.PlotId == plotId).ToArray();
        public void SaveCollaborator(WorldPlotCollaboratorState collaborator) =>
            state.Collaborators[(collaborator.PlotId, collaborator.Identity)] = collaborator;
        public void DeleteCollaborator(string plotId, string identity) =>
            state.Collaborators.Remove((plotId, identity));

        public WorldPlotGateMonitorState? FindGateMonitor(string plotId) =>
            state.GateMonitors.GetValueOrDefault(plotId);
        public void SaveGateMonitor(WorldPlotGateMonitorState monitor) =>
            state.GateMonitors[monitor.PlotId] = monitor;

        public WorldPlotGateRuleState? FindGateRule(string plotId, string ruleId) =>
            state.GateRules.GetValueOrDefault((plotId, ruleId));
        public IReadOnlyList<WorldPlotGateRuleState> FindGateRules(string plotId) =>
            state.GateRules.Values.Where(value => value.PlotId == plotId).ToArray();
        public void SaveGateRule(WorldPlotGateRuleState rule) =>
            state.GateRules[(rule.PlotId, rule.RuleId)] = rule;
        public void DeleteGateRule(string plotId, string ruleId) =>
            state.GateRules.Remove((plotId, ruleId));

        public WorldPlotObjectState? FindPlotObject(string plotId, string objectId) =>
            state.PlotObjects.GetValueOrDefault((plotId, objectId));
        public IReadOnlyList<WorldPlotObjectState> FindPlotObjects(string plotId) =>
            state.PlotObjects.Values.Where(value => value.PlotId == plotId).ToArray();
        public void SavePlotObject(WorldPlotObjectState plotObject) =>
            state.PlotObjects[(plotObject.PlotId, plotObject.ObjectId)] = plotObject;
        public void DeletePlotObject(string plotId, string objectId) =>
            state.PlotObjects.Remove((plotId, objectId));

        public bool IsOperationProcessed(string operationId) =>
            state.ProcessedOperations.Contains((ActorIdentity, operationId));
        public void MarkOperationProcessed(string operationId) =>
            state.ProcessedOperations.Add((ActorIdentity, operationId));
    }
}

internal sealed class MemoryState
{
    public Dictionary<string, WorldPlotState> Plots { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, WorldPlayerState> Players { get; } = new(StringComparer.Ordinal);
    public Dictionary<(string PlotId, string Identity), WorldPlotCollaboratorState> Collaborators { get; } = new();
    public Dictionary<string, WorldPlotGateMonitorState> GateMonitors { get; } = new(StringComparer.Ordinal);
    public Dictionary<(string PlotId, string RuleId), WorldPlotGateRuleState> GateRules { get; } = new();
    public Dictionary<(string PlotId, string ObjectId), WorldPlotObjectState> PlotObjects { get; } = new();
    public HashSet<(string ActorIdentity, string OperationId)> ProcessedOperations { get; } = new();

    public MemoryState Clone()
    {
        var clone = new MemoryState();
        foreach (var pair in Plots) clone.Plots.Add(pair.Key, pair.Value);
        foreach (var pair in Players) clone.Players.Add(pair.Key, pair.Value with
        {
            InventoryTags = pair.Value.InventoryTags.ToArray()
        });
        foreach (var pair in Collaborators) clone.Collaborators.Add(pair.Key, pair.Value);
        foreach (var pair in GateMonitors) clone.GateMonitors.Add(pair.Key, pair.Value);
        foreach (var pair in GateRules) clone.GateRules.Add(pair.Key, pair.Value);
        foreach (var pair in PlotObjects) clone.PlotObjects.Add(pair.Key, pair.Value);
        foreach (var operation in ProcessedOperations) clone.ProcessedOperations.Add(operation);
        return clone;
    }
}
