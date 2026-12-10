// WorldPlotGateOwnerCommands.cs
// Wire these into the same place you dispatch WorldPlotGate* commands (InvokeGeneratedReducer).

public sealed record WorldPlotGateOwnerConfigureCommand(
    string PlotId,
    bool Enabled,
    string Mode,
    string Welcome,
    string Deny,
    string Theme
);

public sealed record WorldPlotGateOwnerUpsertRuleCommand(
    string PlotId,
    string RuleId,
    string SubjectType,
    string MatchValue,
    string Effect,
    string Message,
    bool Enabled
);

public sealed record WorldPlotGateOwnerDeleteRuleCommand(
    string PlotId,
    string RuleId
);

public sealed record WorldPlotGateOwnerAdmissionCommand(
    string PlotId
);
