using RuntimeWorldStreamEntityLink = SharpEngine.Graphics3D.WorldStreamEntityLink;
/// <summary>
/// Persistent identity attached to native SharpEngine scene objects.
/// The public properties can be serialized with the scene.
/// </summary>
public sealed class WorldStreamEntityLink : Component
{
    public string EntityId { get; set; } = "";
    public string Scene { get; set; } = "";
    public string Kind { get; set; } = "editor_object";
    public string Archetype { get; set; } = "Cube";

    public int ChunkX { get; set; }
    public int ChunkY { get; set; }

    public bool LoadedFromDatabase { get; set; }
}

/// <summary>
/// Native SharpEngine WorldStream client and self-contained editor admin panel.
/// Position and yaw use the existing WorldEntity columns. Pitch, roll and scale
/// are stored in the existing StateJson object under sharpEngineTransform.
/// </summary>
public sealed class WorldStreamNativeSyncTool : EditorScript
{
    private const string ServerUri = "https://maincloud.spacetimedb.com";
    private const string DatabaseName = "my-spacetime-app-xch90";
    private const string TransformStateKey = "sharpEngineTransform";

    private global::SpacetimeDB.Types.DbConnection _connection = null!;

    private bool _connected;
    private bool _subscriptionReady;

    private string _scene = "";
    private string _status = "NOT CONNECTED";
    private string _lastError = "";
    private string _pendingEntityId = "";
    private string _identity = "Not connected";
    private string _lastSyncTime = "Never";

    private float _syncTimer;

    private int _loadedCount;
    private int _savedCount;
    private int _databaseEntityCount;

    private readonly global::System.Collections.Generic.Dictionary<string, Pose> _lastServerPose =
        new global::System.Collections.Generic.Dictionary<string, Pose>(global::System.StringComparer.Ordinal);

    private readonly global::System.Collections.Generic.Dictionary<string, Pose> _lastSentPose =
        new global::System.Collections.Generic.Dictionary<string, Pose>(global::System.StringComparer.Ordinal);

    private readonly global::System.Collections.Generic.Dictionary<string, string> _lastServerStateJson =
        new global::System.Collections.Generic.Dictionary<string, string>(global::System.StringComparer.Ordinal);

    private struct Pose
    {
        public Vector3 Position;
        public Vector3 Rotation;
        public Vector3 Scale;

        public float Yaw
        {
            get { return Rotation.Y; }
            set { Rotation = new Vector3(Rotation.X, value, Rotation.Z); }
        }

        public Pose(Vector3 position, float yaw)
        {
            Position = position;
            Rotation = new Vector3(0f, yaw, 0f);
            Scale = Vector3.One;
        }

        public Pose(Vector3 position, Vector3 rotation, Vector3 scale)
        {
            Position = position;
            Rotation = rotation;
            Scale = scale;
        }
    }

    private struct JsonMember
    {
        public string Name;
        public string RawText;
        public string RawValue;

        public JsonMember(string name, string rawText, string rawValue)
        {
            Name = name;
            RawText = rawText;
            RawValue = rawValue;
        }
    }

    public override void OnRegister(EditorApi editor)
    {
        // Register this page inside the existing RiftWorld administration manager.
        // The engine keeps the callback in EditorExtensions so dynamically compiled
        // scripts can extend the statically compiled Game3D manager without a direct
        // assembly reference. No duplicate Inspector panel or floating window is made.
        EditorExtensions.RegisterAdminManagerPage(
            "WORLDSTREAM",
            ui => DrawIntegratedAdminPage(ui, editor));

        // Preserve the existing quick actions and Tools command.
        editor.AddToolbarButton("WS Connect", world => Connect(editor));
        editor.AddToolbarButton("WS Sync Now", world => SyncWorld(editor.World, editor, true));
        editor.AddToolbarButton("WS Save Selected", world => SaveSelected(editor));
        editor.AddCommand("WorldStream - Connect Native Client", world => Connect(editor));
    }

