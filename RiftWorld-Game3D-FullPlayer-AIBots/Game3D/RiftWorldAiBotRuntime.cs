// RIFTWORLD_GAME3D_FULL_PLAYER_AI_BOTS_V1
// Additive runtime for real Game3D clients. It deliberately uses the existing
// NetClient, RiftWorldCommandBus, WorldStream, ScenePortal and Game3D player.
// No second SpacetimeDB connection and no synthetic player/occupant rows.
#nullable enable
using System;
using System.Linq;
using System.Reflection;
using RiftWorld.Net;
using Raylib_cs;
using SharpEngine.Graphics3D;
using SpacetimeDB;
using SpacetimeDB.Types;

namespace Game3D;

public sealed class RiftWorldAiBotRuntime
{
    private readonly bool _enabled;
    private readonly bool _createTestPortal;
    private readonly string _plotId;
    private readonly string _botName;
    private readonly int _slot;
    private DbConnection? _callbackConnection;
    private bool _enterRequested;
    private long _lastEnterRequestAt;
    private long _lastLogAt;
    private long _lastGateAttemptAt;
    private long _gateStartedAt;
    private string _activeRequestId = string.Empty;
    private string _activeGatePlotId = string.Empty;
    private bool _legacyGateDone;
    private bool _legacyGateApproved;
    private string _legacyGateMessage = string.Empty;
    private bool _policyGateDone;
    private bool _policyGateApproved;
    private string _policyGateMessage = string.Empty;
    private string _lastScene = string.Empty;
    private string _entryScene = string.Empty;
    private string _insideAccessRequestId = string.Empty;
    private long _nextInsideAccessCheckAt;
    private long _lastInsideCheckRequestedAt;
    private string _lastTargetMessage = string.Empty;
    private long _nextWaypointAt;
    private int _waypointIndex;
    private float _waypointX;
    private float _waypointZ;
    private bool _waypointActive;
    private bool _gateLoadIssued;

    public RiftWorldAiBotRuntime()
    {
        _enabled = string.Equals(Environment.GetEnvironmentVariable("RIFTWORLD_AI_BOT"), "1", StringComparison.OrdinalIgnoreCase);
        _createTestPortal = string.Equals(Environment.GetEnvironmentVariable("RIFTWORLD_AI_CREATE_TEST_PORTAL"), "1", StringComparison.OrdinalIgnoreCase);
        _plotId = (Environment.GetEnvironmentVariable("RIFTWORLD_AI_PLOT_ID") ?? string.Empty).Trim();
        _botName = (Environment.GetEnvironmentVariable("RIFTWORLD_AI_BOT_NAME") ?? ("RiftBot-" + NetClient.Profile)).Trim();
        _slot = ReadIntEnvironment("RIFTWORLD_SHARED_SPAWN_SLOT", 0);
        if (_enabled)
            Console.WriteLine($"[RIFTWORLD AI BOT] Enabled: name={_botName}, profile={NetClient.Profile}, plot={_plotId}, spawnSlot={_slot}");
    }

