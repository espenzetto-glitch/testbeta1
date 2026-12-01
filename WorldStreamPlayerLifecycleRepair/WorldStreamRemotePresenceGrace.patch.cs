// Add to WorldStreamMultiplayerBridge.
private const long RemoteMissingGraceMs = 8_000;
private readonly Dictionary<string, long> _remoteLastSeenAt = new(StringComparer.Ordinal);

// Each time a remote entity is accepted from WorldPlayer / WorldEntity:
_remoteLastSeenAt[remoteEntityId] = now; // WorldPlayer path
_remoteLastSeenAt[row.EntityId] = now;    // legacy WorldEntity path

// After building visibleRemoteIds, before destroying remote proxy objects:
foreach (KeyValuePair<string, long> cached in _remoteLastSeenAt.ToList())
{
    if (visibleRemoteIds.Contains(cached.Key))
        continue;

    GameObject? existingRemote = FindLinkedObject(world, cached.Key);
    if (now - cached.Value <= RemoteMissingGraceMs &&
        existingRemote is not null && !existingRemote.Destroyed)
    {
        visibleRemoteIds.Add(cached.Key);
    }
    else
    {
        _remoteLastSeenAt.Remove(cached.Key);
    }
}

RemotePlayerCount = visibleRemoteIds.Count;
