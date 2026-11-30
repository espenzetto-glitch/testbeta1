$ErrorActionPreference = 'Stop'

$projectRoot = $PSScriptRoot
$worldScriptPath = Join-Path $projectRoot 'samples\Game3D\Scripts\World\_1.cs'
$playerSourcePath = Join-Path $projectRoot 'PlayerController.cs'
$playerTargetPath = Join-Path $projectRoot 'samples\Game3D\Scripts\Player\PlayerController.cs'

if (-not (Test-Path -LiteralPath $worldScriptPath -PathType Leaf)) {
    throw "Could not find $worldScriptPath. Extract this package into the inner 'Ny mappe (49)' project folder, the folder that contains 'samples'."
}
if (-not (Test-Path -LiteralPath $playerSourcePath -PathType Leaf)) {
    throw "PlayerController.cs is missing beside this installer. Extract the complete ZIP again."
}

$worldText = [System.IO.File]::ReadAllText($worldScriptPath)
$worldText = $worldText -replace "`r`n", "`n"
$alreadyPatched = $worldText.Contains('PLAYER_SOCIAL_INTEGRATION_BEGIN')

if (-not $alreadyPatched) {
    function Replace-ExactlyOnce {
        param(
            [string] $Text,
            [string] $Old,
            [string] $New,
            [string] $Description
        )
        $count = ([regex]::Matches($Text, [regex]::Escape($Old))).Count
        if ($count -ne 1) {
            throw "Safe patch stopped: expected exactly one match for '$Description', found $count. No source files have been changed. Your _1.cs may have been customized or may be a different revision."
        }
        return $Text.Replace($Old, $New)
    }

    $oldStart = @'
    public override void Start()
    {
        Console.WriteLine("[Kingdom Social] System started (v3 - visual effects)");
        Load();
    }
'@
    $newStart = @'
    public override void Start()
    {
        Console.WriteLine("[Kingdom Social] System started (v3 - visual effects + player)");
        Load();
        EnsurePlayer();
    }
'@
    $worldText = Replace-ExactlyOnce $worldText $oldStart $newStart 'WorldScript.Start()'

    $oldSceneLoaded = @'
    public override void OnSceneLoaded(string scene)
    {
        Console.WriteLine($"[Kingdom] Scene loaded: {scene}");
    }
'@
    $newSceneLoaded = @'
    public override void OnSceneLoaded(string scene)
    {
        EnsurePlayer();
        Console.WriteLine($"[Kingdom] Scene loaded: {scene}");
    }
'@
    $worldText = Replace-ExactlyOnce $worldText $oldSceneLoaded $newSceneLoaded 'WorldScript.OnSceneLoaded()'

    $oldUpdateEffectsCall = @'
        UpdateEffects(dt);
'@
    $newUpdateEffectsCall = @'
        UpdateEffects(dt);
        ProcessPlayerInteraction();
'@
    $worldText = Replace-ExactlyOnce $worldText $oldUpdateEffectsCall $newUpdateEffectsCall 'WorldScript.Update() effect call'

    $oldEffectPosition = @'
            if (dx != 0f || dy != 0f || dz != 0f)
            {
                var t = obj.Transform;
                var p = t.Position;
                t.Position = new Vector3(p.X + dx, p.Y + dy, p.Z + dz);
            }
'@
    $newEffectPosition = @'
            // The player controller owns jump height; feed social hops into its additive offset.
            if (dy != 0f && obj.GetComponent<PlayerController>() is { } playerController)
            {
                playerController.AddSocialVerticalOffset(dy);
                dy = 0f;
            }

            if (dx != 0f || dy != 0f || dz != 0f)
            {
                var t = obj.Transform;
                var p = t.Position;
                t.Position = new Vector3(p.X + dx, p.Y + dy, p.Z + dz);
            }
'@
    $worldText = Replace-ExactlyOnce $worldText $oldEffectPosition $newEffectPosition 'UpdateEffects() transform application'

    $oldEnsureKingdom = @'
    private void EnsureKingdom(string npcName)
    {
        if (_npcKingdom.ContainsKey(npcName)) return;
        _npcKingdom[npcName] = Kingdoms[StableHash(npcName) % Kingdoms.Length];
    }
'@
    $newEnsureKingdom = @'
    private void EnsureKingdom(string npcName)
    {
        // Player kingdom is editable on PlayerController and is kept in the same kingdom table as NPCs.
        if (World.Find(npcName)?.GetComponent<PlayerController>() is { } player)
        {
            _npcKingdom[npcName] = string.IsNullOrWhiteSpace(player.Kingdom)
                ? Kingdoms[StableHash(npcName) % Kingdoms.Length]
                : player.Kingdom;
            return;
        }

        if (_npcKingdom.ContainsKey(npcName)) return;
        _npcKingdom[npcName] = Kingdoms[StableHash(npcName) % Kingdoms.Length];
    }
'@
    $worldText = Replace-ExactlyOnce $worldText $oldEnsureKingdom $newEnsureKingdom 'EnsureKingdom()'

    $ensurePlayerBlock = @'
    // PLAYER_SOCIAL_INTEGRATION_BEGIN
    // The player is created in the same World as the NPCs and uses the same relationship/visual-effect system.
    private void EnsurePlayer()
    {
        var player = World.Find("Player");

        if (player is null)
        {
            player = World.CreatePrimitive(
                "Cylinder",
                new Color(70, 140, 255, 255),
                new Vector3(0f, 0.9f, -4f));

            player.Name = "Player";
            player.Transform.Scale = new Vector3(0.7f, 1.8f, 0.7f);
        }

        if (player.GetComponent<MeshRenderer>() is null)
        {
            player.AddComponent(new MeshRenderer
            {
                PrimitiveName = "Cylinder",
                Tint = new Color(70, 140, 255, 255)
            });
        }

        if (player.GetComponent<PlayerController>() is null)
            player.AddComponent(new PlayerController());
    }

'@
    $oldLifecycleMarker = '    // -------------------- LIFECYCLE --------------------'
    $worldText = Replace-ExactlyOnce $worldText $oldLifecycleMarker ($ensurePlayerBlock + $oldLifecycleMarker) 'lifecycle insertion point'

    $playerInteractionBlock = @'
    // ---------------- PLAYER INTERACTIONS ----------------
    // The player uses the same C# 15 Interaction union and the same ApplyPersonal/ApplyKingdom rules as NPCs.
    private void ProcessPlayerInteraction()
    {
        var player = World.Objects.FirstOrDefault(o =>
            !o.Destroyed && o.Active &&
            o.GetComponent<PlayerController>() is not null);

        if (player is null) return;
        var controller = player.GetComponent<PlayerController>()!;

        var nearest = World.Objects
            .Where(o => !o.Destroyed && o.Active && o != player &&
                        o.Name is not null &&
                        o.Name.StartsWith(CastPrefix, StringComparison.OrdinalIgnoreCase))
            .Select(o => new
            {
                Object = o,
                Distance = Vector3.Distance(player.Transform.Position, o.Transform.Position)
            })
            .Where(x => x.Distance <= controller.InteractionRange)
            .OrderBy(x => x.Distance)
            .FirstOrDefault();

        if (nearest is null) return;

        if (!controller.TryConsumeSocialAction(out Interaction action)) return;

        var npc = nearest.Object;
        EnsureKingdom(player.Name);
        EnsureKingdom(npc.Name);

        // Kingdom-level actions use the same kingdom relation union and transition method as NPCs.
        if (action is OfferAlliance or DeclareWar)
        {
            string playerKingdom = _npcKingdom[player.Name];
            string npcKingdom = _npcKingdom[npc.Name];

            if (playerKingdom == npcKingdom)
            {
                Console.WriteLine($"[Player Kingdom] {player.Name} and {npc.Name} already belong to {playerKingdom}.");
                return;
            }

            var currentRelation = GetKingdomRelation(playerKingdom, npcKingdom);
            var newRelation = ApplyKingdom(currentRelation, action);
            SetKingdomRelation(playerKingdom, npcKingdom, newRelation);

            Console.WriteLine($"[Player Kingdom] {playerKingdom} & {npcKingdom}: {currentRelation} -> {newRelation} via {action}");

            if (KingdomToString(currentRelation) != KingdomToString(newRelation))
            {
                if (newRelation is War or EternalWar)
                {
                    AddFx(player.Name, FxKind.Spin, 1.4f);
                    AddFx(npc.Name, FxKind.Spin, 1.4f);
                }
                else if (newRelation is Hostile)
                {
                    AddFx(player.Name, FxKind.Shake, 0.8f);
                    AddFx(npc.Name, FxKind.Shake, 0.8f);
                }
                else
                {
                    AddFx(player.Name, FxKind.Hop, 1f);
                    AddFx(npc.Name, FxKind.Hop, 1f);
                }
            }
            return;
        }

        // Personal actions update the same Bond union and saved relationship dictionary.
        var currentBond = GetBond(player.Name, npc.Name);
        var newBond = ApplyPersonal(currentBond, action);
        SetBond(player.Name, npc.Name, newBond);

        Console.WriteLine($"[Player Social] {player.Name} & {npc.Name}: {currentBond} -> {newBond} via {action}");

        var pa = player.Transform.Position;
        var pb = npc.Transform.Position;
        float dirA = pb.X - pa.X;
        float dirB = Is2D ? pb.Y - pa.Y : pb.Z - pa.Z;
        float len = MathF.Sqrt(dirA * dirA + dirB * dirB);

        if (len > 0.0001f)
        {
            dirA /= len;
            dirB /= len;
        }
        else
        {
            dirA = 1f;
            dirB = 0f;
            len = 0f;
        }

        if (action is ChallengeToDuel)
        {
            AddFx(player.Name, FxKind.Spin, 1.0f);
            AddFx(npc.Name, FxKind.Spin, 1.0f);
        }

        if (BondToString(currentBond) == BondToString(newBond)) return;

        int delta = BondRank(newBond) - BondRank(currentBond);
        if (delta > 0)
        {
            var hop = BondRank(newBond) >= 5 ? FxKind.BigHop : FxKind.Hop;
            AddFx(player.Name, hop, 1.0f);
            AddFx(npc.Name, hop, 1.0f);

            if (len > MinTogetherDist)
            {
                AddFx(player.Name, FxKind.Move, 1.2f, dirA, dirB);
                AddFx(npc.Name, FxKind.Move, 1.2f, -dirA, -dirB);
            }
        }
        else if (delta < 0)
        {
            AddFx(player.Name, FxKind.Shake, 0.8f);
            AddFx(npc.Name, FxKind.Shake, 0.8f);
            AddFx(player.Name, FxKind.Move, 1.2f, -dirA, -dirB);
            AddFx(npc.Name, FxKind.Move, 1.2f, dirA, dirB);
        }
    }
    // PLAYER_SOCIAL_INTEGRATION_END

'@
    $oldBondRankMarker = '    // Higher = closer bond, negative = hostile'
    $worldText = Replace-ExactlyOnce $worldText $oldBondRankMarker ($playerInteractionBlock + $oldBondRankMarker) 'player interaction insertion point'
}