    public void Tick(World world, NetClient net, string currentScene)
    {
        if (world is null || net is null || (!_enabled && !_createTestPortal))
            return;

        if (string.IsNullOrWhiteSpace(_plotId))
        {
            LogThrottled("[RIFTWORLD AI BOT] RIFTWORLD_AI_PLOT_ID is empty; bot is idle.");
            DisablePlayerAi();
            return;
        }

        if (!net.Ready || net.Conn is null)
        {
            DisablePlayerAi();
            _callbackConnection = null;
            _enterRequested = false;
            LogThrottled("[RIFTWORLD AI BOT] Waiting for the normal Game3D player connection...");
            return;
        }

        AttachReducerCallbacks(net.Conn);
        PlayerCharacter? character = net.Me();
        if (character is null)
        {
            DisablePlayerAi();
            long now = Environment.TickCount64;
            if (_enabled && (!_enterRequested || now - _lastEnterRequestAt >= 8000))
            {
                _lastEnterRequestAt = now;
                _enterRequested = true;
                Console.WriteLine($"[RIFTWORLD AI BOT] Entering world using the normal PlayerEnterWorldCommand: {_botName} / Mage");
                net.Enter(_botName);
            }
            return;
        }
        _enterRequested = false;

        WorldPlotParcel? plot = net.Conn.Db.WorldPlotParcel.Iter()
            .FirstOrDefault(p => string.Equals(p.PlotId, _plotId, StringComparison.Ordinal));
        if (plot is null)
        {
            DisablePlayerAi();
            LogThrottled($"[RIFTWORLD AI BOT] Plot '{_plotId}' is not present in the subscribed WorldPlotParcel table.");
            return;
        }

        if (!plot.Owned)
        {
            DisablePlayerAi();
            LogThrottled($"[RIFTWORLD AI BOT] Plot '{_plotId}' is not owned yet. Waiting rather than bypassing plot access.");
            return;
        }

        if (SameScene(currentScene, plot.SceneId))
        {
            _lastScene = currentScene;
            _gateLoadIssued = false;
            ClearGateRequest();
            if (_enabled) MoveInsidePlot(plot, world, net);
            else DisablePlayerAi();
            return;
        }

        _lastScene = currentScene;
        if (string.IsNullOrWhiteSpace(_entryScene))
            _entryScene = currentScene;
        EnsureTestPortal(world, plot);
        if (!_enabled)
        {
            DisablePlayerAi();
            return;
        }
        if (_gateLoadIssued)
        {
            // Wait for SceneManager to finish loading the admitted plot scene.
            DisablePlayerAi();
            LogThrottled($"[RIFTWORLD AI BOT] Server approved {_plotId}; waiting for scene '{plot.SceneId}' to load.");
            return;
        }

        GameObject? portal = FindGatePortal(world, _plotId);
        if (portal is null)
        {
            DisablePlayerAi();
            LogThrottled($"[RIFTWORLD AI BOT] No ScenePortal with GatePlotId='{_plotId}' is loaded in scene '{currentScene}'. Add/use the same gate portal as human players; the bot will not teleport or bypass it.");
            return;
        }

        GameObject? playerObject = FindLocalPlayer(world);
        if (playerObject is null)
        {
            DisablePlayerAi();
            LogThrottled("[RIFTWORLD AI BOT] Waiting for the normal PlayerController object to spawn in Game3D.");
            return;
        }

        System.Numerics.Vector3 playerPosition = playerObject.Transform.Position;
        System.Numerics.Vector3 portalPosition = portal.Transform.Position;
        float dx = portalPosition.X - playerPosition.X;
        float dz = portalPosition.Z - playerPosition.Z;
        float distanceSquared = dx * dx + dz * dz;
        if (distanceSquared > 2.4f * 2.4f)
        {
            SetPlayerAiTarget(portalPosition.X, portalPosition.Z, true);
            LogTarget($"[RIFTWORLD AI BOT] Walking to plot gate '{_plotId}' at ({portalPosition.X:0.0}, {portalPosition.Z:0.0}).");
            return;
        }

        DisablePlayerAi();
        BeginOrPollGateAdmission(net, plot);
    }


    private void EnsureTestPortal(World world, WorldPlotParcel plot)
    {
        if (!_createTestPortal || FindGatePortal(world, plot.PlotId) is not null)
            return;

        GameObject? playerObject = FindLocalPlayer(world);
        if (playerObject is null)
            return;

        float yawRadians = playerObject.Transform.EulerAngles.Y * MathF.PI / 180f;
        float sharedOffset = string.Equals(Environment.GetEnvironmentVariable("RIFTWORLD_SHARED_SPAWN"), "1", StringComparison.OrdinalIgnoreCase)
            ? _slot * 1.5f
            : 0f;
        var playerPosition = playerObject.Transform.Position;
        var portalPosition = new System.Numerics.Vector3(
            playerPosition.X - sharedOffset + MathF.Sin(yawRadians) * 8f,
            playerPosition.Y + 1.0f,
            playerPosition.Z - MathF.Cos(yawRadians) * 8f);

        GameObject portalObject = world.CreatePrimitive("Cube", new Color(70, 145, 225, 255), portalPosition);
        portalObject.Name = "RiftWorld Test Gate - " + plot.PlotId;
        portalObject.Transform.Scale = new System.Numerics.Vector3(1.6f, 3.2f, 0.3f);
        portalObject.AddComponent(new ScenePortal
        {
            TargetScene = plot.SceneId,
            Mode = "Load",
            Radius = 8f,
            RequireInteract = true,
            InteractKey = "E",
            Prompt = "RiftWorld Gate - press E to enter " + plot.PlotId,
            ShowDebug = true,
            GatePlotId = plot.PlotId,
            AnimateGateOnApproval = true
        });
        Console.WriteLine($"[RIFTWORLD AI BOT] Created a local test gate portal for {plot.PlotId} in scene '{SceneManager.CurrentName}'. The human owner client should run with RIFTWORLD_AI_CREATE_TEST_PORTAL=1 too, so it renders the same portal.");
    }

