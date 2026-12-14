#nullable enable
using System.Collections;
using System.Globalization;
using System.Reflection;
using SpacetimeDB;
using SpacetimeDB.Types;

namespace RiftWorldAiBotLauncher;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        BotOptions options;
        try
        {
            options = BotOptions.Parse(args);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("Argument error: " + ex.Message);
            Console.Error.WriteLine(BotOptions.HelpText);
            return 2;
        }

        if (options.ShowHelp)
        {
            Console.WriteLine(BotOptions.HelpText);
            return 0;
        }

        if (!string.Equals(options.ServerUri, "https://maincloud.spacetimedb.com", StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine("[BOT LAUNCHER] Non-default server: " + options.ServerUri);
        }

        Console.WriteLine("============================================================");
        Console.WriteLine(" RiftWorld autonomous multiplayer test bots");
        Console.WriteLine("============================================================");
        Console.WriteLine($"Server:   {options.ServerUri}");
        Console.WriteLine($"Database: {options.Database}");
        Console.WriteLine($"Plot:     {options.PlotId}");
        Console.WriteLine($"Bots:     {options.Count}");
        Console.WriteLine($"Duration: {(options.DurationSeconds == 0 ? "until Ctrl+C" : options.DurationSeconds + " seconds")}");
        Console.WriteLine($"Heartbeat: {options.IntervalMs} ms");
        Console.WriteLine();
        Console.WriteLine("Each bot uses its own anonymous SpacetimeDB identity and its own local token file.");
        Console.WriteLine("No administrator token is read or reused.");
        Console.WriteLine("Bots publish normal WorldStream player movement and attempt normal plot admission.");
        Console.WriteLine("Press Ctrl+C to stop and ask each bot to leave the world.");
        Console.WriteLine();

        using var stop = new CancellationTokenSource();
        Console.CancelKeyPress += (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            stop.Cancel();
        };

        var bots = new List<BotSession>();
        try
        {
            for (int i = 1; i <= options.Count; i++)
            {
                var bot = new BotSession(i, options);
                bots.Add(bot);
                bot.Connect();
                await Task.Delay(350, stop.Token).ContinueWith(_ => { }, TaskScheduler.Default);
            }

            var startedAt = Environment.TickCount64;
            var nextStatsAt = startedAt;
            var loopDelay = TimeSpan.FromMilliseconds(50);

            while (!stop.IsCancellationRequested)
            {
                long now = Environment.TickCount64;
                foreach (var bot in bots)
                {
                    try { bot.Tick(now); }
                    catch (Exception ex) { bot.ReportRuntimeError(ex); }
                }

                if (now >= nextStatsAt)
                {
                    PrintStats(bots, options.PlotId, now - startedAt);
                    nextStatsAt = now + 10_000;
                }

                if (options.DurationSeconds > 0 && now - startedAt >= options.DurationSeconds * 1000L)
                    break;

                try { await Task.Delay(loopDelay, stop.Token); }
                catch (OperationCanceledException) { break; }
            }
        }
        finally
        {
            Console.WriteLine();
            Console.WriteLine("[BOT LAUNCHER] Stopping bots...");
            foreach (var bot in bots)
            {
                try { bot.Stop(); }
                catch (Exception ex) { Console.Error.WriteLine($"[{bot.Name}] Stop warning: {ex.GetBaseException().Message}"); }
            }

            // Give queued LeaveWorld reducers a short chance to flush before closing sockets.
            long flushUntil = Environment.TickCount64 + 900;
            while (Environment.TickCount64 < flushUntil)
            {
                foreach (var bot in bots)
                {
                    try { bot.PumpOnly(); }
                    catch { /* stopping */ }
                }
                await Task.Delay(40);
            }

            foreach (var bot in bots)
                bot.Disconnect();
        }

        Console.WriteLine("[BOT LAUNCHER] All bot clients stopped.");
        return 0;
    }

    private static void PrintStats(IReadOnlyList<BotSession> bots, string plotId, long elapsedMs)
    {
        int connected = bots.Count(b => b.IsConnected);
        int ready = bots.Count(b => b.IsReady);
        int inside = bots.Count(b => b.IsInsidePlot);
        int approved = bots.Sum(b => b.AdmissionApprovedCount);
        int denied = bots.Sum(b => b.AdmissionDeniedCount);
        int occupantRows = bots.FirstOrDefault(b => b.IsReady)?.ReadOccupantCount(plotId) ?? -1;
        int worldPlayers = bots.FirstOrDefault(b => b.IsReady)?.ReadWorldPlayerCount() ?? -1;

        string occupantText = occupantRows >= 0 ? occupantRows.ToString(CultureInfo.InvariantCulture) : "binding not regenerated";
        string playersText = worldPlayers >= 0 ? worldPlayers.ToString(CultureInfo.InvariantCulture) : "unavailable";

        Console.WriteLine(
            $"[{TimeSpan.FromMilliseconds(elapsedMs):hh\\:mm\\:ss}] connected={connected}/{bots.Count} ready={ready}/{bots.Count} " +
            $"inside={inside} admission-approved={approved} denied={denied} " +
            $"WorldPlayer rows={playersText} plot-occupant rows={occupantText}");
    }
}

