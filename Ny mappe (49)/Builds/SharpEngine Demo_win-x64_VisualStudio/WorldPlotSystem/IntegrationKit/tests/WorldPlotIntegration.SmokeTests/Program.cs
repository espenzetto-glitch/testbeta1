using RiftWorld.WorldPlots.Domain;
using RiftWorld.WorldPlots.Server;

var tests = new (string Name, Action Run)[]
{
    ("purchase debits gold and assigns ownership", PurchaseSucceeds),
    ("purchase rejects insufficient gold without changing plot", PurchaseRejectsInsufficientGold),
    ("purchase cannot be repeated", PurchaseIsSingleUse),
    ("owner can place an allow-listed object inside parcel", PlaceInsidePlot),
    ("placement outside parcel is rejected", RejectOutsidePlot),
    ("unknown archetype is rejected", RejectUnknownArchetype),
    ("non-owner cannot place objects", RejectUnauthorizedPlacement),
    ("locked plot rejects placement", RejectLockedPlot),
    ("move cannot move object outside parcel", RejectMoveOutsidePlot),
    ("admin can change plot price", AdminCanSetPrice),
    ("manage collaborator can be invited", CollaboratorCanBeInvited),
    ("blueprint can be saved, deleted and restored", BlueprintRoundTrip),
    ("admin can roll back a saved revision", AdminCanRollback),
    ("owner can list owned plot for sale", OwnerCanListPlot)
};

var failed = 0;
foreach (var test in tests)
{
    try
    {
        test.Run();
        Console.WriteLine($"PASS {test.Name}");
    }
    catch (Exception ex)
    {
        failed++;
        Console.WriteLine($"FAIL {test.Name}: {ex.Message}");
    }
}

Console.WriteLine($"WorldPlot integration smoke tests: {tests.Length - failed}/{tests.Length} passed.");
return failed == 0 ? 0 : 1;

static InMemoryPlotTransaction NewTransaction(long gold = 500)
{
    var tx = new InMemoryPlotTransaction();
    tx.Gold["player-1"] = gold;
    tx.Gold["player-2"] = 500;
    tx.Admins.Add("admin-1");
    tx.Plots["plot-1"] = new PlotDefinition(
        "plot-1", "", 250, true, false,
        new PlotBounds(0, 0, 100, 100, 4, 7), 0);
    return tx;
}

static void PurchaseSucceeds()
{
    var tx = NewTransaction();
    var result = PlotPurchaseService.Purchase(tx, "player-1", "plot-1", DateTime.UtcNow.Ticks);
    Check(result.Success, result.Message);
    Check(tx.Gold["player-1"] == 250, "Expected 250 gold after purchase.");
    Check(tx.Plots["plot-1"].OwnerIdentity == "player-1", "Ownership was not assigned.");
}

static void PurchaseRejectsInsufficientGold()
{
    var tx = NewTransaction(100);
    var result = PlotPurchaseService.Purchase(tx, "player-1", "plot-1", DateTime.UtcNow.Ticks);
    Check(!result.Success && result.Error == PlotError.InsufficientGold, "Expected insufficient-gold rejection.");
    Check(tx.Gold["player-1"] == 100, "Gold changed after rejected purchase.");
    Check(tx.Plots["plot-1"].OwnerIdentity == "", "Plot changed after rejected purchase.");
}

static void PurchaseIsSingleUse()
{
    var tx = NewTransaction();
    Check(PlotPurchaseService.Purchase(tx, "player-1", "plot-1", 1).Success, "First purchase failed.");
    var second = PlotPurchaseService.Purchase(tx, "player-2", "plot-1", 2);
    Check(!second.Success && second.Error == PlotError.AlreadyOwned, "Second purchase was not rejected.");
    Check(tx.Gold["player-2"] == 500, "Second buyer was charged.");
}

static void PlaceInsidePlot()
{
    var tx = OwnedPlot();
    var result = Objects(tx).Place("player-1", Request("house-1", "House", 25, 25), 10);
    Check(result.Success, result.Message);
    Check(tx.Objects.ContainsKey(("plot-1", "house-1")), "Placed object was not stored.");
}

