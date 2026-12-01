using RiftWorld.WorldPlots.Domain;

namespace RiftWorld.WorldPlots.Server;

public static class PlotCollaboratorService
{
    public static PlotResult<PlotCollaboratorRecord> Invite(
        IPlotTransaction transaction, string actorIdentity, string plotId,
        string collaboratorIdentity, PlotPermission permission, long utcTicks)
    {
        if (string.IsNullOrWhiteSpace(actorIdentity) || string.IsNullOrWhiteSpace(plotId) ||
            string.IsNullOrWhiteSpace(collaboratorIdentity) || actorIdentity == collaboratorIdentity ||
            permission == PlotPermission.None || (permission & ~(PlotPermission.Build | PlotPermission.Manage)) != 0)
            return PlotResult<PlotCollaboratorRecord>.Fail(PlotError.InvalidRequest, "Invalid collaborator request.");

        var plot = transaction.FindPlot(plotId);
        if (plot is null)
            return PlotResult<PlotCollaboratorRecord>.Fail(PlotError.NotFound, "Plot does not exist.");
        if (plot.OwnerIdentity != actorIdentity && !transaction.IsAdministrator(actorIdentity) &&
            (transaction.GetPermission(plotId, actorIdentity) & PlotPermission.Manage) == 0)
            return PlotResult<PlotCollaboratorRecord>.Fail(PlotError.NotAuthorized, "Manage permission is required.");

        var record = new PlotCollaboratorRecord(plotId, collaboratorIdentity, permission);
        transaction.SetCollaborator(record);
        transaction.WriteAudit(new PlotAuditRecord(plotId, actorIdentity, "invite_collaborator", collaboratorIdentity, utcTicks));
        return PlotResult<PlotCollaboratorRecord>.Ok(record, "Collaborator added.");
    }

    public static PlotResult<string> Remove(
        IPlotTransaction transaction, string actorIdentity, string plotId,
        string collaboratorIdentity, long utcTicks)
    {
        if (string.IsNullOrWhiteSpace(actorIdentity) || string.IsNullOrWhiteSpace(plotId) ||
            string.IsNullOrWhiteSpace(collaboratorIdentity))
            return PlotResult<string>.Fail(PlotError.InvalidRequest, "Invalid collaborator request.");
        var plot = transaction.FindPlot(plotId);
        if (plot is null)
            return PlotResult<string>.Fail(PlotError.NotFound, "Plot does not exist.");
        if (plot.OwnerIdentity != actorIdentity && !transaction.IsAdministrator(actorIdentity) &&
            (transaction.GetPermission(plotId, actorIdentity) & PlotPermission.Manage) == 0)
            return PlotResult<string>.Fail(PlotError.NotAuthorized, "Manage permission is required.");
        transaction.RemoveCollaborator(plotId, collaboratorIdentity);
        transaction.WriteAudit(new PlotAuditRecord(plotId, actorIdentity, "remove_collaborator", collaboratorIdentity, utcTicks));
        return PlotResult<string>.Ok(collaboratorIdentity, "Collaborator removed.");
    }
}