internal sealed class BotOptions
{
    public string ServerUri { get; private set; } = "https://maincloud.spacetimedb.com";
    public string Database { get; private set; } = "my-spacetime-app-xch90";
    public string PlotId { get; private set; } = "plot-001";
    public string? SceneOverride { get; private set; }
    public int Count { get; private set; } = 5;
    public int DurationSeconds { get; private set; } = 180;
    public int IntervalMs { get; private set; } = 2500;
    public int ChunkX { get; private set; }
    public int ChunkY { get; private set; }
    public bool ShowHelp { get; private set; }

    public const string HelpText = """
Usage:
  dotnet run --project .\tools\RiftWorldAiBotLauncher\RiftWorldAiBotLauncher.csproj -- --count 5 --plot-id plot-001

Options:
  --count N               Number of independent bot clients (1-20; default 5)
  --plot-id ID            Target WorldPlotParcel PlotId (default plot-001)
  --scene ID              Override the plot's SceneId (normally leave unset)
  --duration-seconds N    Run duration; 0 means until Ctrl+C (default 180)
  --interval-ms N         Position heartbeat interval, minimum 1000 (default 2500)
  --chunk-x N             WorldStream chunk X (default 0)
  --chunk-y N             WorldStream chunk Y (default 0)
  --server-uri URI        SpacetimeDB server (default maincloud)
  --database NAME         Database name (default my-spacetime-app-xch90)
  --help                  Show this help
""";

    public static BotOptions Parse(string[] args)
    {
        var options = new BotOptions();
        for (int i = 0; i < args.Length; i++)
        {
            string key = args[i];
            string Value()
            {
                if (i + 1 >= args.Length) throw new ArgumentException($"Missing value after {key}.");
                return args[++i];
            }

            switch (key.ToLowerInvariant())
            {
                case "--help": case "-h": case "/?": options.ShowHelp = true; break;
                case "--count": options.Count = ParseInt(Value(), key); break;
                case "--plot-id": options.PlotId = Value(); break;
                case "--scene": options.SceneOverride = Value(); break;
                case "--duration-seconds": options.DurationSeconds = ParseInt(Value(), key); break;
                case "--interval-ms": options.IntervalMs = ParseInt(Value(), key); break;
                case "--chunk-x": options.ChunkX = ParseInt(Value(), key); break;
                case "--chunk-y": options.ChunkY = ParseInt(Value(), key); break;
                case "--server-uri": options.ServerUri = Value(); break;
                case "--database": options.Database = Value(); break;
                default: throw new ArgumentException("Unknown option: " + key);
            }
        }

        if (options.Count is < 1 or > 20) throw new ArgumentException("--count must be between 1 and 20.");
        if (options.DurationSeconds < 0) throw new ArgumentException("--duration-seconds cannot be negative.");
        if (options.IntervalMs is < 1000 or > 60_000) throw new ArgumentException("--interval-ms must be between 1000 and 60000.");
        if (string.IsNullOrWhiteSpace(options.PlotId)) throw new ArgumentException("--plot-id cannot be blank.");
        if (string.IsNullOrWhiteSpace(options.Database)) throw new ArgumentException("--database cannot be blank.");
        if (!Uri.TryCreate(options.ServerUri, UriKind.Absolute, out var uri) || (uri.Scheme != "https" && uri.Scheme != "http"))
            throw new ArgumentException("--server-uri must be an absolute http:// or https:// URI.");

        return options;
    }

    private static int ParseInt(string value, string option) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)
            ? parsed
            : throw new ArgumentException($"{option} requires an integer.");
}

internal enum BotPhase
{
    NotJoined,
    OutsideCooldown,
    WaitingForAdmission,
    InsidePlot
}

