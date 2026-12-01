// Additive patch for the existing PlayerController.cs.
// Install-WorldStreamPlayerLifecycleRepair.ps1 applies this while preserving all
// existing movement, camera, social, shared-spawn and RPG integration code.

// Add inside PlayerController:
private static readonly object LocalPlayerClaimGate = new();
private static SharpEngine.Graphics3D.World? _claimedLocalPlayerWorld;
private static GameObject? _claimedLocalPlayerObject;

// First line of PlayerController.Start():
if (!TryClaimLocalPlayer()) return;

// Add inside PlayerController:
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

// OnDestroy() also clears the claim when the authoritative player is destroyed.
