#nullable enable
using System;
using System.Linq;
using SpacetimeDB;
using SpacetimeDB.Types;

/// <summary>
/// Additive in-game QA panel for the existing RiftWorld Game3D integration.
/// It reuses the existing player connection and RiftWorldAdminSession connection;
/// it never creates another DbConnection or subscription.
/// </summary>
public sealed class RiftWorldLiveQATool : EditorScript
{
    private enum Page { Overview, Mmo, PlotsTown, WorldStream }

    private FloatingPanel? _panel;
    private Page _page;
    private bool _allowLiveWrites;
    private string _abilityCode = "mend";
    private string _qaPlotId = "";
    private string _qaAuctionListingId = "";
    private string _lastAction = "Read-only mode. Run the scan before executing live tests.";

    private string _connectionResult = "NOT TESTED";
    private string _adminResult = "NOT TESTED";
    private string _combatResult = "NOT TESTED";
    private string _abilityResult = "NOT TESTED";
    private string _inventoryResult = "NOT TESTED";
    private string _riftResult = "NOT TESTED";
    private string _plotResult = "NOT TESTED";
    private string _townResult = "NOT TESTED";
    private string _worldStreamResult = "NOT TESTED";
    private string _unionResult = "NOT TESTED";
    private string _lastScan = "Never";

    public override void OnRegister(EditorApi editor)
    {
        _panel = editor.AddFloatingPanel("RIFTWORLD LIVE QA", DrawPanel, 650f, 760f);
        editor.AddToolbarButton("Rift QA", _ => TogglePanel());
        editor.AddCommand("RiftWorld QA - Show", _ => SetPanelVisible(true));
        editor.AddCommand("RiftWorld QA - Hide", _ => SetPanelVisible(false));
        editor.AddCommand("RiftWorld QA - Reset Layout", _ => _panel?.ResetLayout());
        editor.AddShortcut(KeyboardKey.F10, _ => TogglePanel(), name: "Toggle RiftWorld Live QA");
    }

    private void TogglePanel()
    {
        if (_panel is null) return;
        _panel.Visible = !_panel.Visible;
        _panel.SaveLayout();
    }

    private void SetPanelVisible(bool visible)
    {
        if (_panel is null) return;
        _panel.Visible = visible;
        _panel.SaveLayout();
    }

    private static RiftWorld.Net.NetClient? Player => RiftWorld.Net.NetClient.Current;

    private static DbConnection? PlayerConnection
    {
        get
        {
            var player = Player;
            if (player is null || !player.Ready) return null;
            return player.Conn;
        }
    }

    private static DbConnection? AdminConnection =>
        Game3D.RiftWorldAdminSession.Connection;

    private static DbConnection? ReadConnection
    {
        get
        {
            if (PlayerConnection is { } playerConnection) return playerConnection;
            if (Game3D.RiftWorldAdminSession.IsSubscribed && AdminConnection is { } adminConnection)
                return adminConnection;
            return null;
        }
    }

    private static string ShortIdentity(string? identity)
    {
        if (string.IsNullOrWhiteSpace(identity)) return "not assigned";
        return identity.Length <= 12 ? identity : "…" + identity.Substring(identity.Length - 12);
    }