    private void AttachReducerCallbacks(DbConnection connection)
    {
        if (ReferenceEquals(_callbackConnection, connection))
            return;
        _callbackConnection = connection;
        connection.Reducers.OnRequestWorldPlotGateEntry += (context, plotId) =>
        {
            if (!ReferenceEquals(_callbackConnection, connection) ||
                !string.Equals(plotId, _activeGatePlotId, StringComparison.Ordinal))
                return;

            _legacyGateDone = true;
            if (context.Event.Status is Status.Committed)
            {
                _legacyGateApproved = true;
                _legacyGateMessage = "Existing Gate Monitor rules approved.";
            }
            else if (context.Event.Status is Status.Failed(var reason))
            {
                _legacyGateApproved = false;
                _legacyGateMessage = reason?.ToString() ?? "Existing Gate Monitor rules denied entry.";
            }
            else
            {
                _legacyGateApproved = false;
                _legacyGateMessage = "The legacy gate check did not confirm approval.";
            }
        };
        ClearGateRequest();
    }

    private void BeginOrPollGateAdmission(NetClient net, WorldPlotParcel plot)
    {
        if (net.Conn is null)
            return;

        long now = Environment.TickCount64;
        if (string.IsNullOrEmpty(_activeRequestId))
        {
            if (now - _lastGateAttemptAt < 15000)
                return;

            _lastGateAttemptAt = now;
            _gateStartedAt = now;
            _activeRequestId = Guid.NewGuid().ToString("N");
            _activeGatePlotId = _plotId;
            _legacyGateDone = false;
            _legacyGateApproved = false;
            _legacyGateMessage = string.Empty;
            _policyGateDone = false;
            _policyGateApproved = false;
            _policyGateMessage = string.Empty;

            RiftWorldCommandResult legacy = RiftWorldCommandBus.Dispatch(new WorldPlotGateAdmissionCommand(_plotId));
            if (!legacy.Accepted)
            {
                _legacyGateDone = true;
                _legacyGateApproved = false;
                _legacyGateMessage = legacy.Message;
            }

            RiftWorldCommandResult policy = RiftWorldCommandBus.Dispatch(
                new WorldPlotGatePolicyAdmissionCommand(_plotId, _activeRequestId));
            if (!policy.Accepted)
            {
                _policyGateDone = true;
                _policyGateApproved = false;
                _policyGateMessage = policy.Message;
            }

            Console.WriteLine($"[RIFTWORLD AI BOT] Gate admission requested through both existing server checks: plot={_plotId}, request={_activeRequestId}");
        }

        ReadPolicyResult(net.Conn);
        if ((_legacyGateDone && !_legacyGateApproved) || (_policyGateDone && !_policyGateApproved))
        {
            string reason = !_legacyGateApproved && _legacyGateDone ? _legacyGateMessage : _policyGateMessage;
            Console.WriteLine($"[RIFTWORLD AI BOT] GATE DENIED for {_plotId}: {reason}. Will wait before trying again; no scene was loaded.");
            ClearGateRequest();
            return;
        }

        if (_legacyGateDone && _policyGateDone && _legacyGateApproved && _policyGateApproved)
        {
            string sceneId = plot.SceneId;
            bool sceneExists = SceneManager.Exists(sceneId);
            bool sceneInBuild = SceneManager.BuildScenes.Any(s => SameScene(s, sceneId));
            if (!sceneExists || !sceneInBuild)
            {
                Console.Error.WriteLine($"[RIFTWORLD AI BOT] Server approved the gate, but scene '{sceneId}' is not available in this Game3D build. No teleport was attempted.");
                ClearGateRequest();
                return;
            }

            // This is the same approval grant + SceneManager scene transition used
            // by the regular Game3D player flow, and only after BOTH server checks.
            if (!ScenePortal.GrantServerApproval(_plotId, sceneId))
            {
                Console.Error.WriteLine($"[RIFTWORLD AI BOT] Server approved the request, but the engine refused to register the one-time scene approval for '{sceneId}'.");
                ClearGateRequest();
                return;
            }
            _gateLoadIssued = true;
            Console.WriteLine($"[RIFTWORLD AI BOT] BOTH gate checks approved. Loading plot scene '{sceneId}'.");
            SceneManager.LoadScene(sceneId);
            return;
        }

        if (now - _gateStartedAt > 12000)
        {
            Console.WriteLine($"[RIFTWORLD AI BOT] Gate admission timed out for {_plotId}; no scene was loaded.");
            ClearGateRequest();
        }
    }