internal sealed class BotSession
{
    private readonly int _index;
    private readonly BotOptions _options;
    private readonly string _tokenPath;
    private readonly object _gateResultLock = new();
    private DbConnection? _connection;
    private string _identity = "";
    private MethodInfo? _presenceHeartbeatMethod;
    private bool _reportedMissingPresenceHeartbeat;
    private long _lastMissingPlotReportAt;
    private ulong _presenceSequence;
    private bool _ready;
    private bool _joined;
    private bool _enterWorldRequested;
    private bool _stopping;
    private bool _gateEntryResultSeen;
    private bool _gateEntryAllowed;
    private string _gateEntryMessage = "";
    private bool _policyRequestSent;
    private bool _admissionRowSeen;
    private bool _admissionApproved;
    private string _admissionMessage = "";
    private string _pendingRequestId = "";
    private long _requestStartedAt;
    private long _requestStartedUnixMicros;
    private long _nextActionAt;
    private long _nextPublishAt;
    private long _phaseStartedAt;
    private ulong _sequence;
    private float _minX, _maxX, _minY, _maxY, _minZ, _maxZ;
    private float _centerX, _centerY, _centerZ, _entryX, _startX, _radiusX, _radiusZ;
    private float _x, _y, _z;
    private string _scene = "";
    private BotPhase _phase = BotPhase.NotJoined;
    private int _admissionApprovedCount;
    private int _admissionDeniedCount;
    private bool _reportedMissingOccupantBinding;
    private string _lastRuntimeError = "";

    public string Name => $"RiftBot{_index:00}";
    public bool IsConnected => _connection?.IsActive == true;
    public bool IsReady => _ready;
    public bool IsInsidePlot => _phase == BotPhase.InsidePlot;
    public int AdmissionApprovedCount => _admissionApprovedCount;
    public int AdmissionDeniedCount => _admissionDeniedCount;

