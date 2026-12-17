/// <summary>
/// Third-person player controller for SharpEngine.
/// Uses the project's C# 15 Interaction union declared in Scripts/World/_1.cs.
/// Camera is a separate GameObject because SharpEngine does not currently
/// use parent/child Transform hierarchies.
/// </summary>
public sealed class PlayerController : Component
{
    // RIFTWORLD_3D_MOVEMENT_SYNC_STATE_V1
    public static Vector3 RiftWorldNetworkPosition { get; private set; }
    public static bool RiftWorldInputEnabled { get; set; } = true;
    // RIFTWORLD_GAME3D_AI_BOT_CONTROL_V1
    public static bool RiftWorldAiEnabled { get; set; }
    public static bool RiftWorldAiTargetActive { get; set; }
    public static float RiftWorldAiTargetX { get; set; }
    public static float RiftWorldAiTargetZ { get; set; }

    // WORLDSTREAM_SINGLE_LOCAL_PLAYER_GUARD: all merged scenes share one World.
    private static readonly object LocalPlayerClaimGate = new();
    private static SharpEngine.Graphics3D.World? _claimedLocalPlayerWorld;
    private static GameObject? _claimedLocalPlayerObject;
    // Movement
    public float MoveSpeed { get; set; } = 4.5f;
    public float SprintMultiplier { get; set; } = 1.7f;
    public float JumpSpeed { get; set; } = 5.5f;
    public float Gravity { get; set; } = 18f;

    // Third-person camera
    public float CameraDistance { get; set; } = 5.5f;
    public float CameraLift { get; set; } = 0.65f;
    public float CameraFocusHeight { get; set; } = 0.8f;
    public float CameraSmoothing { get; set; } = 14f;
    public float CameraSensitivity { get; set; } = 0.14f;
    public float CameraPitch { get; set; } = 16f;
    public float FieldOfView { get; set; } = 65f;
    public string CameraName { get; set; } = "Player Camera";

    // Social participation
    public float InteractionRange { get; set; } = 4f;
    public string Kingdom { get; set; } = "Northfire";

    private GameObject? _camera;
    private float _yaw;
    private float _pitch = 16f;
    private float _groundY;
    private float _jumpHeight;
    private float _verticalSpeed;
    private float _socialVerticalOffset;
    private bool _jumping;
    private bool _looking;
    private bool _skipMouseDelta;

    // This is the C# 15 union from the existing WorldScript, not a second action enum.
    private Interaction _pendingAction = new Chat();
    private bool _hasPendingAction;

    public override void Start()
    {
        if (!TryClaimLocalPlayer()) return;
        ApplySharedTestSpawnOffset();
        _groundY = Transform.Position.Y;
        _yaw = Transform.EulerAngles.Y;
        _pitch = CameraPitch;
        SetupCamera();
        UpdateCamera(0f);
        Console.WriteLine("[Player] Third-person controller started");
    }