static void RejectOutsidePlot()
{
    var tx = OwnedPlot();
    var result = Objects(tx).Place("player-1", Request("house-1", "House", 101, 25), 10);
    Check(!result.Success && result.Error == PlotError.OutsidePlotBounds, "Outside placement was accepted.");
}

static void RejectUnknownArchetype()
{
    var tx = OwnedPlot();
    var result = Objects(tx).Place("player-1", Request("bad-1", "InjectedPrefab", 25, 25), 10);
    Check(!result.Success && result.Error == PlotError.InvalidArchetype, "Unknown archetype was accepted.");
}

static void RejectUnauthorizedPlacement()
{
    var tx = OwnedPlot();
    var result = Objects(tx).Place("player-2", Request("house-1", "House", 25, 25), 10);
    Check(!result.Success && result.Error == PlotError.NotAuthorized, "Non-owner placement was accepted.");
}

static void RejectLockedPlot()
{
    var tx = OwnedPlot();
    tx.Plots["plot-1"] = tx.Plots["plot-1"] with { IsLocked = true };
    var result = Objects(tx).Place("player-1", Request("house-1", "House", 25, 25), 10);
    Check(!result.Success && result.Error == PlotError.PlotLocked, "Locked plot accepted placement.");
}

static void RejectMoveOutsidePlot()
{
    var tx = OwnedPlot();
    var service = Objects(tx);
    Check(service.Place("player-1", Request("house-1", "House", 25, 25), 10).Success, "Initial placement failed.");
    var moved = service.Move("player-1", "plot-1", "house-1", new PlotPosition(110, 0, 25), new PlotRotation(0, 0, 0, 1), 1, 11);
    Check(!moved.Success && moved.Error == PlotError.OutsidePlotBounds, "Move outside plot was accepted.");
}

static void AdminCanSetPrice()
{
    var tx = OwnedPlot();
    var result = PlotAdminService.SetPrice(tx, "admin-1", "plot-1", 999, 10);
    Check(result.Success && result.Value!.PriceGold == 999, "Admin price update failed.");
}

static void CollaboratorCanBeInvited()
{
    var tx = OwnedPlot();
    var result = PlotCollaboratorService.Invite(tx, "player-1", "plot-1", "player-2", PlotPermission.Build, 12);
    Check(result.Success, result.Message);
    Check((tx.GetPermission("plot-1", "player-2") & PlotPermission.Build) != 0, "Build permission was not stored.");
}

static void BlueprintRoundTrip()
{
    var tx = OwnedPlot();
    var service = Objects(tx);
    Check(service.Place("player-1", Request("house-1", "House", 25, 25), 10).Success, "Initial placement failed.");
    var saved = PlotBlueprintService.Save(tx, "player-1", "plot-1", "blueprint-1", "Starter house", 11);
    Check(saved.Success, saved.Message);
    tx.DeleteObject("plot-1", "house-1");
    var loaded = PlotBlueprintService.Load(tx, "player-1", "plot-1", "blueprint-1", 12);
    Check(loaded.Success, loaded.Message);
    Check(tx.FindObject("plot-1", "house-1") is not null, "Blueprint did not restore object.");
}

static void AdminCanRollback()
{
    var tx = OwnedPlot();
    var captured = PlotRevisionService.Capture(tx, "player-1", "plot-1", 20);
    Check(captured.Success, "Revision capture failed.");
    Check(PlotAdminService.SetPrice(tx, "admin-1", "plot-1", 999, 21).Success, "Price update failed.");
    var rolledBack = PlotRevisionService.Rollback(tx, "admin-1", "plot-1", captured.Value!.Revision, 22);
    Check(rolledBack.Success, rolledBack.Message);
    Check(tx.FindPlot("plot-1")!.PriceGold == 250, "Rollback did not restore the saved price.");
}

static void OwnerCanListPlot()
{
    var tx = OwnedPlot();
    var result = PlotListingService.SetForSale(tx, "player-1", "plot-1", true, 30);
    Check(result.Success && result.Value!.IsForSale, "Owner could not list plot for sale.");
}

static InMemoryPlotTransaction OwnedPlot()
{
    var tx = NewTransaction();
    Check(PlotPurchaseService.Purchase(tx, "player-1", "plot-1", 1).Success, "Setup purchase failed.");
    return tx;
}