# Never overwrite an existing PlayerController.cs; this prevents loss of any custom work.
if (Test-Path -LiteralPath $playerTargetPath -PathType Leaf) {
    throw "PlayerController.cs already exists at $playerTargetPath. Nothing was overwritten. Rename or back up your existing file before running this installer."
}

# All validation and in-memory patching has succeeded. Back up the original WorldScript before writing.
$timestamp = Get-Date -Format 'yyyyMMdd_HHmmss'
$backupPath = "$worldScriptPath.backup_$timestamp"
Copy-Item -LiteralPath $worldScriptPath -Destination $backupPath

$playerDirectory = Split-Path -Parent $playerTargetPath
New-Item -ItemType Directory -Path $playerDirectory -Force | Out-Null

$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
if (-not $alreadyPatched) {
    [System.IO.File]::WriteAllText($worldScriptPath, $worldText, $utf8NoBom)
}
Copy-Item -LiteralPath $playerSourcePath -Destination $playerTargetPath

Write-Host ''
Write-Host 'SharpEngine player integration installed.' -ForegroundColor Green
Write-Host "WorldScript backup: $backupPath"
Write-Host "Added component:    $playerTargetPath"
Write-Host ''
Write-Host 'The existing Bond, KingdomRelation and Interaction C# 15 unions were kept.' -ForegroundColor Cyan
Write-Host 'Open SharpEngine, press Ctrl+S in the script editor to compile, then press F5 to play.'
