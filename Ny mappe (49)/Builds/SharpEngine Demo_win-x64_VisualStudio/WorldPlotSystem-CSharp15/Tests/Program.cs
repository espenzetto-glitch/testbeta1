using RiftWorld.WorldPlots;

// Compile-time check that each case implicitly converts to the one command union.
WorldPlotCommand[] commands =
[
    new BuyPlot("parcel-01"),
    new PlacePlotObject("parcel-01", "obj-01", "Cube", new PlotTransform(0,0,0,0,0,0,1,1,1), "{}"),
    new MovePlotObject("parcel-01", "obj-01", new PlotTransform(1,0,0,0,0,0,1,1,1), 1),
    new DeletePlotObject("parcel-01", "obj-01", 1),
    new InvitePlotCollaborator("parcel-01", "identity", true),
    new RemovePlotCollaborator("parcel-01", "identity"),
    new SavePlotBlueprint("parcel-01", "Home"),
    new LoadPlotBlueprint("parcel-01", "blueprint-01"),
    new SetPlotForSale("parcel-01", true),
    new SetPlotLocked("parcel-01", false),
    new SetPlotPrice("parcel-01", 100),
    new SetPlotBounds("parcel-01", new PlotBounds(0,0,0,10,10,10)),
    new RefreshPlotChunk("world", 0, 0),
    new RollbackPlotRevision("parcel-01", 1)
];

Console.WriteLine($"WorldPlotCommand C# 15 union cases compiled: {commands.Length}");
foreach (var command in commands)
{
    Console.WriteLine(command switch
    {
        BuyPlot => "BuyPlot",
        PlacePlotObject => "PlacePlotObject",
        MovePlotObject => "MovePlotObject",
        DeletePlotObject => "DeletePlotObject",
        InvitePlotCollaborator => "InvitePlotCollaborator",
        RemovePlotCollaborator => "RemovePlotCollaborator",
        SavePlotBlueprint => "SavePlotBlueprint",
        LoadPlotBlueprint => "LoadPlotBlueprint",
        SetPlotForSale => "SetPlotForSale",
        SetPlotLocked => "SetPlotLocked",
        SetPlotPrice => "SetPlotPrice",
        SetPlotBounds => "SetPlotBounds",
        RefreshPlotChunk => "RefreshPlotChunk",
        RollbackPlotRevision => "RollbackPlotRevision"
    });
}