    private void DrawPanel(PanelBuilder ui)
    {
        ui.Heading("RIFTWORLD • LIVE SYSTEM QA");
        ui.Dim("Production database: " + Game3D.RiftWorldAdminSession.DatabaseName);
        ui.Dim("Server: " + Game3D.RiftWorldAdminSession.ServerUri);

        var player = Player;
        ui.Label("Player connection: " + (player?.Status ?? "No NetClient instance"));
        ui.Label("Player identity: " + ShortIdentity(player?.Identity));
        ui.Label("Admin connection: " + Game3D.RiftWorldAdminSession.StatusText);
        ui.Label("Admin identity: " + ShortIdentity(Game3D.RiftWorldAdminSession.Identity));
        ui.Label("Admin permission (client identity check): " + (Game3D.RiftWorldAdminSession.CanAdmin ? "MATCHED" : "NOT AUTHORIZED / NOT READY"));

        ui.Separator();
        int selected = ui.Buttons("Overview", "MMO", "Plots + Town", "WorldStream");
        if (selected >= 0) _page = (Page)selected;

        if (_page == Page.Overview) DrawOverview(ui);
        else if (_page == Page.Mmo) DrawMmo(ui);
        else if (_page == Page.PlotsTown) DrawPlotsTown(ui);
        else DrawWorldStream(ui);

        ui.Separator();
        ui.Dim("Last action: " + _lastAction);
        ui.Dim("Last scan: " + _lastScan);
        ui.Dim("F10 toggles this panel. Tools menu: RiftWorld QA - Show.");
    }

    private void DrawOverview(PanelBuilder ui)
    {
        ui.Heading("READ-ONLY PRODUCTION VERIFICATION");
        ui.Dim("The scan reads subscribed client caches only. It does not change Maincloud data.");
        if (ui.Button("Run all read-only system checks")) RunReadOnlyScan();

        ui.Separator();
        ui.Label("Connection + subscriptions: " + _connectionResult);
        ui.Label("Administrator permissions: " + _adminResult);
        ui.Label("Combat data: " + _combatResult);
        ui.Label("Abilities data: " + _abilityResult);
        ui.Label("Inventory data: " + _inventoryResult);
        ui.Label("Rift + event data: " + _riftResult);
        ui.Label("WorldPlot data: " + _plotResult);
        ui.Label("Town + auction data: " + _townResult);
        ui.Label("WorldStream data: " + _worldStreamResult);
        ui.Label("C# union data: " + _unionResult);

        ui.Separator();
        ui.Heading("LIVE WRITE SAFETY");
        ui.Toggle("Enable live gameplay tests that write to Maincloud", ref _allowLiveWrites);
        ui.Dim("OFF = read-only. ON = actions below can affect your real character and production world.");
        ui.Dim("Attack consumes monster health. Learning abilities changes your character. Rift/plot/town actions create or change persistent server rows.");
        ui.Dim("QA plot and auction actions require IDs beginning with QA-. No delete or cleanup action is provided.");

        if (ui.Button("Verify server-side administrator permission")) VerifyServerAdminPermission();
        ui.Dim("A client-side identity match alone is not proof. The admin test is confirmed only when the server commits InitializeAdminEditor.");
        ui.Separator();
        ui.Heading("RECENT SERVER / ADMIN RESULTS");
        foreach (string line in Game3D.RiftWorldAdminSession.RecentLogs(6))
            ui.Dim(line);
    }

    private void DrawMmo(PanelBuilder ui)
    {
        var connection = ReadConnection;
        if (connection is null)
        {
            ui.Heading("MMO TESTS");
            ui.Dim("Waiting for an active subscribed player or admin connection.");
            return;
        }

        var alive = connection.Db.Monster.Iter().Where(m => m.IsAlive).OrderBy(m => m.Id).FirstOrDefault();
        ui.Heading("COMBAT");
        ui.Label("Monster rows: " + connection.Db.Monster.Count);
        ui.Label(alive is null ? "Living monster: none" : "First living monster: " + alive.Name + " | ID " + alive.Id + " | HP " + alive.Health + "/" + alive.MaxHealth);
        if (ui.Button("Attack first living monster")) AttackFirstLivingMonster();
        ui.Dim("This uses the logged-in player identity and changes the selected monster's live health.");

        ui.Separator();
        ui.Heading("ABILITIES");
        ui.Label("Ability definitions: " + connection.Db.AbilityDefinition.Count);
        ui.Label("Learned ability rows: " + connection.Db.PlayerAbility.Count);
        ui.Text("Ability code", ref _abilityCode);
        if (ui.Button("Learn this ability for my character")) LearnAbility();
        if (ui.Button("Cast this ability on the first living monster")) CastAbility();

        ui.Separator();
        ui.Heading("INVENTORY");
        ui.Label("Total inventory rows: " + connection.Db.InventoryItem.Count);
        var currentPlayer = Player;
        int ownedItems = currentPlayer is null
            ? 0
            : connection.Db.InventoryItem.Iter().Count(item => item.Owner.ToString() == currentPlayer.Identity);
        ui.Label("Items owned by this client identity: " + ownedItems);
        ui.Dim("The current reducer bindings contain no direct inventory-grant/create reducer. Inventory is verified by reading owned rows and observing loot after combat.");

        ui.Separator();
        ui.Heading("RIFTS + MMO EVENTS");
        ui.Label("Rift instances: " + connection.Db.RiftInstance.Count);
        ui.Label("MMO event rows: " + connection.Db.MmoEventLog.Count);
        if (ui.Button("Open demo rift (admin; writes to Maincloud)")) OpenDemoRift();
    }

