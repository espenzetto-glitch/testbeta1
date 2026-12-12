using RiftWorld.Unified;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
    Console.WriteLine($"PASS: {message}");
}

static T Expect<T>(RiftWorldCommandResult result, string message) where T : class
{
    if (result.Value is T value)
    {
        Console.WriteLine($"PASS: {message}");
        return value;
    }

    throw new InvalidOperationException(
        $"{message}. Actual result: {RiftWorldResultText.ToMessage(result)}");
}

var database = new InMemoryRiftWorldDatabase();
database.SeedPlot(new WorldPlotState(
    PlotId: "plot-001",
    SceneId: "Plot_plot-001",
    OwnerIdentity: null,
    Owned: false,
    IsForSale: true,
    IsLocked: false,
    PriceGold: 50,
    MaxObjects: 20,
    Revision: 1));
database.SeedPlayer(new WorldPlayerState("owner-A", 100, "Warden", 10, Array.Empty<string>()));
database.SeedPlayer(new WorldPlayerState("visitor-B", 0, "Ranger", 4, Array.Empty<string>()));

var ownerStore = new InMemoryRiftWorldStore(database, "owner-A");
var visitorStore = ownerStore.AsActor("visitor-B");
var service = new RiftWorldCommandService(ownerStore);

var bought = Expect<PlotPurchased>(service.Execute(
    new PurchaseWorldPlotCommand("plot-001", "buy-plot-001")),
    "purchase debits gold and assigns ownership in one transaction");
Check(bought.RemainingGold == 50, "purchase returns the correct remaining gold");
Check(bought.Plot.OwnerIdentity == "owner-A" && bought.Plot.Owned,
    "purchased plot is owned by the authenticated buyer");

Expect<CommandAccepted>(service.Execute(
    new PurchaseWorldPlotCommand("plot-001", "buy-plot-001")),
    "replayed purchase operation is idempotently ignored");
Check(ownerStore.ExecuteTransaction(tx => tx.FindPlayer("owner-A")!.Gold) == 50,
    "replayed purchase does not debit gold twice");

Expect<PlotUpdated>(service.Execute(
    new ConfigureWorldPlotGateCommand("plot-001", true, true, "configure-gate-001")),
    "owner can enable and lock the plot gate");

var ownerAdmission = Expect<GateAdmissionDecision>(
    service.Execute(new RequestWorldPlotGateEntryCommand("plot-001")),
    "owner can always enter their own plot");
Check(ownerAdmission.Approved, "owner bypasses gate rules");

var visitorService = new RiftWorldCommandService(visitorStore);
var visitorDenied = Expect<GateAdmissionDecision>(
    visitorService.Execute(new RequestWorldPlotGateEntryCommand("plot-001")),
    "uninvited visitor is denied at a locked plot");
Check(!visitorDenied.Approved, "uninvited visitor cannot enter the locked plot");

Expect<PlotUpdated>(service.Execute(new InviteWorldPlotCollaboratorCommand(
    "plot-001", "visitor-B", PlotPermission.Enter, "invite-visitor-B")),
    "owner can invite a collaborator with enter-only permission");
var visitorAllowed = Expect<GateAdmissionDecision>(
    visitorService.Execute(new RequestWorldPlotGateEntryCommand("plot-001")),
    "authorized collaborator can enter");
Check(visitorAllowed.Approved, "enter permission grants admission");

Expect<PlotUpdated>(service.Execute(new RemoveWorldPlotCollaboratorCommand(
    "plot-001", "visitor-B", "remove-visitor-B")),
    "owner can revoke collaborator access");
var revoked = Expect<GateAdmissionDecision>(
    visitorService.Execute(new RequestWorldPlotGateEntryCommand("plot-001")),
    "revoked collaborator is denied again");
Check(!revoked.Approved, "revoked collaborator cannot enter");

Expect<PlotUpdated>(service.Execute(new PlaceWorldPlotObjectCommand(
    "plot-001",
    "object-001",
    "oak_house",
    new PlotTransform(1, 0, 1, 0, 0, 0, 1),
    "place-object-001")),
    "owner can place a plot object");

var visitorPlaceDenied = Expect<CommandRejected>(visitorService.Execute(
    new PlaceWorldPlotObjectCommand(
        "plot-001",
        "object-002",
        "oak_house",
        new PlotTransform(2, 0, 2, 0, 0, 0, 1),
        "visitor-place-002")),
    "visitor cannot place an object without build permission");
Check(visitorPlaceDenied.Code == "not_authorized", "build authorization is server-side");

var adminStore = ownerStore.AsActor("moderator", isWorldAdmin: true);
var adminService = new RiftWorldCommandService(adminStore);
var adminAdmission = Expect<GateAdmissionDecision>(
    adminService.Execute(new RequestWorldPlotGateEntryCommand("plot-001")),
    "server administrator can enter a locked plot");
Check(adminAdmission.Approved, "administrator bypass is based on server-side identity check");

Console.WriteLine("\nAll RiftWorld unified smoke tests passed.");