    private void DrawIntegratedAdminPage(PanelBuilder ui, EditorApi editor)
    {
        GameObject selected = editor.Selected;
        RuntimeWorldStreamEntityLink selectedLink = selected == null
            ? null
            : GetOrMigrateLink(selected);

        ui.Heading("WORLDSTREAM  /  SCENE STREAMING");
        ui.Dim("NATIVE SHARPENGINE ENTITY SYNC  ·  2D / 3D");
        ui.Label("Connection: " + _status);
        ui.Label("Identity: " + _identity);
        ui.Label("Database: " + DatabaseName);
        ui.Label("Active scene: " + (_scene.Length == 0 ? SceneManager.CurrentName : _scene));
        if (_lastError.Length > 0)
            ui.Dim("Last error: " + _lastError);

        ui.Separator();
        ui.Heading("LIVE DATABASE OVERVIEW");
        ui.Label("Remote entities: " + _databaseEntityCount);
        ui.Label("Objects loaded into scene: " + _loadedCount);
        ui.Label("Save requests submitted: " + _savedCount);
        ui.Label("Last sync: " + _lastSyncTime);

        ui.Separator();
        ui.Heading("SYNCHRONIZATION ACTIONS");
        int action = ui.Buttons("CONNECT / INITIALIZE", "SYNC CURRENT SCENE");
        if (action == 0) Connect(editor);
        if (action == 1) SyncWorld(editor.World, editor, true);
        action = ui.Buttons("SAVE SELECTED", "SAVE ALL LINKED");
        if (action == 0) SaveSelected(editor);
        if (action == 1) SyncWorld(editor.World, editor, true);

        ui.Separator();
        ui.Heading("SELECTED OBJECT  /  LIVE TRANSFORM");
        if (selected == null)
        {
            ui.Dim("Select a scene object in the Hierarchy to inspect and control it.");
        }
        else
        {
            ui.Label("Object: " + selected.Name);
            ui.Label("Position XYZ: " + FormatVector(selected.Transform.Position));
            ui.Label("Rotation XYZ: " + FormatVector(selected.Transform.EulerAngles));
            ui.Label("Scale XYZ: " + FormatVector(selected.Transform.Scale));

            action = ui.Buttons("ROTATE Y +15", "RESET ROTATION");
            if (action == 0)
            {
                Vector3 rotation = selected.Transform.EulerAngles;
                selected.Transform.EulerAngles = new Vector3(rotation.X, rotation.Y + 15f, rotation.Z);
                SaveSelected(editor);
            }
            if (action == 1)
            {
                selected.Transform.EulerAngles = Vector3.Zero;
                SaveSelected(editor);
            }

            action = ui.Buttons("SCALE +10%", "SCALE -10%");
            if (action == 0)
            {
                selected.Transform.Scale = selected.Transform.Scale * 1.1f;
                SaveSelected(editor);
            }
            if (action == 1)
            {
                selected.Transform.Scale = selected.Transform.Scale * 0.9f;
                SaveSelected(editor);
            }
            if (ui.Button("RESET SCALE"))
            {
                selected.Transform.Scale = Vector3.One;
                SaveSelected(editor);
            }

            ui.Separator();
            ui.Heading("WORLDSTREAM ENTITY LINK");
            if (selectedLink == null)
            {
                ui.Dim("This object is not linked to a WorldStream entity yet.");
                if (ui.Button("REGISTER SELECTED OBJECT AND SAVE"))
                    SaveSelected(editor);
            }
            else
            {
                ui.Label("Entity ID: " + selectedLink.EntityId);
                ui.Label("Entity kind: " + selectedLink.Kind);
                ui.Label("Archetype: " + selectedLink.Archetype);
                ui.Label("Chunk: " + selectedLink.ChunkX + ", " + selectedLink.ChunkY);
                ui.Label("Loaded from database: " + selectedLink.LoadedFromDatabase);
                if (ui.Button("SAVE SELECTED TRANSFORM NOW"))
                    SaveSelected(editor);
            }
        }

        ui.Separator();
        ui.Separator();
        ui.Heading("AUTO CALIBRATION / STREAMER EDITOR");
        ui.Dim("Uses the existing WorldMap.json and SharpEngine WorldStreamer. Runtime sliders apply to the current World instance.");

        var calibrationChunks = global::SharpEngine.Graphics3D.WorldLayout.Chunks;
        float calculatedCellSize = global::SharpEngine.Graphics3D.WorldLayout.CellSize();
        var calculatedWorldSize = global::SharpEngine.Graphics3D.WorldLayout.WorldSize();
        var calculatedExtent = global::SharpEngine.Graphics3D.WorldLayout.Extent();
        ui.Label("WorldMap chunks: " + calibrationChunks.Count);
        ui.Label("Calculated cell size: " + calculatedCellSize.ToString("0.##"));
        ui.Label("Calculated world size: " + calculatedWorldSize.Width.ToString("0.##") + " x " + calculatedWorldSize.Depth.ToString("0.##"));
        ui.Label("Chunk extent: X " + calculatedExtent.MinX + ".." + calculatedExtent.MaxX + " / Y " + calculatedExtent.MinY + ".." + calculatedExtent.MaxY);
        ui.Label("Runtime streamer: " + (editor.World.Streamer.Active ? "ACTIVE" : "INACTIVE") + (editor.World.Streamer.Failed ? " / FAILED" : ""));
        ui.Label("Runtime chunk: " + (editor.World.Streamer.CurrentChunk ?? "-") + " | pending loads: " + editor.World.Streamer.PendingCount);

        bool streamEnabled = editor.World.Streamer.Enabled;
        if (ui.Toggle("STREAMING ENABLED", ref streamEnabled))
            editor.World.Streamer.Enabled = streamEnabled;

        int streamRadius = editor.World.Streamer.Radius;
        if (ui.Slider("STREAM RADIUS", ref streamRadius, 0, 4))
            editor.World.Streamer.Radius = streamRadius;

        int objectBudget = editor.World.Streamer.ObjectsPerFrame;
        if (ui.Slider("OBJECTS CREATED PER FRAME", ref objectBudget, 1, 500))
            editor.World.Streamer.ObjectsPerFrame = objectBudget;

        bool backgroundParsing = editor.World.Streamer.Background;
        if (ui.Toggle("BACKGROUND SCENE PARSING", ref backgroundParsing))
            editor.World.Streamer.Background = backgroundParsing;

        float blendSpeed = editor.World.Streamer.BlendSpeed;
        if (ui.Slider("LIGHT / SKY BLEND SPEED", ref blendSpeed, 0.1f, 10f))
            editor.World.Streamer.BlendSpeed = blendSpeed;

        int calibrationAction = ui.Buttons("SCAN / CALIBRATE WORLD MAP", "PUBLISH CHUNKS TO SUBMODULE");
        if (calibrationAction == 0)
        {
            bool changed = global::SharpEngine.Graphics3D.WorldLayout.Sync();
            editor.Say(changed
                ? "WorldMap calibrated: scene list and chunk layout were synchronized."
                : "WorldMap checked: no missing or deleted scene chunks were found.");
        }
        if (calibrationAction == 1)
            PublishCalibrationChunks(editor);
        ui.Heading("WORLDSTREAM SYSTEM STATUS");
        ui.Label("Save requests: " + _savedCount);
        ui.Label("Last sync: " + _lastSyncTime);
        if (_lastError.Length > 0)
            ui.Dim("Last error: " + _lastError);
        else
            ui.Dim("No reported WorldStream errors.");
        ui.Dim("Position + XYZ rotation + XYZ scale are synchronized.");
        ui.Dim("Yaw uses the existing WorldEntity column; pitch, roll and scale are stored in StateJson.");
    }