    private void DrawPlotsTown(PanelBuilder ui)
    {
        var connection = ReadConnection;
        ui.Heading("WORLDPLOT");
        if (connection is null)
        {
            ui.Dim("Waiting for a subscribed connection.");
            return;
        }

        ui.Label("Parcels: " + connection.Db.WorldPlotParcel.Count);
        ui.Label("Objects: " + connection.Db.WorldPlotObject.Count);
        ui.Label("Collaborators: " + connection.Db.WorldPlotCollaborator.Count);
        ui.Label("Audit rows: " + connection.Db.WorldPlotAudit.Count);
        ui.Text("QA plot ID", ref _qaPlotId);

        if (ui.Button("Create isolated QA plot (admin)")) CreateQaPlot();
        if (ui.Button("Mark QA plot free for sale (admin)")) MarkQaPlotForSale();
        if (ui.Button("Purchase QA plot (player; intended price 0)")) PurchaseQaPlot();
        if (ui.Button("Place QA marker on my owned QA plot")) PlaceQaMarker();
        ui.Dim("QA plots use a unique QA scene and a QA- prefixed plot ID. These are persistent production test records.");

        ui.Separator();
        ui.Heading("TOWN + AUCTIONS");
        ui.Label("Town rows: " + connection.Db.WorldPlotTown.Count);
        ui.Label("NPC buyers: " + connection.Db.WorldPlotNpcBuyer.Count);
        ui.Label("Auction listings: " + connection.Db.WorldPlotTownAuctionListing.Count);
        ui.Label("Auction bids: " + connection.Db.WorldPlotTownAuctionBid.Count);
        if (ui.Button("Award 1 town XP to this QA plot")) AwardQaTownExperience();
        if (ui.Button("Seed NPC buyers (admin; persistent rows)")) SeedNpcBuyers();
        ui.Text("QA auction listing ID", ref _qaAuctionListingId);
        if (ui.Button("Run NPC auction for this QA listing")) RunQaNpcAuction();
        if (ui.Button("Place 1-gold bid on this QA listing")) PlaceQaBid();
        if (ui.Button("Settle this expired QA auction")) SettleQaAuction();
        ui.Dim("This binding set has no create-auction-listing reducer. Auction actions are limited to an existing QA-prefixed listing ID.");
    }

