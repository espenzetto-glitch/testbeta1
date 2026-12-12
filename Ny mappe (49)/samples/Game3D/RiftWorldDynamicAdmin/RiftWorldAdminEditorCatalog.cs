#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Game3D.RiftWorldDynamicAdmin;

public sealed record AdminEditorActionDescriptor(
    string ActionId,
    string Label,
    string Description,
    bool RequiresConfirmation,
    string RequiredPermission);

public sealed record AdminEditorDescriptor(
    string Id,
    string Title,
    string Group,
    string Description,
    int SortOrder,
    IReadOnlyList<AdminEditorActionDescriptor> Actions);

/// <summary>Local allow-list of sub-editors. Server manifests may order/enable these,
/// but cannot introduce executable code or arbitrary views.</summary>
public static class RiftWorldAdminEditorCatalog
{
    private static AdminEditorActionDescriptor A(string id, string label, string description,
        bool confirm = false, string permission = "admin")
        => new(id, label, description, confirm, permission);

    private static readonly AdminEditorDescriptor[] BuiltIns =
    [
        new("overview", "Overview", "Workspace", "Connection health, recent activity and shared system status.", 0,
            [A("refresh", "Refresh overview", "Reload the shared status projection.", permission: "admin.read")]),
        new("players", "Players & Characters", "Gameplay", "Player identity, character profile, levels, XP and balances.", 10,
            [A("inspect-player", "Inspect player", "Load a player profile.", permission: "players.read")]),
        new("world-rules", "World Rules", "Gameplay", "World rules, waves, bosses, respawn and damage settings.", 20,
            [A("apply-world-rules", "Apply world rules", "Submit one validated world-rules update.", true, "world.rules.write"), A("spawn-wave", "Spawn extra wave", "Request an additional wave.", true, "world.spawn")]),
        new("abilities", "Abilities", "Gameplay", "Ability definitions, player unlocks and ability enablement.", 30,
            [A("toggle-ability", "Enable / disable ability", "Change an ability's enabled state.", true, "abilities.write")]),
        new("world-plots", "Plots & Ownership", "World", "Plot ownership, parcel data, collaborators and plot objects.", 40,
            [A("inspect-plot", "Inspect plot", "Load plot state.", permission: "plots.read"), A("update-plot-access", "Update plot access", "Change an owner's permission for a plot.", true, "plots.permissions.write")]),
        new("gate", "Gate & Admission", "World", "Gate policies, admission rules, invitations and membership.", 50,
            [A("upsert-gate-rule", "Save gate rule", "Create or update a gate admission rule.", true, "gate.rules.write")]),
        new("town-economy", "Town Economy", "World", "Town progression, player bids, NPC buyers and auction settlement.", 60,
            [
                A("place-bid", "Place player bid", "Submit a bid through the existing player connection.", true, "economy.bid"),
                A("seed-buyers", "Seed NPC buyers", "Create NPC buyer rows using the server reducer.", true, "economy.admin"),
                A("run-npc-auction", "Run NPC auction", "Run the server-side NPC auction for a listing.", true, "economy.admin"),
                A("settle-auction", "Settle auction", "Settle an expired auction using the server reducer.", true, "economy.admin"),
                A("process-auction-tick", "Process auction tick", "Run the existing auction tick reducer.", true, "economy.admin")
            ]),
        new("worldstream", "WorldStream", "World", "World chunks, entities, players and stream administration.", 70,
            [A("inspect-region", "Inspect region", "Load the current region projection.", permission: "worldstream.read")]),
        new("diskshape", "DiskShape", "World", "Persisted shape data and shape-source links.", 80,
            [A("inspect-shape", "Inspect shape", "Load a persisted shape.", permission: "diskshape.read")]),
        new("dungeons", "Dungeons", "World", "Dungeon instances, encounters, objectives and target configuration.", 90,
            [A("configure-dungeon", "Configure dungeon", "Submit dungeon configuration.", true, "dungeons.write")]),
        new("world3d", "World3D & Scenes", "Systems", "Scene documents, chunked upload sessions and World3D synchronization. The existing Legacy Studio retains the full begin / chunk / commit uploader.", 100,
            [A("open-legacy-uploader", "Open existing scene uploader", "Use the existing chunked scene-save workflow.", false, "world3d.write")]),
        new("async-idc", "Async IDC", "Systems", "Outbox events, receiver targets and failures. The current supplied schema exposes publishing but not an event-replay reducer.", 110,
            [A("publish-event", "Publish async event", "Publish through the existing root reducer.", true, "asyncidc.publish")]),
        new("multiplayer", "Multiplayer", "Gameplay", "Online roster, player presence and multiplayer diagnostics.", 120,
            [A("refresh-roster", "Refresh roster", "Refresh the online player projection.", permission: "players.read")]),
        new("activity", "Activity & Logs", "Systems", "Administrative activity, reducer outcomes and audit history.", 130,
            [A("load-activity", "Load activity", "Load recent administrative activity.", permission: "admin.audit.read")]),
        new("modules", "Modules", "Workspace", "Enable, disable and order locally installed Admin Studio modules.", 140,
            [A("set-module-enabled", "Enable / disable module", "Change a module's enabled state.", true, "admin.modules.write")])
    ];

    public static IReadOnlyList<AdminEditorDescriptor> All { get; }
        = Array.AsReadOnly(BuiltIns.OrderBy(x => x.SortOrder).ToArray());

    public static bool TryGet(string editorId, out AdminEditorDescriptor descriptor)
    {
        descriptor = BuiltIns.FirstOrDefault(x => string.Equals(x.Id, editorId, StringComparison.OrdinalIgnoreCase))!;
        return descriptor is not null;
    }
}