    private void Connect(EditorApi editor)
    {
        if (_connection != null)
        {
            editor.Say("WorldStream connection already initialized: " + _status);
            return;
        }

        _scene = SceneManager.CurrentName;
        _status = "CONNECTING";
        _lastError = "";

        try
        {
            _connection = global::SpacetimeDB.Types.DbConnection.Builder()
                .WithUri(ServerUri)
                .WithDatabaseName(DatabaseName)
                .WithAutomaticReconnect()
                .OnConnect((connection, identity, token) =>
                {
                    _connected = true;
                    _identity = identity.ToString();
                    _status = "CONNECTED";
                    editor.Say("WorldStream connected. Identity: " + identity);

                    string scene = _scene;

                    connection.SubscriptionBuilder()
                        .AddQuery(q =>
                            q.From.@WorldStream.WorldEntity()
                                .Where(row => row.Scene.Eq(global::SpacetimeDB.SqlLit.String(global::System.MemoryExtensions.AsSpan(scene))))
                        )
                        .OnApplied(ctx =>
                        {
                            _subscriptionReady = true;
                            _status = "CONNECTED - SUBSCRIBED";
                            editor.Say("WorldStream scene subscription applied.");
                        })
                        .OnError((ctx, error) =>
                        {
                            _lastError = error.Message;
                            _status = "SUBSCRIPTION ERROR";
                        })
                        .Subscribe();
                })
                .OnConnectError(error =>
                {
                    _lastError = error.Message;
                    _status = "CONNECTION ERROR";
                })
                .Build();

            _connection.OnUnhandledReducerError += (ctx, error) =>
            {
                _lastError = error.Message;
                _status = "REDUCER ERROR";

                if (_pendingEntityId.Length > 0)
                    _lastSentPose.Remove(_pendingEntityId);

                editor.Say("WorldStream reducer error: " + error.Message);
            };

            editor.Say("Native WorldStream client initialized.");
        }
        catch (Exception ex)
        {
            _lastError = ex.Message;
            _status = "CONNECTION FAILED";
            editor.Say("WorldStream connection failed: " + ex.Message);
        }
    }