    // RIFTWORLD_PERSISTED_WORLDPLAYER_CONTROLLER_RESTORE_V1
    // Called by WorldStreamMultiplayerBridge after its subscribed WorldPlayer row is available.
    // Updating _groundY as well as Transform.Position prevents UpdateMovement from
    // snapping the restored character back to the authored scene spawn height.
    public void RestoreSavedWorldPosition(Vector3 position, float yaw)
    {
        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) ||
            !float.IsFinite(position.Z) || !float.IsFinite(yaw))
            return;

        if (_looking)
        {
            Platform.Input.CaptureMouse(false);
            _looking = false;
        }

        Transform.Position = position;
        var angles = Transform.EulerAngles;
        angles.Y = yaw;
        Transform.EulerAngles = angles;

        _groundY = position.Y;
        _yaw = yaw;
        _pitch = CameraPitch;
        _jumpHeight = 0f;
        _verticalSpeed = 0f;
        _jumping = false;
        _skipMouseDelta = true;
        RiftWorldNetworkPosition = position;

        if (_camera is null || _camera.Destroyed)
            SetupCamera();
        UpdateCamera(0f);
        Console.WriteLine($"[Player] Restored saved world position ({position.X:0.00}, {position.Y:0.00}, {position.Z:0.00}) yaw={yaw:0.0}");
    }

    private static int SharedSpawnProfileSlot()
    {
        string explicitSlotText = Environment.GetEnvironmentVariable("RIFTWORLD_SHARED_SPAWN_SLOT") ?? string.Empty;
        if (int.TryParse(explicitSlotText, out int explicitSlot) && explicitSlot >= 0)
            return explicitSlot % 32;
        string profile = Environment.GetEnvironmentVariable("RIFTWORLD_PROFILE") ?? "default";
        int slot = 0;
        foreach (char character in profile)
            slot = (slot * 31 + char.ToUpperInvariant(character)) % 5;
        return slot;
    }

    private void ApplySharedTestSpawnOffset()
    {
        if (!string.Equals(
            Environment.GetEnvironmentVariable("RIFTWORLD_SHARED_SPAWN"),
            "1",
            StringComparison.OrdinalIgnoreCase))
            return;

        string profile = Environment.GetEnvironmentVariable("RIFTWORLD_PROFILE") ?? "default";
        var spawn = Transform.Position;
        spawn.X += SharedSpawnProfileSlot() * 1.5f;
        Transform.Position = spawn;
        Console.WriteLine($"[Player] Shared test spawn: profile={profile}, position=({spawn.X:0.0}, {spawn.Y:0.0}, {spawn.Z:0.0})");
    }
    private void SetupCamera()
    {
        // Reuse the active scene's existing camera whenever one exists.
        _camera = World.Objects.FirstOrDefault(o =>
            o != GameObject &&
            o.Active &&
            !o.Destroyed &&
            o.GetComponent<CameraComponent>() is not null);

        if (_camera is null)
        {
            _camera = World.Instantiate(CameraName, Transform.Position);
            _camera.AddComponent(new CameraComponent());
        }

        // The player camera is the only enabled game camera.
        foreach (var obj in World.Objects)
        {
            if (obj.GetComponent<CameraComponent>() is { } camera)
                camera.Enabled = ReferenceEquals(obj, _camera);

            // Prevent the old free-fly camera from fighting the player camera.
            if (obj.GetComponent<FlyCamera>() is { } fly)
                fly.Enabled = false;
        }

        _camera.Active = true;
        var cameraComponent = _camera.GetComponent<CameraComponent>();
        if (cameraComponent is null)
            cameraComponent = _camera.AddComponent(new CameraComponent());

        cameraComponent.Enabled = true;
        cameraComponent.FieldOfView = FieldOfView;
    }

    public override void Update(float dt)
    {
        if (_camera is null || _camera.Destroyed)
            SetupCamera();

        UpdateLook();
        ReadSocialInput();
        UpdateMovement(dt);
        UpdateCamera(dt);
    }

    private void UpdateMovement(float dt)
    {
        float radians = _yaw * MathF.PI / 180f;
        var forward = new Vector3(MathF.Sin(radians), 0f, -MathF.Cos(radians));
        var right = new Vector3(MathF.Cos(radians), 0f, MathF.Sin(radians));
        var movement = Vector3.Zero;

        // RIFTWORLD_GAME3D_AI_BOT_CONTROL_V1: AI steering has priority only for explicitly launched bot clients.
        if (RiftWorldInputEnabled && RiftWorldAiEnabled && RiftWorldAiTargetActive)
        {
            var aiDelta = new Vector3(RiftWorldAiTargetX - Transform.Position.X, 0f, RiftWorldAiTargetZ - Transform.Position.Z);
            if (aiDelta.LengthSquared() > 0.01f)
                movement = Vector3.Normalize(aiDelta);
        }
        else if (RiftWorldInputEnabled)
        {
            if (Platform.Input.IsKeyDown(KeyboardKey.W)) movement += forward;
            if (Platform.Input.IsKeyDown(KeyboardKey.S)) movement -= forward;
            if (Platform.Input.IsKeyDown(KeyboardKey.D)) movement += right;
            if (Platform.Input.IsKeyDown(KeyboardKey.A)) movement -= right;
        }

        if (movement.LengthSquared() > 0.0001f)
        {
            movement = Vector3.Normalize(movement);
            float speed = MoveSpeed;
            if (Platform.Input.IsKeyDown(KeyboardKey.LeftShift))
                speed *= SprintMultiplier;

            var position = Transform.Position + movement * speed * dt;
            Transform.Position = new Vector3(position.X, Transform.Position.Y, position.Z);

            // Turn the visible player body toward the direction of travel.
            float facingYaw = MathF.Atan2(-movement.X, -movement.Z) * 180f / MathF.PI;
            var angles = Transform.EulerAngles;
            angles.Y = facingYaw;
            Transform.EulerAngles = angles;
        }

        if (RiftWorldInputEnabled && KeyEvents.WasPressed(KeyboardKey.Space) && !_jumping)
        {
            _jumping = true;
            _verticalSpeed = JumpSpeed;
        }

        if (_jumping)
        {
            _jumpHeight += _verticalSpeed * dt;
            _verticalSpeed -= Gravity * dt;

            if (_jumpHeight <= 0f)
            {
                _jumpHeight = 0f;
                _verticalSpeed = 0f;
                _jumping = false;
            }
        }

        // Social hop effects are kept separate from the player's normal jump.
        // This prevents PlayerController from cancelling the WorldScript animation.
        var finalPosition = Transform.Position;
        finalPosition.Y = _groundY + _jumpHeight + _socialVerticalOffset;
        Transform.Position = finalPosition;
        RiftWorldNetworkPosition = Transform.Position; // RIFTWORLD_3D_MOVEMENT_SYNC_STATE_V1
    }

    private void UpdateLook()
    {
        bool rightMouse = Platform.Input.IsMouseDown(MouseButton.Right);

        if (rightMouse && !_looking)
        {
            Platform.Input.CaptureMouse(true);
            _looking = true;
            _skipMouseDelta = true;
        }
        else if (!rightMouse && _looking)
        {
            Platform.Input.CaptureMouse(false);
            _looking = false;
        }

        if (!_looking) return;

        var mouse = Platform.Input.MouseDelta;
        if (_skipMouseDelta)
        {
            _skipMouseDelta = false;
            mouse = Vector2.Zero;
        }

        _yaw -= mouse.X * CameraSensitivity;
        _pitch = Math.Clamp(_pitch - mouse.Y * CameraSensitivity, 5f, 60f);
    }

    private void UpdateCamera(float dt)
    {
        if (_camera is null || _camera.Destroyed) return;

        float yawRadians = _yaw * MathF.PI / 180f;
        float pitchRadians = _pitch * MathF.PI / 180f;
        var horizontalForward = new Vector3(MathF.Sin(yawRadians), 0f, -MathF.Cos(yawRadians));
        var focus = Transform.Position + Vector3.UnitY * CameraFocusHeight;

        var desiredPosition = focus
            - horizontalForward * (CameraDistance * MathF.Cos(pitchRadians))
            + Vector3.UnitY * (CameraLift + CameraDistance * MathF.Sin(pitchRadians));

        float blend = dt <= 0f ? 1f : 1f - MathF.Exp(-CameraSmoothing * dt);
        _camera.Transform.Position = Vector3.Lerp(_camera.Transform.Position, desiredPosition, blend);
        _camera.Transform.LookAt(focus);
    }

    private void ReadSocialInput()
    {
        if (!RiftWorldInputEnabled) return;
        // E is intentionally unused because the default ScenePortal interaction key is E.
        if (KeyEvents.WasPressed(KeyboardKey.F)) QueueAction(new Chat());
        else if (KeyEvents.WasPressed(KeyboardKey.J)) QueueAction(new Joke(true));
        else if (KeyEvents.WasPressed(KeyboardKey.G)) QueueAction(new Gift("Flower", 10));
        else if (KeyEvents.WasPressed(KeyboardKey.H)) QueueAction(new Hug());
        else if (KeyEvents.WasPressed(KeyboardKey.R)) QueueAction(new Flirt(true));
        else if (KeyEvents.WasPressed(KeyboardKey.K)) QueueAction(new Kiss());
        else if (KeyEvents.WasPressed(KeyboardKey.P)) QueueAction(new ProposeMarriage());
        else if (KeyEvents.WasPressed(KeyboardKey.Q)) QueueAction(new Argue());
        else if (KeyEvents.WasPressed(KeyboardKey.V)) QueueAction(new ChallengeToDuel());
        else if (KeyEvents.WasPressed(KeyboardKey.N)) QueueAction(new OfferAlliance());
        else if (KeyEvents.WasPressed(KeyboardKey.U)) QueueAction(new DeclareWar());
    }

    private void QueueAction(Interaction action)
    {
        _pendingAction = action;
        _hasPendingAction = true;
    }

    public bool TryConsumeSocialAction(out Interaction action)
    {
        if (!_hasPendingAction)
        {
            action = new Chat();
            return false;
        }

        action = _pendingAction;
        _hasPendingAction = false;
        return true;
    }

    /// <summary>Called by the WorldScript's visual-effect system to animate a player hop.</summary>
    public void AddSocialVerticalOffset(float delta)
    {
        if (float.IsFinite(delta))
            _socialVerticalOffset += delta;
    }

    public override void OnDestroy()
    {
        if (_looking)
            Platform.Input.CaptureMouse(false);

        lock (LocalPlayerClaimGate)
        {
            if (ReferenceEquals(_claimedLocalPlayerWorld, World) &&
                ReferenceEquals(_claimedLocalPlayerObject, GameObject))
            {
                _claimedLocalPlayerWorld = null;
                _claimedLocalPlayerObject = null;
            }
        }
    }

    // A streamed scene can contain a saved Player object of its own. Do not let
    // those copies acquire input or create competing third-person cameras.
    private bool TryClaimLocalPlayer()
    {
        lock (LocalPlayerClaimGate)
        {
            bool ownerIsAlive =
                ReferenceEquals(_claimedLocalPlayerWorld, World) &&
                _claimedLocalPlayerObject is not null &&
                !_claimedLocalPlayerObject.Destroyed &&
                World.Objects.Any(o => ReferenceEquals(o, _claimedLocalPlayerObject));

            if (!ownerIsAlive)
            {
                _claimedLocalPlayerWorld = World;
                _claimedLocalPlayerObject = GameObject;
                Console.WriteLine("[Player] Claimed the single local-player slot for this merged World");
                return true;
            }

            if (ReferenceEquals(_claimedLocalPlayerObject, GameObject))
                return true;
        }

        Console.WriteLine("[Player] Removing duplicate PlayerController from a streamed scene: " + GameObject.Name);
        World.Destroy(GameObject);
        return false;
    }
}