    private void DrawWorldStream(PanelBuilder ui)
    {
        var connection = ReadConnection;
        var player = Player;
        ui.Heading("WORLDSTREAM LIVE SYNCHRONIZATION");
        if (connection is null || player is null || string.IsNullOrWhiteSpace(player.Identity))
        {
            ui.Dim("Waiting for the player connection and identity.");
            return;
        }

        ui.Label("World players: " + connection.Db.@WorldStream.WorldPlayer.Count);
        ui.Label("World chunks: " + connection.Db.@WorldStream.WorldChunk.Count);
        ui.Label("World entities: " + connection.Db.@WorldStream.WorldEntity.Count);

        var ownPresence = connection.Db.@WorldStream.WorldPlayer.Iter()
            .FirstOrDefault(row => row.Identity.ToString() == player.Identity);
        if (ownPresence is null)
        {
            ui.Dim("Your WorldPlayer row is not present yet. Enter Play mode and let WorldStreamMultiplayerBridge publish your presence.");
        }
        else
        {
            ui.Label("Your presence: " + ownPresence.DisplayName + " | " + ownPresence.Scene);
            ui.Label("Chunk: " + ownPresence.ChunkX + ", " + ownPresence.ChunkY);
            ui.Label("Position: " + ownPresence.X + ", " + ownPresence.Y + ", " + ownPresence.Z + " | sequence " + ownPresence.Sequence);
            if (ui.Button("Resend my current WorldStream position")) ResendOwnPosition();
            if (ui.Button("Upsert my own WorldStream entity")) UpsertOwnEntity();
        }

        ui.Separator();
        ui.Dim("Movement synchronization is already driven by the existing WorldStreamMultiplayerBridge. Move your character in Play mode, then rerun the read-only scan to inspect the updated row.");
    }

    private void RunReadOnlyScan()
    {
        try
        {
            var player = Player;
            bool playerReady = player is { Ready: true, Conn: not null };
            bool adminSubscribed = Game3D.RiftWorldAdminSession.IsConnected && Game3D.RiftWorldAdminSession.IsSubscribed;
            var connection = ReadConnection;

            _connectionResult = connection is null
                ? "FAIL - no subscribed Game3D connection"
                : "PASS - cache accessible; player=" + (playerReady ? "ready" : "offline") + "; admin=" + (adminSubscribed ? "subscribed" : "offline");
            _adminResult = Game3D.RiftWorldAdminSession.CanAdmin
                ? "CLIENT IDENTITY MATCH - server commit still required"
                : "READ ONLY / NOT READY - check configured admin identity and token";

            if (connection is null)
            {
                _combatResult = _abilityResult = _inventoryResult = _riftResult = "NOT TESTED - no connection";
                _plotResult = _townResult = _worldStreamResult = _unionResult = "NOT TESTED - no connection";
                _lastScan = DateTime.Now.ToString("HH:mm:ss");
                _lastAction = "Read-only scan finished; no subscribed connection was available.";
                return;
            }

            int monsters = connection.Db.Monster.Count;
            int players = connection.Db.PlayerCharacter.Count;
            int alive = connection.Db.Monster.Iter().Count(m => m.IsAlive);
            int abilityDefinitions = connection.Db.AbilityDefinition.Count;
            int learnedAbilities = connection.Db.PlayerAbility.Count;
            int items = connection.Db.InventoryItem.Count;
            int rifts = connection.Db.RiftInstance.Count;
            int mmoEvents = connection.Db.MmoEventLog.Count;
            int parcels = connection.Db.WorldPlotParcel.Count;
            int objects = connection.Db.WorldPlotObject.Count;
            int collaborators = connection.Db.WorldPlotCollaborator.Count;
            int audits = connection.Db.WorldPlotAudit.Count;
            int towns = connection.Db.WorldPlotTown.Count;
            int buyers = connection.Db.WorldPlotNpcBuyer.Count;
            int listings = connection.Db.WorldPlotTownAuctionListing.Count;
            int bids = connection.Db.WorldPlotTownAuctionBid.Count;
            int streamPlayers = connection.Db.@WorldStream.WorldPlayer.Count;
            int chunks = connection.Db.@WorldStream.WorldChunk.Count;
            int entities = connection.Db.@WorldStream.WorldEntity.Count;
            int worldCommands = connection.Db.WorldCommandLog.Count;
            int diskShapes = connection.Db.DiskShape.Count;

            _combatResult = "DATA PASS - " + players + " players; " + monsters + " monsters; " + alive + " alive";
            _abilityResult = "DATA PASS - " + abilityDefinitions + " definitions; " + learnedAbilities + " learned rows";
            _inventoryResult = "DATA PASS - " + items + " inventory rows";
            _riftResult = "DATA PASS - " + rifts + " rifts; " + mmoEvents + " MMO events";
            _plotResult = "DATA PASS - " + parcels + " parcels; " + objects + " objects; " + collaborators + " collaborators; " + audits + " audits";
            _townResult = "DATA PASS - " + towns + " towns; " + buyers + " NPC buyers; " + listings + " listings; " + bids + " bids";
            _worldStreamResult = "DATA PASS - " + streamPlayers + " players; " + chunks + " chunks; " + entities + " entities";
            _unionResult = "TYPE PASS - " + typeof(MmoEventData).Name + ", " + typeof(WorldCommandData).Name + ", " + typeof(ShapeData).Name + "; decoded rows: " + mmoEvents + " events, " + worldCommands + " commands, " + diskShapes + " shapes";
            _lastScan = DateTime.Now.ToString("HH:mm:ss");
            _lastAction = "Read-only database cache scan completed. DATA PASS confirms rows are visible, not that every gameplay action has been executed.";
        }
        catch (Exception ex)
        {
            _connectionResult = "FAIL - " + ex.Message;
            _lastScan = DateTime.Now.ToString("HH:mm:ss");
            _lastAction = "Read-only scan failed: " + ex.Message;
        }
    }