    public override void OnUpdate(float dt)
    {
        if (_connection == null)
            return;

        try
        {
            // FrameTick must run on the editor update thread.
            _connection.FrameTick();
        }
        catch (Exception ex)
        {
            _lastError = ex.Message;
            _status = "FRAME TICK ERROR";
            return;
        }

        if (!_connected || !_subscriptionReady)
            return;

        _syncTimer += dt;
        if (_syncTimer < 0.5f)
            return;

        _syncTimer = 0f;
        SyncWorld(World, null, false);
    }

    private void SyncWorld(World world, EditorApi editor, bool forceSave)
    {
        if (_connection == null || !_subscriptionReady)
        {
            if (editor != null)
                editor.Say("Connect and subscribe to WorldStream first.");
            return;
        }

        try
        {
            var rows = _connection.Db.@WorldStream.WorldEntity.Iter()
                .Where(row => global::System.String.Equals(
                    row.Scene,
                    _scene,
                    global::System.StringComparison.OrdinalIgnoreCase))
                .ToList();

            _databaseEntityCount = rows.Count;

            foreach (var row in rows)
            {
                string rowStateJson = row.StateJson ?? "";
                Pose serverPose = ReadServerPose(row.X, row.Y, row.Z, row.Yaw, rowStateJson);
                GameObject go = FindLinkedObject(world, row.EntityId);

                if (go == null)
                {
                    go = world.CreatePrimitive(
                        PrimitiveFor(row.Archetype),
                        Color.White,
                        serverPose.Position);

                    go.Name = "WorldStream " + row.Kind + " " + row.EntityId;
                    go.AddComponent(new RuntimeWorldStreamEntityLink
                    {
                        EntityId = row.EntityId,
                        Scene = row.Scene,
                        Kind = row.Kind,
                        Archetype = row.Archetype,
                    OwnerIdentity = row.Owner.ToString(),
                        ChunkX = row.ChunkX,
                        ChunkY = row.ChunkY,
                        LoadedFromDatabase = true
                    });

                    _loadedCount++;
                }

                RuntimeWorldStreamEntityLink link = GetOrMigrateLink(go);
                if (link == null)
                    continue;

                link.Scene = row.Scene;
                link.Kind = row.Kind;
                link.Archetype = row.Archetype;
            link.OwnerIdentity = row.Owner.ToString();
                link.ChunkX = row.ChunkX;
                link.ChunkY = row.ChunkY;
                link.LoadedFromDatabase = true;

                _lastServerStateJson[row.EntityId] = rowStateJson;

                if (!_lastServerPose.TryGetValue(row.EntityId, out Pose oldServer))
                {
                    ApplyPose(go, serverPose);
                    _lastServerPose[row.EntityId] = serverPose;
                    _lastSentPose[row.EntityId] = serverPose;
                }
                else if (!SamePose(oldServer, serverPose))
                {
                    Pose currentPose = ReadPose(go);
                    bool localChanged =
                        _lastSentPose.TryGetValue(row.EntityId, out Pose lastSent) &&
                        !SamePose(currentPose, lastSent);

                    _lastServerPose[row.EntityId] = serverPose;

                    if (localChanged && !SamePose(currentPose, serverPose))
                    {
                        // Preserve local editor edits and submit them to the server.
                        SaveObject(go, link);
                    }
                    else
                    {
                        ApplyPose(go, serverPose);
                        _lastSentPose[row.EntityId] = serverPose;
                    }
                }
            }

            // Save local objects that are already linked to WorldStream.
            foreach (var go in world.Objects.ToList())
            {
                if (go.Destroyed || go.IsScene)
                    continue;

                RuntimeWorldStreamEntityLink link = GetOrMigrateLink(go);
                if (link == null)
                    continue;

                if (global::System.String.IsNullOrWhiteSpace(link.EntityId))
                    link.EntityId = global::System.Guid.NewGuid().ToString("N");

                if (global::System.String.IsNullOrWhiteSpace(link.Scene))
                    link.Scene = _scene;

                if (!global::System.String.Equals(
                    link.Scene,
                    _scene,
                    global::System.StringComparison.OrdinalIgnoreCase))
                    continue;

                Pose currentPose = ReadPose(go);
                bool needsSave = forceSave ||
                    !_lastSentPose.TryGetValue(link.EntityId, out Pose lastSent) ||
                    !SamePose(currentPose, lastSent);

                if (needsSave)
                    SaveObject(go, link);
            }

            _lastSyncTime = global::System.DateTime.Now.ToString("HH:mm:ss");
            _status = "CONNECTED - SYNC ACTIVE";
        }
        catch (Exception ex)
        {
            _lastError = ex.Message;
            _status = "SYNC ERROR";
        }
    }

