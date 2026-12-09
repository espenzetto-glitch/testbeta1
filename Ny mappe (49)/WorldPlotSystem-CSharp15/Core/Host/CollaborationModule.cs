namespace RiftWorld.WorldPlots;

/// <summary>Inviting and removing friends who may build on a plot.</summary>
public sealed class CollaborationModule(PlotModuleContext ctx) : PlotModule(ctx)
{
    public override string Name => "Collaboration";

    public ValueTask<WorldPlotResult> InviteAsync(InvitePlotCollaborator c, PlotActor a, CancellationToken ct) =>
        Ctx.Access.WithAsync(c.PlotId, PlotNeed.Owner, a, ct, _ => Ctx.Store.InviteAsync(c.PlotId, c.CollaboratorIdentity, c.CanBuild, a, ct));

    public ValueTask<WorldPlotResult> RemoveAsync(RemovePlotCollaborator c, PlotActor a, CancellationToken ct) =>
        Ctx.Access.WithAsync(c.PlotId, PlotNeed.Owner, a, ct, _ => Ctx.Store.RemoveCollaboratorAsync(c.PlotId, c.CollaboratorIdentity, a, ct));
}