static PlotObjectService Objects(InMemoryPlotTransaction tx) => new(tx, new[] { "House", "Fence", "Tree", "Lamp", "Chest" });

static PlacePlotObjectRequest Request(string id, string archetype, double x, double z) => new(
    "plot-1", id, archetype, new PlotPosition(x, 0, z),
    new PlotRotation(0, 0, 0, 1), 1, "{}");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class InMemoryPlotTransaction : IPlotTransaction
{
    public Dictionary<string, PlotDefinition> Plots { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, long> Gold { get; } = new(StringComparer.Ordinal);
    public Dictionary<(string Plot, string Object), PlotObjectRecord> Objects { get; } = new();
    public Dictionary<(string Plot, string Identity), PlotPermission> Collaborators { get; } = new();
    public HashSet<string> Admins { get; } = new(StringComparer.Ordinal);
    public List<PlotAuditRecord> Audit { get; } = new();
    public Dictionary<(string Plot, string Blueprint), PlotBlueprintRecord> Blueprints { get; } = new();
    public Dictionary<(string Plot, ulong Revision), PlotRevisionSnapshot> Revisions { get; } = new();

    public PlotDefinition? FindPlot(string plotId) => Plots.GetValueOrDefault(plotId);
    public void UpdatePlot(PlotDefinition plot) => Plots[plot.PlotId] = plot;
    public bool TryDebitGold(string playerIdentity, long amount)
    {
        if (amount < 0 || !Gold.TryGetValue(playerIdentity, out var balance) || balance < amount) return false;
        Gold[playerIdentity] = balance - amount;
        return true;
    }
    public bool IsAdministrator(string playerIdentity) => Admins.Contains(playerIdentity);
    public PlotPermission GetPermission(string plotId, string playerIdentity)
    {
        var plot = FindPlot(plotId);
        if (plot?.OwnerIdentity == playerIdentity) return PlotPermission.Build | PlotPermission.Manage;
        return Collaborators.GetValueOrDefault((plotId, playerIdentity));
    }
    public PlotObjectRecord? FindObject(string plotId, string objectId) => Objects.GetValueOrDefault((plotId, objectId));
    public IEnumerable<PlotObjectRecord> GetObjectsForChunk(PlotChunkKey chunk) =>
        Objects.Values.Where(x => x.ChunkX == chunk.X && x.ChunkZ == chunk.Z).ToArray();
    public IReadOnlyList<PlotObjectRecord> GetObjectsForPlot(string plotId) =>
        Objects.Values.Where(x => x.PlotId == plotId).ToArray();
    public int GetObjectCountForPlot(string plotId) => Objects.Keys.Count(x => x.Plot == plotId);
    public void DeleteAllObjects(string plotId)
    {
        foreach (var key in Objects.Keys.Where(x => x.Plot == plotId).ToArray()) Objects.Remove(key);
    }
    public void InsertObject(PlotObjectRecord plotObject) => Objects.Add((plotObject.PlotId, plotObject.ObjectId), plotObject);
    public void UpdateObject(PlotObjectRecord plotObject) => Objects[(plotObject.PlotId, plotObject.ObjectId)] = plotObject;
    public void DeleteObject(string plotId, string objectId) => Objects.Remove((plotId, objectId));
    public void SetCollaborator(PlotCollaboratorRecord collaborator) => Collaborators[(collaborator.PlotId, collaborator.Identity)] = collaborator.Permission;
    public void RemoveCollaborator(string plotId, string identity) => Collaborators.Remove((plotId, identity));
    public void WriteAudit(PlotAuditRecord audit) => Audit.Add(audit);
    public void SaveBlueprint(PlotBlueprintRecord blueprint) => Blueprints[(blueprint.PlotId, blueprint.BlueprintId)] = blueprint;
    public PlotBlueprintRecord? FindBlueprint(string plotId, string blueprintId) => Blueprints.GetValueOrDefault((plotId, blueprintId));
    public void SaveRevision(PlotRevisionSnapshot snapshot) => Revisions[(snapshot.PlotId, snapshot.Revision)] = snapshot;
    public PlotRevisionSnapshot? FindRevision(string plotId, ulong revision) => Revisions.GetValueOrDefault((plotId, revision));
}