    private RuntimeWorldStreamEntityLink GetOrMigrateLink(GameObject go)
    {
        RuntimeWorldStreamEntityLink current = go.GetComponent<RuntimeWorldStreamEntityLink>();
        if (current != null)
            return current;

        // Preserve old scene components: copy their serialized values into the
        // shared engine component instead of deleting or rewriting the old type.
        global::WorldStreamEntityLink legacy = go.GetComponent<global::WorldStreamEntityLink>();
        if (legacy == null)
            return null;

        current = new RuntimeWorldStreamEntityLink
        {
            EntityId = legacy.EntityId,
            Scene = legacy.Scene,
            Kind = legacy.Kind,
            Archetype = legacy.Archetype,
            ChunkX = legacy.ChunkX,
            ChunkY = legacy.ChunkY,
            LoadedFromDatabase = legacy.LoadedFromDatabase
        };
        go.AddComponent(current);
        return current;
    }
    private void SaveSelected(EditorApi editor)
    {
        GameObject go = editor.Selected;
        if (go == null)
        {
            editor.Say("Select a scene object first.");
            return;
        }

        RuntimeWorldStreamEntityLink link = GetOrMigrateLink(go);
        if (link == null)
        {
            link = new RuntimeWorldStreamEntityLink
            {
                EntityId = global::System.Guid.NewGuid().ToString("N"),
                Scene = _scene.Length > 0 ? _scene : SceneManager.CurrentName,
                Kind = "editor_object",
                Archetype = "Cube"
            };
            go.AddComponent(link);
        }

        SaveObject(go, link);
        editor.Say("WorldStream save submitted for " + go.Name);
    }

    private void SaveObject(GameObject go, RuntimeWorldStreamEntityLink link)
    {
        if (_connection == null || !_connection.IsActive)
            return;

        if (global::System.String.IsNullOrWhiteSpace(link.EntityId))
            link.EntityId = global::System.Guid.NewGuid().ToString("N");
        if (global::System.String.IsNullOrWhiteSpace(link.Scene))
            link.Scene = _scene;
        if (global::System.String.IsNullOrWhiteSpace(link.Kind))
            link.Kind = "editor_object";
        if (global::System.String.IsNullOrWhiteSpace(link.Archetype))
            link.Archetype = "Cube";

        Pose pose = ReadPose(go);

        try
        {
            _pendingEntityId = link.EntityId;
            string existingStateJson = "";
            _lastServerStateJson.TryGetValue(link.EntityId, out existingStateJson);
            string stateJson = BuildStateJson(pose, existingStateJson);

            // This existing root reducer dispatches through the server's
            // C# 15 RiftWorldStreamCommand union adapter.
            if (global::System.String.Equals(link.Kind, "player", global::System.StringComparison.OrdinalIgnoreCase))
            {
                global::RiftWorld.Net.NetClient playerNet = global::RiftWorld.Net.NetClient.Current;
                if (playerNet == null || !playerNet.Ready ||
                    !global::System.String.Equals(playerNet.Identity, link.OwnerIdentity, global::System.StringComparison.Ordinal))
                {
                    _lastSentPose[link.EntityId] = pose;
                    return;
                }

                if (!playerNet.SaveMyWorldStreamPlayer(
                    link.EntityId, link.Scene, link.ChunkX, link.ChunkY,
                    pose.Position.X, pose.Position.Y, pose.Position.Z, pose.Rotation.Y, stateJson))
                    return;
            }
            else
            {
                try
                {
                    _connection.Reducers.@WorldStream.UpsertWorldEntity(
                    link.EntityId,
                    link.Scene,
                    link.ChunkX,
                    link.ChunkY,
                    link.Kind,
                    link.Archetype,
                    pose.Position.X,
                    pose.Position.Y,
                    pose.Position.Z,
                    pose.Rotation.Y,
                    stateJson);
                }
                catch
                {
                    // Compatibility path for servers that still expose the root reducer.
                    _connection.Reducers.RiftWorldStreamUpsertWorldEntity(
                    link.EntityId,
                    link.Scene,
                    link.ChunkX,
                    link.ChunkY,
                    link.Kind,
                    link.Archetype,
                    pose.Position.X,
                    pose.Position.Y,
                    pose.Position.Z,
                    pose.Rotation.Y,
                    stateJson);
                }

            }

            _lastSentPose[link.EntityId] = pose;
            _lastServerStateJson[link.EntityId] = stateJson;
            _savedCount++;
            _lastError = "";
        }
        catch (Exception ex)
        {
            _lastError = ex.Message;
            _lastSentPose.Remove(link.EntityId);
        }
    }

