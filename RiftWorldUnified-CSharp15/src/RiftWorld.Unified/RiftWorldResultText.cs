namespace RiftWorld.Unified;

public static class RiftWorldResultText
{
    public static string ToMessage(RiftWorldCommandResult result) => result switch
    {
        CommandAccepted value => value.Message,
        PlotPurchased value => $"Plot {value.Plot.PlotId} purchased. Remaining gold: {value.RemainingGold}.",
        GateAdmissionDecision value => value.Message,
        PlotUpdated value => value.Message,
        CommandRejected value => $"{value.Code}: {value.Message}",
        null => "The command returned no result.",
    };
}