    private void ReadPolicyResult(DbConnection connection)
    {
        if (_policyGateDone || string.IsNullOrEmpty(_activeRequestId))
            return;

        var result = connection.Db.WorldPlotGateAdmissionResult.Iter()
            .FirstOrDefault(row => string.Equals(row.RequestId, _activeRequestId, StringComparison.Ordinal));
        if (result is null || string.IsNullOrEmpty(result.RequestId))
            return;

        _policyGateDone = true;
        _policyGateApproved = result.Approved;
        _policyGateMessage = result.Message ?? string.Empty;
    }

    private void MoveInsidePlot(WorldPlotParcel plot, World world, NetClient net)
    {
        GameObject? playerObject = FindLocalPlayer(world);
        if (playerObject is null)
        {
            DisablePlayerAi();
            LogThrottled("[RIFTWORLD AI BOT] In the plot scene but waiting for the PlayerController object.");
            return;
        }

        long now = Environment.TickCount64;
        if (net.Conn is not null && !string.IsNullOrEmpty(_insideAccessRequestId))
        {
            var accessResult = net.Conn.Db.WorldPlotGateAdmissionResult.Iter()
                .FirstOrDefault(row => string.Equals(row.RequestId, _insideAccessRequestId, StringComparison.Ordinal));
            if (accessResult is not null && !string.IsNullOrEmpty(accessResult.RequestId))
            {
                _insideAccessRequestId = string.Empty;
                _nextInsideAccessCheckAt = now + 15000;
                if (!accessResult.Approved)
                {
                    DisablePlayerAi();
                    string reason = accessResult.Message ?? "Plot access was revoked by the server.";
                    Console.WriteLine($"[RIFTWORLD AI BOT] Owner/access policy changed while inside '{_plotId}': {reason}. The server does not eject occupants; this bot is voluntarily leaving and will request entry again.");
                    string exitScene = string.IsNullOrWhiteSpace(_entryScene) ? "" : _entryScene;
                    if (exitScene.Length > 0 && SceneManager.Exists(exitScene) && SceneManager.BuildScenes.Any(s => SameScene(s, exitScene)))
                    {
                        _waypointActive = false;
                        SceneManager.LoadScene(exitScene);
                    }
                    else
                    {
                        LogThrottled("[RIFTWORLD AI BOT] Access was revoked, but the original entry scene is not available in Build Settings; the bot cannot perform its voluntary exit.");
                    }
                    return;
                }
            }
            else if (now - _lastInsideCheckRequestedAt > 12000)
            {
                _insideAccessRequestId = string.Empty;
                _nextInsideAccessCheckAt = now + 5000;
                LogThrottled("[RIFTWORLD AI BOT] Timed out waiting for the periodic owner-access check; will retry.");
            }
        }
        if (net.Conn is not null && string.IsNullOrEmpty(_insideAccessRequestId) && now >= _nextInsideAccessCheckAt)
        {
            _insideAccessRequestId = Guid.NewGuid().ToString("N");
            _lastInsideCheckRequestedAt = now;
            RiftWorldCommandResult recheck = RiftWorldCommandBus.Dispatch(
                new WorldPlotGatePolicyAdmissionCommand(_plotId, _insideAccessRequestId));
            if (!recheck.Accepted)
            {
                _insideAccessRequestId = string.Empty;
                _nextInsideAccessCheckAt = now + 5000;
                LogThrottled("[RIFTWORLD AI BOT] Could not queue the periodic owner-access check: " + recheck.Message);
            }
        }

        float marginX = MathF.Min(1.0f, MathF.Max(0.1f, (plot.MaxX - plot.MinX) * 0.15f));
        float marginZ = MathF.Min(1.0f, MathF.Max(0.1f, (plot.MaxZ - plot.MinZ) * 0.15f));
        float minX = plot.MinX + marginX;
        float maxX = plot.MaxX - marginX;
        float minZ = plot.MinZ + marginZ;
        float maxZ = plot.MaxZ - marginZ;
        if (maxX < minX) minX = maxX = (plot.MinX + plot.MaxX) * 0.5f;
        if (maxZ < minZ) minZ = maxZ = (plot.MinZ + plot.MaxZ) * 0.5f;

        float waypointDx = _waypointX - playerObject.Transform.Position.X;
        float waypointDz = _waypointZ - playerObject.Transform.Position.Z;
        bool reachedWaypoint = _waypointActive && (waypointDx * waypointDx + waypointDz * waypointDz) <= 1.3f * 1.3f;
        bool waypointExpired = _waypointActive && now >= _nextWaypointAt;
        if (!_waypointActive || reachedWaypoint || waypointExpired)
        {
            _waypointIndex++;
            int pattern = (_slot + _waypointIndex) % 4;
            (_waypointX, _waypointZ) = pattern switch
            {
                0 => (minX, minZ),
                1 => (maxX, minZ),
                2 => (maxX, maxZ),
                _ => (minX, maxZ)
            };
            _waypointActive = true;
            _nextWaypointAt = now + 30000;
            LogTarget($"[RIFTWORLD AI BOT] Inside '{_plotId}', patrolling waypoint {_waypointIndex}.");
        }
        SetPlayerAiTarget(_waypointX, _waypointZ, true);

        // Owner presence is not spoofed here. The regular Game3D WorldStream bridge
        // publishes this PlayerController's real transform; the existing connection
        // hub heartbeat asks the server to derive occupant status from that row.
    }