    private GameObject FindLinkedObject(World world, string entityId)
    {
        return world.Objects.FirstOrDefault(go =>
        {
            if (go.Destroyed)
                return false;

            RuntimeWorldStreamEntityLink link = GetOrMigrateLink(go);
            return link != null && global::System.String.Equals(
                link.EntityId,
                entityId,
                global::System.StringComparison.Ordinal);
        });
    }

    private static Pose ReadPose(GameObject go)
    {
        return new Pose(
            go.Transform.Position,
            go.Transform.EulerAngles,
            go.Transform.Scale);
    }

    private static void ApplyPose(GameObject go, Pose pose)
    {
        go.Transform.Position = pose.Position;
        go.Transform.EulerAngles = pose.Rotation;
        go.Transform.Scale = pose.Scale;
    }

    private static bool SamePose(Pose a, Pose b)
    {
        return Vector3.DistanceSquared(a.Position, b.Position) < 0.0004f &&
            global::System.Math.Abs(a.Rotation.X - b.Rotation.X) < 0.5f &&
            global::System.Math.Abs(a.Rotation.Y - b.Rotation.Y) < 0.5f &&
            global::System.Math.Abs(a.Rotation.Z - b.Rotation.Z) < 0.5f &&
            global::System.Math.Abs(a.Scale.X - b.Scale.X) < 0.0001f &&
            global::System.Math.Abs(a.Scale.Y - b.Scale.Y) < 0.0001f &&
            global::System.Math.Abs(a.Scale.Z - b.Scale.Z) < 0.0001f;
    }

    // ------------------------ StateJson transform storage ------------------------
    // This small parser/merger uses only core .NET APIs. It avoids adding a
    // System.Text.Json.Nodes dependency to SharpEngine's dynamic script compiler.

    private static string BuildStateJson(Pose pose, string existingStateJson)
    {
        var members = new global::System.Collections.Generic.List<JsonMember>();
        bool validObject = TryReadJsonObjectMembers(existingStateJson, members);

        if (!validObject && !global::System.String.IsNullOrWhiteSpace(existingStateJson))
        {
            members.Clear();
            members.Add(new JsonMember(
                "legacyStateJson",
                "\"legacyStateJson\":\"" + EscapeJsonString(existingStateJson) + "\"",
                "\"" + EscapeJsonString(existingStateJson) + "\""));
        }

        var outputMembers = new global::System.Collections.Generic.List<string>();
        foreach (JsonMember member in members)
        {
            if (!global::System.String.Equals(member.Name, TransformStateKey, global::System.StringComparison.Ordinal))
                outputMembers.Add(member.RawText);
        }

        string transformJson =
            "\"" + TransformStateKey + "\":{" +
            "\"rotation\":{" +
            "\"x\":" + FormatJsonFloat(pose.Rotation.X) + "," +
            "\"y\":" + FormatJsonFloat(pose.Rotation.Y) + "," +
            "\"z\":" + FormatJsonFloat(pose.Rotation.Z) + "}," +
            "\"scale\":{" +
            "\"x\":" + FormatJsonFloat(pose.Scale.X) + "," +
            "\"y\":" + FormatJsonFloat(pose.Scale.Y) + "," +
            "\"z\":" + FormatJsonFloat(pose.Scale.Z) + "}}";

        outputMembers.Add(transformJson);
        return "{" + global::System.String.Join(",", outputMembers.ToArray()) + "}";
    }

    private static Pose ReadServerPose(float x, float y, float z, float yaw, string stateJson)
    {
        Pose result = new Pose(
            new Vector3(x, y, z),
            new Vector3(0f, yaw, 0f),
            Vector3.One);

        string transformJson;
        if (!TryGetJsonProperty(stateJson, TransformStateKey, out transformJson))
            return result;

        string rotationJson;
        if (TryGetJsonProperty(transformJson, "rotation", out rotationJson))
        {
            Vector3 rotation = result.Rotation;
            rotation = ReadJsonVector(rotationJson, rotation);
            result.Rotation = rotation;
        }

        // ReadJsonVector uses the WorldEntity Yaw column as the fallback for
        // a missing rotation.y value in older StateJson documents.

        string scaleJson;
        if (TryGetJsonProperty(transformJson, "scale", out scaleJson))
            result.Scale = ReadJsonVector(scaleJson, Vector3.One);

        return result;
    }