    private bool RequireLiveWrites()
    {
        if (_allowLiveWrites) return true;
        _lastAction = "Blocked: first enable 'Enable live gameplay tests that write to Maincloud' on Overview.";
        return false;
    }

    private bool RequireQaPlotId()
    {
        if (!string.IsNullOrWhiteSpace(_qaPlotId) && _qaPlotId.StartsWith("QA-", StringComparison.OrdinalIgnoreCase))
            return true;
        _lastAction = "Blocked: use a QA- prefixed plot ID. Create a QA plot first.";
        return false;
    }

    private bool RequireQaListingId()
    {
        if (!string.IsNullOrWhiteSpace(_qaAuctionListingId) && _qaAuctionListingId.StartsWith("QA-", StringComparison.OrdinalIgnoreCase))
            return true;
        _lastAction = "Blocked: only QA- prefixed auction listings can be changed by this panel.";
        return false;
    }

    private void VerifyServerAdminPermission()
    {
        if (!RequireLiveWrites()) return;
        if (!Game3D.RiftWorldAdminSession.CanAdmin || AdminConnection is null)
        {
            _lastAction = "Admin test blocked: the shared admin connection is not ready or its configured identity does not match.";
            return;
        }
        try
        {
            AdminConnection.Reducers.InitializeAdminEditor();
            _lastAction = "InitializeAdminEditor sent. Server authorization is confirmed only if the existing admin log reports [COMMITTED] InitializeAdminEditor.";
        }
        catch (Exception ex) { _lastAction = "Admin test send failed: " + ex.Message; }
    }

    private void AttackFirstLivingMonster()
    {
        if (!RequireLiveWrites()) return;
        var connection = PlayerConnection;
        if (connection is null) { _lastAction = "Combat test blocked: player connection is not ready."; return; }
        try
        {
            var target = connection.Db.Monster.Iter().Where(m => m.IsAlive).OrderBy(m => m.Id).FirstOrDefault();
            if (target is null) { _lastAction = "No living monster found. Open a rift or spawn a wave first."; return; }
            connection.Reducers.AttackMonster(target.Id);
            _lastAction = "AttackMonster sent for " + target.Name + " (ID " + target.Id + "). Refresh the scan to inspect health/events/loot.";
        }
        catch (Exception ex) { _lastAction = "Combat reducer send failed: " + ex.Message; }
    }

