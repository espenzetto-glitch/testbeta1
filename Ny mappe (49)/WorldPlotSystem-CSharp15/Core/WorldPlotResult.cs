namespace RiftWorld.WorldPlots;

/// <summary>Why a command was refused. Replaces the free-text "code" strings of WorldPlotExecution.</summary>
public enum PlotFailure
{
    NotFound,
    NotForSale,
    AlreadyOwned,
    Locked,
    Forbidden,
    AdminRequired,
    OutsideBounds,
    ObjectNotFound,
    ObjectLimit,
    PayloadTooLarge,
    InvalidRequest,
    Conflict,
    Unavailable,
    NotSupported
}

/// <summary>
/// The second C# 15 union: the outcome of one command. Callers switch over it and the
/// compiler checks that accepted, rejected and faulted outcomes are all handled.
/// </summary>
public union WorldPlotResult(PlotAccepted, PlotRejected, PlotFaulted);

/// <summary>The command was applied.</summary>
public sealed record PlotAccepted(string Message, long Revision = 0);

/// <summary>The command was understood but refused, for the stated reason.</summary>
public sealed record PlotRejected(PlotFailure Reason, string Message);

/// <summary>An unexpected exception turned into a value, so one bad command never crashes the caller.</summary>
public sealed record PlotFaulted(string Message);

/// <summary>Short constructors so handlers read as one line.</summary>
public static class PlotOutcome
{
    public static WorldPlotResult Ok(string message, long revision = 0) => new PlotAccepted(message, revision);
    public static WorldPlotResult Reject(PlotFailure reason, string message) => new PlotRejected(reason, message);
    public static WorldPlotResult Fault(string message) => new PlotFaulted(message);

    public static bool IsAccepted(this WorldPlotResult result) => result is PlotAccepted;

    public static string Describe(this WorldPlotResult result) => result switch
    {
        PlotAccepted a => $"ok: {a.Message}",
        PlotRejected r => $"rejected ({r.Reason}): {r.Message}",
        PlotFaulted f => $"faulted: {f.Message}"
    };
}