    private static GameObject? FindLocalPlayer(World world)
        => world.Objects.FirstOrDefault(go =>
            !go.Destroyed &&
            string.Equals(go.Name, "Player", StringComparison.OrdinalIgnoreCase) &&
            go.Components.Any(component => string.Equals(component.GetType().Name, "PlayerController", StringComparison.Ordinal)));

    private static GameObject? FindGatePortal(World world, string plotId)
    {
        foreach (GameObject gameObject in world.Objects)
        {
            if (gameObject.Destroyed)
                continue;
            foreach (object component in gameObject.Components)
            {
                Type type = component.GetType();
                if (!string.Equals(type.Name, "ScenePortal", StringComparison.OrdinalIgnoreCase))
                    continue;
                string gatePlotId = ReadStringMember(component, "GatePlotId");
                if (string.Equals(gatePlotId, plotId, StringComparison.Ordinal))
                    return gameObject;
            }
        }
        return null;
    }

    private static string ReadStringMember(object instance, string name)
    {
        Type type = instance.GetType();
        object? value = type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance)?.GetValue(instance)
            ?? type.GetField(name, BindingFlags.Public | BindingFlags.Instance)?.GetValue(instance);
        return Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
    }

    private static bool SameScene(string left, string right)
        => string.Equals(SceneManager.NameOf(left ?? string.Empty), SceneManager.NameOf(right ?? string.Empty), StringComparison.OrdinalIgnoreCase);

    private static void SetPlayerAiTarget(float x, float z, bool active)
    {
        Type? controller = SharpEngine.Graphics3D.Scripting.ScriptManager.Types.FirstOrDefault(t => string.Equals(t.Name, "PlayerController", StringComparison.Ordinal));
        if (controller is null)
            return;
        SetStatic(controller, "RiftWorldAiEnabled", true);
        SetStatic(controller, "RiftWorldAiTargetX", x);
        SetStatic(controller, "RiftWorldAiTargetZ", z);
        SetStatic(controller, "RiftWorldAiTargetActive", active);
    }

    private static void DisablePlayerAi()
    {
        Type? controller = SharpEngine.Graphics3D.Scripting.ScriptManager.Types.FirstOrDefault(t => string.Equals(t.Name, "PlayerController", StringComparison.Ordinal));
        if (controller is null)
            return;
        SetStatic(controller, "RiftWorldAiTargetActive", false);
        SetStatic(controller, "RiftWorldAiEnabled", false);
    }

    private static void SetStatic(Type type, string propertyName, object value)
    {
        try
        {
            PropertyInfo? property = type.GetProperty(propertyName, BindingFlags.Public | BindingFlags.Static);
            if (property?.CanWrite == true)
            {
                object converted = Convert.ChangeType(value, Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType,
                    System.Globalization.CultureInfo.InvariantCulture);
                property.SetValue(null, converted);
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[RIFTWORLD AI BOT] Could not set PlayerController.{propertyName}: {ex.GetBaseException().Message}");
        }
    }

    private void ClearGateRequest()
    {
        _activeRequestId = string.Empty;
        _activeGatePlotId = string.Empty;
        _legacyGateDone = false;
        _legacyGateApproved = false;
        _legacyGateMessage = string.Empty;
        _policyGateDone = false;
        _policyGateApproved = false;
        _policyGateMessage = string.Empty;
        _gateStartedAt = 0;
    }

    private void LogTarget(string message)
    {
        if (string.Equals(_lastTargetMessage, message, StringComparison.Ordinal))
            return;
        _lastTargetMessage = message;
        Console.WriteLine(message);
    }

    private void LogThrottled(string message)
    {
        long now = Environment.TickCount64;
        if (now - _lastLogAt < 5000)
            return;
        _lastLogAt = now;
        Console.WriteLine(message);
    }

    private static int ReadIntEnvironment(string name, int fallback)
        => int.TryParse(Environment.GetEnvironmentVariable(name), out int value) && value >= 0 ? value : fallback;
}