    private void LearnAbility()
    {
        if (!RequireLiveWrites()) return;
        var connection = PlayerConnection;
        if (connection is null) { _lastAction = "Ability test blocked: player connection is not ready."; return; }
        if (string.IsNullOrWhiteSpace(_abilityCode)) { _lastAction = "Enter an ability code first."; return; }
        try
        {
            bool exists = connection.Db.AbilityDefinition.Iter().Any(a => string.Equals(a.Code, _abilityCode.Trim(), StringComparison.OrdinalIgnoreCase));
            if (!exists) { _lastAction = "Ability code not found in the subscribed AbilityDefinition table."; return; }
            connection.Reducers.LearnAbility(_abilityCode.Trim());
            _lastAction = "LearnAbility sent for '" + _abilityCode.Trim() + "'. Refresh to verify PlayerAbility.";
        }
        catch (Exception ex) { _lastAction = "LearnAbility send failed: " + ex.Message; }
    }

    private void CastAbility()
    {
        if (!RequireLiveWrites()) return;
        var connection = PlayerConnection;
        if (connection is null) { _lastAction = "Ability test blocked: player connection is not ready."; return; }
        if (string.IsNullOrWhiteSpace(_abilityCode)) { _lastAction = "Enter an ability code first."; return; }
        try
        {
            var target = connection.Db.Monster.Iter().Where(m => m.IsAlive).OrderBy(m => m.Id).FirstOrDefault();
            if (target is null) { _lastAction = "No living monster found for ability test."; return; }
            connection.Reducers.CastAbility(_abilityCode.Trim(), target.Id);
            _lastAction = "CastAbility sent: " + _abilityCode.Trim() + " -> monster " + target.Id + ". Refresh events and health to verify.";
        }
        catch (Exception ex) { _lastAction = "CastAbility send failed: " + ex.Message; }
    }

    private void OpenDemoRift()
    {
        if (!RequireLiveWrites()) return;
        if (!Game3D.RiftWorldAdminSession.CanAdmin || AdminConnection is null)
        { _lastAction = "OpenDemoRift blocked: admin connection is not authorized/ready."; return; }
        try
        {
            AdminConnection.Reducers.OpenDemoRift();
            _lastAction = "OpenDemoRift sent. Refresh to verify RiftInstance, Monster and MMO event rows.";
        }
        catch (Exception ex) { _lastAction = "OpenDemoRift send failed: " + ex.Message; }
    }

    private void CreateQaPlot()
    {
        if (!RequireLiveWrites()) return;
        if (!Game3D.RiftWorldAdminSession.CanAdmin || AdminConnection is null)
        { _lastAction = "CreateWorldPlot blocked: admin connection is not authorized/ready."; return; }
        try
        {
            string suffix = Guid.NewGuid().ToString("N").Substring(0, 8);
            _qaPlotId = "QA-PLOT-" + suffix;
            string sceneId = "QA-SANDBOX-" + suffix;
            AdminConnection.Reducers.CreateWorldPlot(
                _qaPlotId, sceneId,
                -20f, 0f, -20f,
                20f, 10f, 20f,
                0UL, 8U);
            AdminConnection.Reducers.AdminSetWorldPlot(_qaPlotId, true, false, 0UL);
            _lastAction = "CreateWorldPlot + AdminSetWorldPlot sent for " + _qaPlotId + " in isolated scene " + sceneId + ". Refresh before purchase.";
        }
        catch (Exception ex) { _lastAction = "QA plot creation send failed: " + ex.Message; }
    }

