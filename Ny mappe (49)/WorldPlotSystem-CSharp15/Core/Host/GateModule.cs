namespace RiftWorld.WorldPlots;

/// <summary>Gate monitor on/off, gate rules (allow/deny) and entry requests.</summary>
public sealed class GateModule(PlotModuleContext ctx) : PlotModule(ctx)
{
    private const int MaxIdLength = 64, MaxTextLength = 200;

    public override string Name => "Gates";

    public ValueTask<WorldPlotResult> ConfigureMonitorAsync(ConfigureGateMonitor c, PlotActor a, CancellationToken ct) =>
        WithGatesAsync(c.PlotId, PlotNeed.Owner, a, ct, g => g.ConfigureMonitorAsync(c.PlotId, c.Enabled, a, ct));

    public ValueTask<WorldPlotResult> UpsertRuleAsync(UpsertGateRule c, PlotActor a, CancellationToken ct)
    {
        var effect = (c.Effect ?? "").Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(c.RuleId) || c.RuleId.Length > MaxIdLength)
            return Reject(PlotFailure.InvalidRequest, "A rule id of 1 to 64 characters is required.");
        if (string.IsNullOrWhiteSpace(c.SubjectType) || string.IsNullOrWhiteSpace(c.MatchValue))
            return Reject(PlotFailure.InvalidRequest, "Subject type and match value are required.");
        if (!GateEffect.IsValid(effect))
            return Reject(PlotFailure.InvalidRequest, "Effect must be \"allow\" or \"deny\".");
        if (c.MatchValue.Length > MaxTextLength || (c.Message ?? "").Length > MaxTextLength)
            return Reject(PlotFailure.PayloadTooLarge, "Match value or message is too long.");

        var clean = c with { Effect = effect, SubjectType = c.SubjectType.Trim(), MatchValue = c.MatchValue.Trim(), Message = (c.Message ?? "").Trim() };
        return WithGatesAsync(c.PlotId, PlotNeed.Owner, a, ct, g => g.UpsertRuleAsync(clean, a, ct));
    }

    public ValueTask<WorldPlotResult> DeleteRuleAsync(DeleteGateRule c, PlotActor a, CancellationToken ct) =>
        WithGatesAsync(c.PlotId, PlotNeed.Owner, a, ct, g => g.DeleteRuleAsync(c.PlotId, c.RuleId, a, ct));

    public ValueTask<WorldPlotResult> RequestEntryAsync(RequestGateEntry c, PlotActor a, CancellationToken ct) =>
        WithGatesAsync(c.PlotId, PlotNeed.Exists, a, ct, g => g.RequestEntryAsync(c.PlotId, a, ct));
}