    private static Vector3 ReadJsonVector(string objectJson, Vector3 fallback)
    {
        string raw;
        float x = TryGetJsonProperty(objectJson, "x", out raw) ? ParseJsonFloat(raw, fallback.X) : fallback.X;
        float y = TryGetJsonProperty(objectJson, "y", out raw) ? ParseJsonFloat(raw, fallback.Y) : fallback.Y;
        float z = TryGetJsonProperty(objectJson, "z", out raw) ? ParseJsonFloat(raw, fallback.Z) : fallback.Z;
        return new Vector3(x, y, z);
    }

    private static float ParseJsonFloat(string raw, float fallback)
    {
        if (global::System.String.IsNullOrWhiteSpace(raw))
            return fallback;

        float value;
        if (global::System.Single.TryParse(
            raw.Trim().Trim('"'),
            global::System.Globalization.NumberStyles.Float,
            global::System.Globalization.CultureInfo.InvariantCulture,
            out value))
            return value;

        return fallback;
    }

    private static string FormatJsonFloat(float value)
    {
        if (global::System.Single.IsNaN(value) || global::System.Single.IsInfinity(value))
            value = 0f;
        return value.ToString("R", global::System.Globalization.CultureInfo.InvariantCulture);
    }

    private static bool TryGetJsonProperty(string objectJson, string propertyName, out string rawValue)
    {
        rawValue = "";
        var members = new global::System.Collections.Generic.List<JsonMember>();
        if (!TryReadJsonObjectMembers(objectJson, members))
            return false;

        foreach (JsonMember member in members)
        {
            if (global::System.String.Equals(member.Name, propertyName, global::System.StringComparison.Ordinal))
            {
                rawValue = member.RawValue;
                return true;
            }
        }
        return false;
    }

    private static bool TryReadJsonObjectMembers(string json, global::System.Collections.Generic.List<JsonMember> members)
    {
        members.Clear();
        if (global::System.String.IsNullOrWhiteSpace(json))
            return false;

        int i = 0;
        SkipJsonWhitespace(json, ref i);
        if (i >= json.Length || json[i] != '{')
            return false;
        i++;
        SkipJsonWhitespace(json, ref i);

        if (i < json.Length && json[i] == '}')
            return true;

        while (i < json.Length)
        {
            SkipJsonWhitespace(json, ref i);
            int memberStart = i;
            if (i >= json.Length || json[i] != '"')
                return false;

            string name;
            if (!ReadJsonString(json, ref i, out name))
                return false;

            SkipJsonWhitespace(json, ref i);
            if (i >= json.Length || json[i] != ':')
                return false;
            i++;
            SkipJsonWhitespace(json, ref i);

            int valueStart = i;
            int valueEnd = FindJsonValueEnd(json, valueStart);
            if (valueEnd < valueStart)
                return false;

            string rawValue = json.Substring(valueStart, valueEnd - valueStart).Trim();
            string rawText = json.Substring(memberStart, valueEnd - memberStart).Trim();
            members.Add(new JsonMember(name, rawText, rawValue));
            i = valueEnd;
            SkipJsonWhitespace(json, ref i);

            if (i < json.Length && json[i] == ',')
            {
                i++;
                continue;
            }
            if (i < json.Length && json[i] == '}')
                return true;
            return false;
        }

        return false;
    }

    private static int FindJsonValueEnd(string json, int start)
    {
        if (start >= json.Length)
            return -1;

        char first = json[start];
        if (first == '"')
        {
            int i = start + 1;
            bool escaped = false;
            for (; i < json.Length; i++)
            {
                char c = json[i];
                if (escaped) { escaped = false; continue; }
                if (c == '\\') { escaped = true; continue; }
                if (c == '"') return i + 1;
            }
            return -1;
        }

        if (first == '{' || first == '[')
        {
            var stack = new global::System.Collections.Generic.List<char>();
            bool inString = false;
            bool escaped = false;
            for (int i = start; i < json.Length; i++)
            {
                char c = json[i];
                if (inString)
                {
                    if (escaped) { escaped = false; continue; }
                    if (c == '\\') { escaped = true; continue; }
                    if (c == '"') inString = false;
                    continue;
                }

                if (c == '"') { inString = true; continue; }
                if (c == '{' || c == '[') stack.Add(c);
                else if (c == '}' || c == ']')
                {
                    if (stack.Count == 0) return -1;
                    char open = stack[stack.Count - 1];
                    if ((open == '{' && c != '}') || (open == '[' && c != ']')) return -1;
                    stack.RemoveAt(stack.Count - 1);
                    if (stack.Count == 0) return i + 1;
                }
            }
            return -1;
        }

        int end = start;
        while (end < json.Length && json[end] != ',' && json[end] != '}' && json[end] != ']')
            end++;
        while (end > start && global::System.Char.IsWhiteSpace(json[end - 1]))
            end--;
        return end > start ? end : -1;
    }