    private void MarkQaPlotForSale()
    {
        if (!RequireLiveWrites() || !RequireQaPlotId()) return;
        if (!Game3D.RiftWorldAdminSession.CanAdmin || AdminConnection is null)
        { _lastAction = "AdminSetWorldPlot blocked: admin connection is not authorized/ready."; return; }
        try
        {
            AdminConnection.Reducers.AdminSetWorldPlot(_qaPlotId.Trim(), true, false, 0UL);
            _lastAction = "AdminSetWorldPlot sent for " + _qaPlotId + " (for sale, unlocked, price 0).";
        }
        catch (Exception ex) { _lastAction = "Set QA plot for-sale failed: " + ex.Message; }
    }

    private void PurchaseQaPlot()
    {
        if (!RequireLiveWrites() || !RequireQaPlotId()) return;
        var connection = PlayerConnection;
        if (connection is null) { _lastAction = "Purchase test blocked: player connection is not ready."; return; }
        try
        {
            connection.Reducers.PurchaseWorldPlot(_qaPlotId.Trim());
            _lastAction = "PurchaseWorldPlot sent for " + _qaPlotId + ". It is configured at 0 gold; refresh and verify ownership.";
        }
        catch (Exception ex) { _lastAction = "PurchaseWorldPlot send failed: " + ex.Message; }
    }

    private void PlaceQaMarker()
    {
        if (!RequireLiveWrites() || !RequireQaPlotId()) return;
        var connection = PlayerConnection;
        var player = Player;
        if (connection is null || player is null) { _lastAction = "Object test blocked: player connection is not ready."; return; }
        try
        {
            var parcel = connection.Db.WorldPlotParcel.Iter().FirstOrDefault(p => p.PlotId == _qaPlotId.Trim());
            if (parcel is null || !parcel.Owned || parcel.Owner.ToString() != player.Identity)
            { _lastAction = "Object test blocked: this character does not yet own the QA plot. Purchase it first, then refresh."; return; }
            string objectId = "QA-OBJECT-" + Guid.NewGuid().ToString("N").Substring(0, 8);
            connection.Reducers.UpsertWorldPlotObject(
                _qaPlotId.Trim(), objectId, "qa_marker",
                0f, 0f, 0f,
                0f, 0f, 0f,
                1f, 1f, 1f,
                "{}", 0UL);
            _lastAction = "UpsertWorldPlotObject sent for " + objectId + ". Refresh WorldPlot object count to verify.";
        }
        catch (Exception ex) { _lastAction = "QA marker send failed: " + ex.Message; }
    }

    private void AwardQaTownExperience()
    {
        if (!RequireLiveWrites() || !RequireQaPlotId()) return;
        if (!Game3D.RiftWorldAdminSession.CanAdmin || AdminConnection is null)
        { _lastAction = "Town XP test blocked: admin connection is not authorized/ready."; return; }
        try
        {
            bool townExists = AdminConnection.Db.WorldPlotTown.Iter().Any(t => t.PlotId == _qaPlotId.Trim());
            if (!townExists) { _lastAction = "No WorldPlotTown row exists for this QA plot yet. Create/build its town first."; return; }
            AdminConnection.Reducers.AwardWorldPlotTownExperience(_qaPlotId.Trim(), 1U);
            _lastAction = "AwardWorldPlotTownExperience sent for " + _qaPlotId + " (+1 XP). Refresh town level/experience.";
        }
        catch (Exception ex) { _lastAction = "Town XP send failed: " + ex.Message; }
    }

    private void SeedNpcBuyers()
    {
        if (!RequireLiveWrites()) return;
        if (!Game3D.RiftWorldAdminSession.CanAdmin || AdminConnection is null)
        { _lastAction = "NPC buyer seed blocked: admin connection is not authorized/ready."; return; }
        try
        {
            AdminConnection.Reducers.SeedWorldPlotNpcBuyers();
            _lastAction = "SeedWorldPlotNpcBuyers sent. Refresh the NPC buyer count.";
        }
        catch (Exception ex) { _lastAction = "NPC buyer seed failed: " + ex.Message; }
    }

