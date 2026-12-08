namespace RiftWorld.WorldPlots;

/// <summary>
/// The old result record. Kept only so existing store/audit code can be moved over one class at a time:
/// wrap its return values with ToResult(), or unwrap new results with ToExecution().
/// New code should use the WorldPlotResult union directly. Delete this file once nothing uses it.
/// </summary>
public sealed record WorldPlotExecution(bool Success, string Code, string Message, long Revision = 0)
{
    public static WorldPlotExecution Ok(string message, long revision = 0) => new(true, "ok", message, revision);
    public static WorldPlotExecution Fail(string code, string message) => new(false, code, message);
}

public static class WorldPlotLegacy
{
    public static WorldPlotResult ToResult(this WorldPlotExecution e) =>
        e.Success ? PlotOutcome.Ok(e.Message, e.Revision)
        : e.Code == "exception" ? PlotOutcome.Fault(e.Message)
        : PlotOutcome.Reject(MapCode(e.Code), e.Message);

    public static async ValueTask<WorldPlotResult> ToResult(this ValueTask<WorldPlotExecution> pending) =>
        (await pending).ToResult();

    public static WorldPlotExecution ToExecution(this WorldPlotResult r) => r switch
    {
        PlotAccepted a => WorldPlotExecution.Ok(a.Message, a.Revision),
        PlotRejected x => WorldPlotExecution.Fail(x.Reason.ToString(), x.Message),
        PlotFaulted f => WorldPlotExecution.Fail("exception", f.Message)
    };

    private static PlotFailure MapCode(string code) => code switch
    {
        "plot_missing" => PlotFailure.NotFound,
        "plot_locked" => PlotFailure.Locked,
        "outside_plot" => PlotFailure.OutsideBounds,
        "object_limit" => PlotFailure.ObjectLimit,
        "payload_too_large" => PlotFailure.PayloadTooLarge,
        "object_missing" => PlotFailure.ObjectNotFound,
        "forbidden" or "forbidden_or_invalid" => PlotFailure.Forbidden,
        "town_economy_unavailable" => PlotFailure.Unavailable,
        _ => PlotFailure.InvalidRequest
    };
}