    public BotSession(int index, BotOptions options)
    {
        _index = index;
        _options = options;
        string dataDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "RiftWorld", "AIBots");
        Directory.CreateDirectory(dataDirectory);
        _tokenPath = Path.Combine(dataDirectory, Name.ToLowerInvariant() + ".token");
    }

    public void Connect()
    {
        Console.WriteLine($"[{Name}] Connecting...");
        var builder = DbConnection.Builder()
            .WithUri(_options.ServerUri)
            .WithDatabaseName(_options.Database)
            .WithAutomaticReconnect();

        if (File.Exists(_tokenPath))
        {
            string token = File.ReadAllText(_tokenPath).Trim();
            if (!string.IsNullOrWhiteSpace(token))
            {
                builder = builder.WithToken(token);
                Console.WriteLine($"[{Name}] Reusing this bot's own saved identity token.");
            }
        }

        _connection = builder
            .OnConnect((connection, identity, token) =>
            {
                _connection = connection;
                _identity = identity.ToString();
                SaveToken(token);
                Console.WriteLine($"[{Name}] CONNECTED identity={_identity}");
                AttachReducerCallbacks(connection);
                Subscribe(connection);
            })
            .OnAutomaticReconnect((connection, identity, token) =>
            {
                _connection = connection;
                _identity = identity.ToString();
                _ready = false;
                _joined = false;
                SaveToken(token);
                Console.WriteLine($"[{Name}] RECONNECTED identity={_identity}; restoring WorldStream presence.");
                AttachReducerCallbacks(connection);
            })
            .OnConnectError((error, _) =>
            {
                _ready = false;
                Console.Error.WriteLine($"[{Name}] CONNECT ERROR: {error.Message}");
            })
            .OnDisconnect((_, error, next) =>
            {
                _ready = false;
                string message = error?.Message ?? "connection closed";
                Console.WriteLine($"[{Name}] DISCONNECTED: {message}" + (next is null ? "" : " (reconnecting)"));
            })
            .Build();
    }

    private void AttachReducerCallbacks(DbConnection connection)
    {
        DiscoverPresenceHeartbeat(connection);

        // The handler is attached once per connection instance. It records the real
        // server reducer result so a denied gate entry does not move the bot inside.
        connection.Reducers.OnRequestWorldPlotGateEntry += (context, plotId) =>
        {
            if (!string.Equals(plotId, _options.PlotId, StringComparison.Ordinal)) return;
            lock (_gateResultLock)
            {
                _gateEntryResultSeen = true;
                if (context.Event.Status is Status.Committed)
                {
                    _gateEntryAllowed = true;
                    _gateEntryMessage = "Gate-entry reducer committed.";
                }
                else if (context.Event.Status is Status.Failed(var reason))
                {
                    _gateEntryAllowed = false;
                    _gateEntryMessage = reason?.ToString() ?? "Gate-entry reducer was rejected.";
                }
                else
                {
                    _gateEntryAllowed = false;
                    _gateEntryMessage = "Gate-entry reducer returned an unknown status.";
                }
            }
        };
    }

    private void Subscribe(DbConnection connection)
    {
        connection.SubscriptionBuilder()
            .OnApplied(_ =>
            {
                if (_stopping) return;
                _ready = true;
                _joined = false;
                Console.WriteLine($"[{Name}] SUBSCRIBED; resolving plot {_options.PlotId}.");
            })
            .OnError((_, error) =>
            {
                _ready = false;
                Console.Error.WriteLine($"[{Name}] SUBSCRIPTION ERROR: {error.Message}");
            })
            .SubscribeToAllTables();
    }

    public void Tick(long now)
    {
        _connection?.FrameTick();
        if (!_ready || _connection is null || _stopping) return;

        if (!_enterWorldRequested)
        {
            // Create the normal RPG character row for this bot identity first.
            // This lets level/policy checks treat it like a regular player client.
            _connection.Reducers.EnterWorld(Name, "Mage");
            _enterWorldRequested = true;
            _nextActionAt = now + 900;
            Console.WriteLine($"[{Name}] ENTER WORLD requested; waiting briefly before plot movement.");
            return;
        }

        if (!_joined)
        {
            if (now < _nextActionAt) return;
            if (!TryResolvePlot()) return;
            _x = _startX;
            _y = _centerY;
            _z = _centerZ;
            _connection.Reducers.@WorldStream.JoinWorld(
                Name, _scene, _options.ChunkX, _options.ChunkY, _x, _y, _z, 0f);
            _joined = true;
            _phase = BotPhase.OutsideCooldown;
            _nextActionAt = now + 1200 + (_index * 170);
            _nextPublishAt = now + _options.IntervalMs;
            Console.WriteLine($"[{Name}] WORLD JOIN requested | scene={_scene} | outside gate=({_x:0.00},{_y:0.00},{_z:0.00})");
            return;
        }

        if (now >= _nextPublishAt)
        {
            PublishPosition();
            _nextPublishAt = now + _options.IntervalMs;
        }

        switch (_phase)
        {
            case BotPhase.OutsideCooldown:
                if (now >= _nextActionAt)
                    BeginAdmissionAttempt(now);
                break;

            case BotPhase.WaitingForAdmission:
                PollAdmissionAttempt(now);
                break;

            case BotPhase.InsidePlot:
                PatrolOrExit(now);
                break;
        }
    }

    private bool TryResolvePlot()
    {
        if (_connection is null) return false;

        object db = _connection.Db;
        object? table = GetMember(db, "WorldPlotParcel");
        object? row = EnumerateRows(table).FirstOrDefault(item =>
            string.Equals(ReadString(item, "PlotId"), _options.PlotId, StringComparison.Ordinal));

        if (row is null)
        {
            _lastRuntimeError = "PlotId '" + _options.PlotId + "' is not present in the subscribed WorldPlotParcel table.";
            long now = Environment.TickCount64;
            if (now - _lastMissingPlotReportAt >= 10_000)
            {
                _lastMissingPlotReportAt = now;
                Console.Error.WriteLine($"[{Name}] WAITING: {_lastRuntimeError}");
            }
            return false;
        }

        _minX = ReadFloat(row, "MinX");
        _maxX = ReadFloat(row, "MaxX");
        _minY = ReadFloat(row, "MinY");
        _maxY = ReadFloat(row, "MaxY");
        _minZ = ReadFloat(row, "MinZ");
        _maxZ = ReadFloat(row, "MaxZ");

        if (_maxX < _minX || _maxZ < _minZ || _maxY < _minY)
        {
            _lastRuntimeError = "Plot bounds are invalid (max values are smaller than min values).";
            Console.Error.WriteLine($"[{Name}] ERROR: {_lastRuntimeError}");
            return false;
        }

        _scene = string.IsNullOrWhiteSpace(_options.SceneOverride)
            ? ReadString(row, "SceneId")
            : _options.SceneOverride!;
        if (string.IsNullOrWhiteSpace(_scene))
        {
            _lastRuntimeError = "The plot has no SceneId; pass --scene only when you know the correct scene.";
            Console.Error.WriteLine($"[{Name}] ERROR: {_lastRuntimeError}");
            return false;
        }

        _centerX = (_minX + _maxX) * 0.5f;
        _centerY = (_minY + _maxY) * 0.5f;
        _centerZ = (_minZ + _maxZ) * 0.5f;
        _entryX = Math.Min(_maxX, _minX + Math.Max(0.25f, (_maxX - _minX) * 0.08f));
        _startX = _minX - Math.Max(3.0f, (_maxX - _minX) * 0.12f);
        _radiusX = Math.Max(0.15f, (_maxX - _minX) * 0.20f);
        _radiusZ = Math.Max(0.15f, (_maxZ - _minZ) * 0.20f);

        if (_radiusX > (_maxX - _minX) * 0.35f) _radiusX = (_maxX - _minX) * 0.35f;
        if (_radiusZ > (_maxZ - _minZ) * 0.35f) _radiusZ = (_maxZ - _minZ) * 0.35f;
        _lastRuntimeError = "";

        Console.WriteLine($"[{Name}] TARGET PLOT resolved | {_options.PlotId} | scene={_scene} | X[{_minX:0.##},{_maxX:0.##}] Y[{_minY:0.##},{_maxY:0.##}] Z[{_minZ:0.##},{_maxZ:0.##}]");
        return true;
    }

    private void BeginAdmissionAttempt(long now)
    {
        if (_connection is null) return;

        _pendingRequestId = $"ai-{_index:00}-{Guid.NewGuid():N}";
        _requestStartedAt = now;
        _requestStartedUnixMicros = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 1000L;
        _policyRequestSent = false;
        _admissionRowSeen = false;
        _admissionApproved = false;
        _admissionMessage = "Waiting for WorldPlotGateAdmissionResult.";
        lock (_gateResultLock)
        {
            _gateEntryResultSeen = false;
            _gateEntryAllowed = false;
            _gateEntryMessage = "Waiting for RequestWorldPlotGateEntry.";
        }

        try
        {
            _connection.Reducers.RequestWorldPlotGateAdmission(_options.PlotId, _pendingRequestId);
            _policyRequestSent = true;
            Console.WriteLine($"[{Name}] POLICY ADMISSION requested id={_pendingRequestId}");
        }
        catch (Exception ex)
        {
            _admissionMessage = "Policy admission reducer unavailable: " + ex.GetBaseException().Message;
            Console.Error.WriteLine($"[{Name}] {_admissionMessage}");
        }

        try
        {
            _connection.Reducers.RequestWorldPlotGateEntry(_options.PlotId);
            Console.WriteLine($"[{Name}] GATE ENTRY test requested.");
        }
        catch (Exception ex)
        {
            lock (_gateResultLock)
            {
                _gateEntryResultSeen = true;
                _gateEntryAllowed = false;
                _gateEntryMessage = ex.GetBaseException().Message;
            }
        }

        _phase = BotPhase.WaitingForAdmission;
    }

    private void PollAdmissionAttempt(long now)
    {
        if (_connection is null) return;

        object? admissionTable = GetMember(_connection.Db, "WorldPlotGateAdmissionResult");
        if (admissionTable is not null && !_admissionRowSeen)
        {
            object? result = EnumerateRows(admissionTable).FirstOrDefault(row =>
                string.Equals(ReadString(row, "RequestId"), _pendingRequestId, StringComparison.Ordinal));
            if (result is not null)
            {
                _admissionRowSeen = true;
                _admissionApproved = ReadBool(result, "Approved");
                _admissionMessage = ReadString(result, "Message", _admissionApproved ? "Approved" : "Denied");
            }
        }

        bool gateSeen;
        bool gateAllowed;
        string gateMessage;
        lock (_gateResultLock)
        {
            gateSeen = _gateEntryResultSeen;
            gateAllowed = _gateEntryAllowed;
            gateMessage = _gateEntryMessage;
        }

        // Some gate reducers commit an audit row instead of throwing when a gate
        // rule denies entry. Prefer the server-written audit decision when present.
        if (gateSeen && TryReadGateAuditDecision(out bool auditAllowed, out string auditMessage))
        {
            gateAllowed = auditAllowed;
            gateMessage = auditMessage;
        }

        bool timedOut = now - _requestStartedAt > 9000;
        bool policyComplete = !_policyRequestSent || _admissionRowSeen;
        bool gateComplete = gateSeen;
        if ((!policyComplete || !gateComplete) && !timedOut)
            return;

        // Do not admit on the first response: wait for both independent server
        // decisions, otherwise a fast gate result could race a later policy denial.
        bool policyAllowed = !_policyRequestSent || (_admissionRowSeen && _admissionApproved);
        bool allowed = policyAllowed && gateSeen && gateAllowed;

        if (allowed)
        {
            _admissionApprovedCount++;
            _x = _entryX;
            _z = _centerZ;
            _phase = BotPhase.InsidePlot;
            _phaseStartedAt = now;
            PublishPosition();
            Console.WriteLine($"[{Name}] ADMITTED | {_admissionMessage} | {gateMessage}");
        }
        else
        {
            _admissionDeniedCount++;
            _x = _startX;
            _z = _centerZ;
            _phase = BotPhase.OutsideCooldown;
            _nextActionAt = now + 8500 + (_index * 250);
            PublishPosition();
            string policy = _admissionRowSeen ? _admissionMessage : "No policy result row received";
            string gate = gateSeen ? gateMessage : "No gate-entry result received";
            Console.WriteLine($"[{Name}] DENIED / NOT ADMITTED | policy={policy} | gate={gate}");
        }

        _pendingRequestId = "";
    }

    private bool TryReadGateAuditDecision(out bool allowed, out string message)
    {
        allowed = false;
        message = "";
        if (_connection is null) return false;

        object? auditTable = GetMember(_connection.Db, "WorldPlotGateAudit");
        if (auditTable is null) return false;

        object? latest = EnumerateRows(auditTable)
            .Where(row => string.Equals(ReadString(row, "PlotId"), _options.PlotId, StringComparison.Ordinal))
            .Where(row => string.Equals(ReadString(row, "ActorIdentity"), _identity, StringComparison.OrdinalIgnoreCase))
            .Where(row => ReadLong(row, "CreatedUnixMicroseconds") >= _requestStartedUnixMicros)
            .Where(row =>
            {
                string action = ReadString(row, "Action");
                return action.Contains("entry", StringComparison.OrdinalIgnoreCase) ||
                       action.Contains("admission", StringComparison.OrdinalIgnoreCase);
            })
            .OrderByDescending(row => ReadLong(row, "CreatedUnixMicroseconds"))
            .FirstOrDefault();

        if (latest is null) return false;
        allowed = ReadBool(latest, "Allowed");
        message = ReadString(latest, "Message", allowed ? "Gate audit allowed entry." : "Gate audit denied entry.");
        return true;
    }

    private void PatrolOrExit(long now)
    {
        if (now - _phaseStartedAt > 18_000)
        {
            _x = _startX;
            _z = _centerZ;
            _phase = BotPhase.OutsideCooldown;
            _nextActionAt = now + 4500 + (_index * 180);
            PublishPosition();
            Console.WriteLine($"[{Name}] LEFT PLOT; will request admission again to test re-entry.");
            return;
        }

        double seconds = (now - _phaseStartedAt) / 1000.0;
        double angle = seconds * 0.42 + (_index * (Math.PI * 2.0 / Math.Max(1, _options.Count)));
        _x = Clamp(_centerX + (float)Math.Cos(angle) * _radiusX, _minX, _maxX);
        _z = Clamp(_centerZ + (float)Math.Sin(angle) * _radiusZ, _minZ, _maxZ);
        _y = _centerY;
    }

    private void PublishPosition()
    {
        if (_connection is null || !_ready || !_joined) return;
        _sequence++;
        _connection.Reducers.@WorldStream.UpdateMyPosition(
            _scene, _options.ChunkX, _options.ChunkY, _x, _y, _z, 0f, _sequence);
        PublishPlotPresenceHeartbeat();
    }

    private void DiscoverPresenceHeartbeat(DbConnection connection)
    {
        _presenceHeartbeatMethod = connection.Reducers.GetType()
            .GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .Where(method => !method.IsSpecialName && !method.Name.StartsWith("Invoke", StringComparison.Ordinal))
            .Where(method =>
            {
                string name = method.Name;
                bool presenceName = name.Contains("Presence", StringComparison.OrdinalIgnoreCase) ||
                                    name.Contains("Occupant", StringComparison.OrdinalIgnoreCase);
                bool heartbeatAction = name.Contains("Heartbeat", StringComparison.OrdinalIgnoreCase) ||
                                       name.Contains("Report", StringComparison.OrdinalIgnoreCase) ||
                                       name.Contains("Upsert", StringComparison.OrdinalIgnoreCase) ||
                                       name.Contains("Update", StringComparison.OrdinalIgnoreCase) ||
                                       name.Contains("Pulse", StringComparison.OrdinalIgnoreCase) ||
                                       name.Contains("Publish", StringComparison.OrdinalIgnoreCase) ||
                                       name.Contains("Request", StringComparison.OrdinalIgnoreCase) ||
                                       name.Contains("Touch", StringComparison.OrdinalIgnoreCase);
                bool destructiveOrReadOnly = name.Contains("Delete", StringComparison.OrdinalIgnoreCase) ||
                                              name.Contains("Remove", StringComparison.OrdinalIgnoreCase) ||
                                              name.Contains("Cleanup", StringComparison.OrdinalIgnoreCase) ||
                                              name.Contains("List", StringComparison.OrdinalIgnoreCase) ||
                                              name.Contains("Get", StringComparison.OrdinalIgnoreCase);
                return presenceName && heartbeatAction && !destructiveOrReadOnly;
            })
            .OrderByDescending(method => method.Name.Contains("Heartbeat", StringComparison.OrdinalIgnoreCase))
            .ThenBy(method => method.GetParameters().Length)
            .FirstOrDefault(method => CanBindPresenceParameters(method.GetParameters()));

        if (_presenceHeartbeatMethod is not null)
            Console.WriteLine($"[{Name}] Plot presence heartbeat reducer detected: {_presenceHeartbeatMethod.Name}.");
        else if (!_reportedMissingPresenceHeartbeat)
        {
            _reportedMissingPresenceHeartbeat = true;
            Console.WriteLine($"[{Name}] NOTE: No generated plot-presence heartbeat reducer is available. WorldStream presence and gate admission will still be tested; regenerate current bindings and add the matching presence reducer if you want this headless client to populate WorldPlotGateOccupant directly.");
        }
    }

    private static bool CanBindPresenceParameters(ParameterInfo[] parameters)
    {
        foreach (ParameterInfo parameter in parameters)
        {
            if (parameter.HasDefaultValue) continue;
            Type type = Nullable.GetUnderlyingType(parameter.ParameterType) ?? parameter.ParameterType;
            if (type == typeof(string) || type == typeof(float) || type == typeof(double) ||
                type == typeof(decimal) || type == typeof(int) || type == typeof(uint) ||
                type == typeof(long) || type == typeof(ulong) || type == typeof(bool))
                continue;
            return false;
        }
        return true;
    }

    private void PublishPlotPresenceHeartbeat()
    {
        if (_connection is null || _presenceHeartbeatMethod is null) return;

        try
        {
            _presenceSequence++;
            ParameterInfo[] parameters = _presenceHeartbeatMethod.GetParameters();
            object?[] values = new object?[parameters.Length];
            long nowMicros = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 1000L;

            for (int i = 0; i < parameters.Length; i++)
            {
                ParameterInfo parameter = parameters[i];
                Type type = Nullable.GetUnderlyingType(parameter.ParameterType) ?? parameter.ParameterType;
                string name = (parameter.Name ?? "").ToLowerInvariant();

                if (parameter.HasDefaultValue)
                {
                    values[i] = parameter.DefaultValue;
                    continue;
                }

                if (type == typeof(string))
                {
                    if (name.Contains("plot")) values[i] = _options.PlotId;
                    else if (name.Contains("scene")) values[i] = _scene;
                    else if (name.Contains("identity")) values[i] = _identity;
                    else if (name.Contains("display") || name == "name" || name.Contains("playername")) values[i] = Name;
                    else if (name.Contains("occupant") || name.EndsWith("id", StringComparison.Ordinal)) values[i] = $"riftbot-{_index:00}";
                    else if (name.Contains("reason")) values[i] = "RiftWorld AI test bot";
                    else throw new InvalidOperationException("Unsupported string parameter on " + _presenceHeartbeatMethod.Name + ": " + parameter.Name);
                }
                else if (type == typeof(float))
                {
                    values[i] = name.Contains("yaw") ? 0f : name.EndsWith("x", StringComparison.Ordinal) ? _x : name.EndsWith("y", StringComparison.Ordinal) ? _y : name.EndsWith("z", StringComparison.Ordinal) ? _z : throw new InvalidOperationException("Unknown float parameter: " + parameter.Name);
                }
                else if (type == typeof(double))
                {
                    values[i] = name.Contains("yaw") ? 0d : name.EndsWith("x", StringComparison.Ordinal) ? (double)_x : name.EndsWith("y", StringComparison.Ordinal) ? (double)_y : name.EndsWith("z", StringComparison.Ordinal) ? (double)_z : throw new InvalidOperationException("Unknown double parameter: " + parameter.Name);
                }
                else if (type == typeof(decimal))
                {
                    values[i] = name.EndsWith("x", StringComparison.Ordinal) ? (decimal)_x : name.EndsWith("y", StringComparison.Ordinal) ? (decimal)_y : name.EndsWith("z", StringComparison.Ordinal) ? (decimal)_z : throw new InvalidOperationException("Unknown decimal parameter: " + parameter.Name);
                }
                else if (type == typeof(bool))
                {
                    values[i] = name.Contains("inside") ? IsInsidePlot : true;
                }
                else if (type == typeof(ulong))
                {
                    values[i] = _presenceSequence;
                }
                else if (type == typeof(long))
                {
                    values[i] = name.Contains("time") || name.Contains("unix") ? nowMicros : (long)_presenceSequence;
                }
                else if (type == typeof(uint))
                {
                    values[i] = name.Contains("chunkx") ? (uint)Math.Max(0, _options.ChunkX) :
                                name.Contains("chunky") ? (uint)Math.Max(0, _options.ChunkY) :
                                name.Contains("level") ? 1u : 0u;
                }
                else if (type == typeof(int))
                {
                    values[i] = name.Contains("chunkx") ? _options.ChunkX :
                                name.Contains("chunky") ? _options.ChunkY :
                                name.Contains("level") ? 1 : 0;
                }
            }

            _presenceHeartbeatMethod.Invoke(_connection.Reducers, values);
        }
        catch (Exception ex)
        {
            ReportRuntimeError(new InvalidOperationException("Plot-presence heartbeat could not be sent: " + ex.GetBaseException().Message, ex));
        }
    }

    public int ReadOccupantCount(string plotId)
    {
        if (_connection is null) return -1;
        object? table = GetMember(_connection.Db, "WorldPlotGateOccupant");
        if (table is null)
        {
            if (!_reportedMissingOccupantBinding)
            {
                _reportedMissingOccupantBinding = true;
                Console.WriteLine($"[{Name}] NOTE: WorldPlotGateOccupant is not in the current generated bindings. Regenerate WorldStreamCSharpBindings to inspect the new table from the client.");
            }
            return -1;
        }

        return EnumerateRows(table).Count(row => string.Equals(ReadString(row, "PlotId"), plotId, StringComparison.Ordinal));
    }

    public int ReadWorldPlayerCount()
    {
        if (_connection is null) return -1;
        object? worldStream = GetMember(_connection.Db, "WorldStream");
        object? playerTable = GetMember(worldStream, "WorldPlayer");
        if (playerTable is null) return -1;
        return EnumerateRows(playerTable).Count(row =>
            string.Equals(ReadString(row, "Scene"), _scene, StringComparison.Ordinal));
    }

    public void ReportRuntimeError(Exception ex)
    {
        string message = ex.GetBaseException().Message;
        if (string.Equals(message, _lastRuntimeError, StringComparison.Ordinal)) return;
        _lastRuntimeError = message;
        Console.Error.WriteLine($"[{Name}] BOT ERROR: {message}");
    }

    public void PumpOnly() => _connection?.FrameTick();

    public void Stop()
    {
        if (_stopping) return;
        _stopping = true;
        _ready = false;
        if (_connection is null) return;

        try
        {
            if (_joined)
                _connection.Reducers.@WorldStream.LeaveWorld();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[{Name}] LeaveWorld: {ex.GetBaseException().Message}");
        }
    }

    public void Disconnect()
    {
        try { _connection?.Disconnect(); }
        catch (Exception ex) { Console.Error.WriteLine($"[{Name}] Disconnect: {ex.GetBaseException().Message}"); }
        _connection = null;
    }

    private void SaveToken(string token)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_tokenPath)!);
            File.WriteAllText(_tokenPath, token);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[{Name}] Could not save its private token: {ex.Message}");
        }
    }

    private static IEnumerable<object> EnumerateRows(object? table)
    {
        if (table is null) yield break;
        MethodInfo? iter = table.GetType().GetMethod("Iter", BindingFlags.Instance | BindingFlags.Public,
            binder: null, types: Type.EmptyTypes, modifiers: null);
        if (iter?.Invoke(table, null) is not IEnumerable rows) yield break;
        foreach (object? row in rows)
            if (row is not null) yield return row;
    }

    private static object? GetMember(object? instance, string name)
    {
        if (instance is null) return null;
        Type type = instance.GetType();
        return type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public)?.GetValue(instance)
            ?? type.GetField(name, BindingFlags.Instance | BindingFlags.Public)?.GetValue(instance);
    }

    private static string ReadString(object row, string name, string fallback = "")
    {
        object? value = GetMember(row, name);
        return value is null ? fallback : Convert.ToString(value, CultureInfo.InvariantCulture) ?? fallback;
    }

    private static float ReadFloat(object row, string name)
    {
        object? value = GetMember(row, name);
        if (value is null) throw new InvalidOperationException("Plot is missing bound " + name + ".");
        return Convert.ToSingle(value, CultureInfo.InvariantCulture);
    }

    private static long ReadLong(object row, string name)
    {
        object? value = GetMember(row, name);
        try { return value is null ? 0L : Convert.ToInt64(value, CultureInfo.InvariantCulture); }
        catch { return 0L; }
    }

    private static bool ReadBool(object row, string name)
    {
        object? value = GetMember(row, name);
        return value is not null && Convert.ToBoolean(value, CultureInfo.InvariantCulture);
    }

    private static float Clamp(float value, float min, float max) =>
        Math.Min(max, Math.Max(min, value));
}