    private void RunQaNpcAuction()
    {
        if (!RequireLiveWrites() || !RequireQaListingId()) return;
        if (!Game3D.RiftWorldAdminSession.CanAdmin || AdminConnection is null)
        { _lastAction = "NPC auction test blocked: admin connection is not authorized/ready."; return; }
        try
        {
            AdminConnection.Reducers.RunWorldPlotTownNpcAuction(_qaAuctionListingId.Trim());
            _lastAction = "RunWorldPlotTownNpcAuction sent for " + _qaAuctionListingId + ". Refresh auction bids.";
        }
        catch (Exception ex) { _lastAction = "NPC auction send failed: " + ex.Message; }
    }

    private void PlaceQaBid()
    {
        if (!RequireLiveWrites() || !RequireQaListingId()) return;
        var connection = PlayerConnection;
        if (connection is null) { _lastAction = "Bid test blocked: player connection is not ready."; return; }
        try
        {
            connection.Reducers.PlaceWorldPlotTownBid(_qaAuctionListingId.Trim(), 1UL);
            _lastAction = "PlaceWorldPlotTownBid sent for " + _qaAuctionListingId + " (1 gold).";
        }
        catch (Exception ex) { _lastAction = "QA bid send failed: " + ex.Message; }
    }

    private void SettleQaAuction()
    {
        if (!RequireLiveWrites() || !RequireQaListingId()) return;
        if (!Game3D.RiftWorldAdminSession.CanAdmin || AdminConnection is null)
        { _lastAction = "Auction settlement blocked: admin connection is not authorized/ready."; return; }
        try
        {
            AdminConnection.Reducers.SettleExpiredWorldPlotTownAuction(_qaAuctionListingId.Trim());
            _lastAction = "SettleExpiredWorldPlotTownAuction sent for " + _qaAuctionListingId + ". It will only settle if the listing is expired.";
        }
        catch (Exception ex) { _lastAction = "QA auction settlement send failed: " + ex.Message; }
    }

    private void ResendOwnPosition()
    {
        if (!RequireLiveWrites()) return;
        var connection = PlayerConnection;
        var player = Player;
        if (connection is null || player is null) { _lastAction = "WorldStream test blocked: player connection is not ready."; return; }
        try
        {
            var row = connection.Db.@WorldStream.WorldPlayer.Iter()
                .FirstOrDefault(p => p.Identity.ToString() == player.Identity);
            if (row is null) { _lastAction = "No WorldPlayer row for this identity. Enter Play mode and let the existing bridge join first."; return; }
            connection.Reducers.@WorldStream.UpdateMyPosition(
                row.Scene, row.ChunkX, row.ChunkY,
                row.X, row.Y, row.Z, row.Yaw, row.Sequence + 1UL);
            _lastAction = "WorldStream.UpdateMyPosition sent with your current saved position and next sequence number.";
        }
        catch (Exception ex) { _lastAction = "WorldStream position test failed: " + ex.Message; }
    }

    private void UpsertOwnEntity()
    {
        if (!RequireLiveWrites()) return;
        var connection = PlayerConnection;
        var player = Player;
        if (connection is null || player is null) { _lastAction = "WorldStream test blocked: player connection is not ready."; return; }
        try
        {
            var row = connection.Db.@WorldStream.WorldPlayer.Iter()
                .FirstOrDefault(p => p.Identity.ToString() == player.Identity);
            if (row is null) { _lastAction = "No WorldPlayer row for this identity. Enter Play mode and let the existing bridge join first."; return; }
            connection.Reducers.@WorldStream.UpsertMyEntity(
                player.WorldStreamPlayerEntityId,
                row.Scene, row.ChunkX, row.ChunkY,
                "player", "Cylinder",
                row.X, row.Y, row.Z, row.Yaw, "{}");
            _lastAction = "WorldStream.UpsertMyEntity sent for this identity's own player entity.";
        }
        catch (Exception ex) { _lastAction = "WorldStream entity test failed: " + ex.Message; }
    }
}