    private static bool ReadJsonString(string json, ref int index, out string value)
    {
        value = "";
        if (index >= json.Length || json[index] != '"')
            return false;

        index++;
        var chars = new global::System.Text.StringBuilder();
        while (index < json.Length)
        {
            char c = json[index++];
            if (c == '"')
            {
                value = chars.ToString();
                return true;
            }

            if (c != '\\')
            {
                chars.Append(c);
                continue;
            }

            if (index >= json.Length)
                return false;

            char escape = json[index++];
            if (escape == '"' || escape == '\\' || escape == '/') chars.Append(escape);
            else if (escape == 'b') chars.Append('\b');
            else if (escape == 'f') chars.Append('\f');
            else if (escape == 'n') chars.Append('\n');
            else if (escape == 'r') chars.Append('\r');
            else if (escape == 't') chars.Append('\t');
            else if (escape == 'u')
            {
                if (index + 4 > json.Length) return false;
                string hex = json.Substring(index, 4);
                int code;
                if (!global::System.Int32.TryParse(hex, global::System.Globalization.NumberStyles.HexNumber,
                    global::System.Globalization.CultureInfo.InvariantCulture, out code)) return false;
                chars.Append((char)code);
                index += 4;
            }
            else return false;
        }
        return false;
    }

    private static void SkipJsonWhitespace(string json, ref int index)
    {
        while (index < json.Length && global::System.Char.IsWhiteSpace(json[index]))
            index++;
    }

    private static string EscapeJsonString(string value)
    {
        var result = new global::System.Text.StringBuilder();
        foreach (char c in value)
        {
            if (c == '"') result.Append("\\\"");
            else if (c == '\\') result.Append("\\\\");
            else if (c == '\b') result.Append("\\b");
            else if (c == '\f') result.Append("\\f");
            else if (c == '\n') result.Append("\\n");
            else if (c == '\r') result.Append("\\r");
            else if (c == '\t') result.Append("\\t");
            else if (c < 0x20) result.Append("\\u" + ((int)c).ToString("x4"));
            else result.Append(c);
        }
        return result.ToString();
    }

    private static string FormatVector(Vector3 value)
    {
        return "(" + value.X.ToString("0.###") + ", " +
            value.Y.ToString("0.###") + ", " +
            value.Z.ToString("0.###") + ")";
    }

    private static string PrimitiveFor(string archetype)
    {
        string[] allowed = { "Cube", "Sphere", "Cylinder", "Pyramid", "Plane", "Triangle" };
        foreach (string primitive in allowed)
        {
            if (global::System.String.Equals(primitive, archetype, global::System.StringComparison.OrdinalIgnoreCase))
                return primitive;
        }
        return "Cube";
    }

    /// <summary>
    /// Publishes the local, automatically measured WorldMap chunks through the existing
    /// namespaced WorldStream submodule SetChunk reducer. The scene name is used as the
    /// portable asset identifier; a machine-specific absolute disk path is never sent.
    /// </summary>
    private void PublishCalibrationChunks(EditorApi editor)
    {
        if (_connection == null || !_connection.IsActive)
        {
            editor.Say("Connect the native WorldStream client before publishing calibration.");
            return;
        }

        try
        {
            global::SharpEngine.Graphics3D.WorldLayout.Sync();
            int published = 0;
            foreach (global::SharpEngine.Graphics3D.Chunk chunk in global::SharpEngine.Graphics3D.WorldLayout.Chunks)
            {
                var measuredSize = global::SharpEngine.Graphics3D.WorldLayout.SizeOf(chunk.Scene);
                try
                {
                    _connection.Reducers.@WorldStream.SetChunk(
                        chunk.Scene,
                        chunk.X,
                        chunk.Y,
                        measuredSize.X,
                        measuredSize.Z,
                        chunk.Scene,
                        true);
                }
                catch
                {
                    // Retain compatibility with the previous root reducer implementation.
                    _connection.Reducers.RiftWorldStreamSetChunk(
                        chunk.Scene,
                        chunk.X,
                        chunk.Y,
                        measuredSize.X,
                        measuredSize.Z,
                        chunk.Scene,
                        true);
                }
                published++;
            }

            _lastError = "";
            _status = "CALIBRATION PUBLISH REQUESTED: " + published;
            editor.Say("Submitted " + published + " calibrated WorldChunk records to world_stream.");
        }
        catch (Exception ex)
        {
            _lastError = ex.Message;
            _status = "CALIBRATION PUBLISH ERROR";
            editor.Say("WorldStream calibration publish failed: " + ex.Message);
        }
    }}
