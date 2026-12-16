[CmdletBinding()]
param(
    [string]$RepoRoot = "E:\mmorpggo\testbeta1",
    [string]$Game3DRoot = "E:\mmorpggo\testbeta1\Ny mappe (49)\samples\Game3D",
    [string]$SpacetimeDbRoot = "E:\Ny mappe (65)\my-spacetime-app\spacetimedb",
    [switch]$DryRun
)

$ErrorActionPreference = "Stop"
$PackageRoot = $PSScriptRoot

function Read-Text([string]$Path) {
    return [System.IO.File]::ReadAllText($Path)
}

function Assert-Contains([string]$Text, [string]$Needle, [string]$Description) {
    if (-not $Text.Contains($Needle)) {
        throw "Required source anchor was not found: $Description"
    }
}

function Replace-Once([string]$Text, [string]$Old, [string]$New, [string]$Description) {
    $first = $Text.IndexOf($Old, [System.StringComparison]::Ordinal)
    if ($first -lt 0) { throw "Patch anchor missing: $Description" }
    $second = $Text.IndexOf($Old, $first + $Old.Length, [System.StringComparison]::Ordinal)
    if ($second -ge 0) { throw "Patch anchor is ambiguous (appears more than once): $Description" }
    return $Text.Substring(0, $first) + $New + $Text.Substring($first + $Old.Length)
}

function Backup-File([string]$Path, [string]$BackupRoot, [string]$Label) {
    $destination = Join-Path $BackupRoot $Label
    $parent = Split-Path -Parent $destination
    New-Item -ItemType Directory -Path $parent -Force | Out-Null
    Copy-Item -LiteralPath $Path -Destination $destination -Force
}

$BackendProject = Join-Path $SpacetimeDbRoot "StdbModule.csproj"
$PresencePartial = Join-Path $SpacetimeDbRoot "WorldPlotGatePresence.Module.partial.cs"
$BusPath = Join-Path $Game3DRoot "RiftWorldCommandBus.cs"
$WorkspacePath = Join-Path $Game3DRoot "RiftWorldDynamicAdmin\PlotOwner\RiftWorldPlotOwnerWorkspace.cs"
$LibrarySource = Join-Path $PackageRoot "Backend\RiftWorldPlotPresenceAutomation"
$RootSource = Join-Path $PackageRoot "Backend\Root"

foreach ($path in @($BackendProject, $PresencePartial, $BusPath, $WorkspacePath)) {
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Required project file is missing: $path"
    }
}
foreach ($path in @(
    (Join-Path $LibrarySource "RiftWorldPlotPresenceAutomation.csproj"),
    (Join-Path $LibrarySource "Module.cs"),
    (Join-Path $RootSource "RiftWorldPlotPresenceAutomation.Namespace.cs"),
    (Join-Path $RootSource "WorldPlotPresenceAutomation.Module.partial.cs")
)) {
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Package source file is missing: $path"
    }
}

$projectText = Read-Text $BackendProject
$presenceText = Read-Text $PresencePartial
$busText = Read-Text $BusPath
$workspaceText = Read-Text $WorkspacePath
$libraryProjectText = Read-Text (Join-Path $LibrarySource "RiftWorldPlotPresenceAutomation.csproj")

# Require the existing RiftWorld C# 15 host compiler profile. Never rewrite it.
if ($projectText -notmatch '<TargetFramework>\s*net10\.0\s*</TargetFramework>') {
    throw "The main backend must keep its existing net10.0 target for SpacetimeDB 2.17.0. Nothing was changed."
}
if ($projectText -notmatch '<LangVersion>\s*15\.0\s*</LangVersion>') {
    throw "The main backend is not configured for the expected C# 15 host profile (LangVersion 15.0). Nothing was changed."
}
if ($projectText -notmatch 'PackageReference\s+Include="Microsoft\.Net\.Compilers\.Toolset"\s+Version="5\.12\.0"') {
    throw "The expected Microsoft.Net.Compilers.Toolset 5.12.0 reference was not found. Preserve the existing compiler configuration and resolve this before installing."
}

# SpacetimeDB's current C# submodule guide specifies C# 14 for the submodule assembly.
# This is a separate project compilation; do not set LangVersion globally on the build.
if ($libraryProjectText -notmatch '<TargetFramework>\s*net10\.0\s*</TargetFramework>' -or
    $libraryProjectText -notmatch '<LangVersion>\s*14\.0\s*</LangVersion>') {
    throw "The native submodule must remain net10.0 / C# 14 under the current SpacetimeDB submodule requirements. Nothing was changed."
}

# Require the backend's existing library-source isolation. Do not remove it.
Assert-Contains $projectText '<Compile Remove="libraries/**/*.cs" />' 'backend Compile Remove for libraries/**/*.cs'

$libraryTarget = Join-Path $SpacetimeDbRoot "libraries\RiftWorldPlotPresenceAutomation"
$namespaceFile = Join-Path $SpacetimeDbRoot "RiftWorldPlotPresenceAutomation.Namespace.cs"
$rootIntegrationFile = Join-Path $SpacetimeDbRoot "WorldPlotPresenceAutomation.Module.partial.cs"

if (Test-Path -LiteralPath $libraryTarget) {
    $existingLibraryModule = Join-Path $libraryTarget "Module.cs"
    if (-not (Test-Path -LiteralPath $existingLibraryModule) -or
        -not (Read-Text $existingLibraryModule).Contains("RIFTWORLD_PLOT_PRESENCE_AUTOMATION_SUBMODULE_V1")) {
        throw "A different library already exists at $libraryTarget. Nothing was changed."
    }
}
if ((Test-Path -LiteralPath $namespaceFile) -and
    -not (Read-Text $namespaceFile).Contains("RIFTWORLD_PLOT_PRESENCE_AUTOMATION_NAMESPACE_V1")) {
    throw "A different namespace file already exists: $namespaceFile"
}
if ((Test-Path -LiteralPath $rootIntegrationFile) -and
    -not (Read-Text $rootIntegrationFile).Contains("RIFTWORLD_PLOT_PRESENCE_AUTOMATION_ROOT_INTEGRATION_V1")) {
    throw "A different root integration file already exists: $rootIntegrationFile"
}

# Prepare project-reference change without touching any source yet.
$projectMarker = "RIFTWORLD_PLOT_PRESENCE_AUTOMATION_PROJECT_REFERENCE_V1"
if (-not $projectText.Contains($projectMarker)) {
    $referencePath = 'ProjectReference Include="libraries\RiftWorldPlotPresenceAutomation\RiftWorldPlotPresenceAutomation.csproj"'
    if (-not $projectText.Contains($referencePath)) {
        $reference = @'
  <ItemGroup Label="RIFTWORLD_PLOT_PRESENCE_AUTOMATION_PROJECT_REFERENCE_V1">
    <ProjectReference Include="libraries\RiftWorldPlotPresenceAutomation\RiftWorldPlotPresenceAutomation.csproj" />
  </ItemGroup>
'@
        $projectText = Replace-Once $projectText '</Project>' ($reference + "`r`n</Project>") 'backend closing Project element'
    }
    # A pre-existing identical ProjectReference is already sufficient; do not duplicate it.
}

# Prepare additive hook points in the already-installed heartbeat partial.
$presenceMarker = "RIFTWORLD_PLOT_PRESENCE_AUTOMATION_HOOKS_V1"
if (-not $presenceText.Contains($presenceMarker)) {
    $oldPrune = '        WorldPlotGatePresencePruneExpired(ctx, now);'
    $newPrune = @'
        WorldPlotGatePresencePruneExpired(ctx, now);
        // RIFTWORLD_PLOT_PRESENCE_AUTOMATION_HOOKS_V1
        RiftWorld.PlotPresenceAutomation.Functions.PruneStale(
            ctx.As.PlotPresenceAutomation, now, WorldPlotGatePresenceOccupantLeaseMicroseconds);
'@
    $presenceText = Replace-Once $presenceText $oldPrune ($newPrune.TrimEnd()) 'presence expiry hook'

    $oldMatch = '            matchingPlotIds.Add(plot.PlotId);'
    $newMatch = @'
            RiftWorld.PlotPresenceAutomation.Functions.TouchPresence(
                ctx.As.PlotPresenceAutomation,
                plot.PlotId,
                identity,
                string.IsNullOrWhiteSpace(displayName) ? "Player" : displayName,
                string.Equals(plot.Owner.ToString(), identity, StringComparison.OrdinalIgnoreCase) ? "owner" : "visitor",
                scene, x, y, z, now);
            matchingPlotIds.Add(plot.PlotId);
'@
    $presenceText = Replace-Once $presenceText $oldMatch ($newMatch.TrimEnd()) 'occupant presence touch hook'

    $oldRowsDelete = '        foreach (var row in rows) ctx.Db.WorldPlotGateOccupant.Delete(row);'
    $newRowsDelete = @'
        foreach (var row in rows)
        {
            WorldPlotPresenceAutomationRecordDeparture(ctx, row);
            ctx.Db.WorldPlotGateOccupant.Delete(row);
        }
'@
    $presenceText = Replace-Once $presenceText $oldRowsDelete ($newRowsDelete.TrimEnd()) 'remove-player presence departure hook'

    $oldLeftDelete = '        foreach (var row in leftPlots) ctx.Db.WorldPlotGateOccupant.Delete(row);'
    $newLeftDelete = @'
        foreach (var row in leftPlots)
        {
            WorldPlotPresenceAutomationRecordDeparture(ctx, row);
            ctx.Db.WorldPlotGateOccupant.Delete(row);
        }
'@
    $presenceText = Replace-Once $presenceText $oldLeftDelete ($newLeftDelete.TrimEnd()) 'left-plot presence departure hook'
}

# Prepare additive command-bus records, union cases and routes.
$busMarker = "RIFTWORLD_PLOT_PRESENCE_AUTOMATION_COMMANDS_V1"
if (-not $busText.Contains($busMarker)) {
    $oldRecord = 'public sealed record WorldPlotDungeonRequestCommand(string PlotId, string RequestId);'
    $newRecord = @'
public sealed record WorldPlotDungeonRequestCommand(string PlotId, string RequestId);
// RIFTWORLD_PLOT_PRESENCE_AUTOMATION_COMMANDS_V1
public sealed record WorldPlotPresenceAutomationUpsertRuleCommand(string PlotId, string RuleId, string EventType, string ActionType, string ConfigJson, bool Enabled);
public sealed record WorldPlotPresenceAutomationDeleteRuleCommand(string PlotId, string RuleId);
'@
    $busText = Replace-Once $busText $oldRecord ($newRecord.TrimEnd()) 'command record insertion anchor'

    $oldUnionTail = '    WorldPlotDungeonRequestCommand);'
    $newUnionTail = @'
    WorldPlotDungeonRequestCommand,
    WorldPlotPresenceAutomationUpsertRuleCommand,
    WorldPlotPresenceAutomationDeleteRuleCommand);
'@
    $busText = Replace-Once $busText $oldUnionTail ($newUnionTail.TrimEnd()) 'command union tail'

    $oldRoute = '                WorldPlotOperationCommand c => DispatchWorldPlot(c.Command),'
    $newRoute = @'
                WorldPlotPresenceAutomationUpsertRuleCommand c => WithPlayerOrAdmin("WorldPlot.PresenceAutomation.UpsertRule", conn =>
                    InvokeGeneratedReducer(conn, "OwnerUpsertWorldPlotPresenceAutomationRule", c.PlotId, c.RuleId, c.EventType, c.ActionType, c.ConfigJson, c.Enabled)),
                WorldPlotPresenceAutomationDeleteRuleCommand c => WithPlayerOrAdmin("WorldPlot.PresenceAutomation.DeleteRule", conn =>
                    InvokeGeneratedReducer(conn, "OwnerDeleteWorldPlotPresenceAutomationRule", c.PlotId, c.RuleId)),
                WorldPlotOperationCommand c => DispatchWorldPlot(c.Command),
'@
    $busText = Replace-Once $busText $oldRoute ($newRoute.TrimEnd()) 'command route insertion anchor'
}

# Prepare owner workspace update: roster shows the owner (inside/outside) and all live occupants;
# the dedicated automation page lists rules, event history, and queued intents.
$workspaceMarker = "RIFTWORLD_PLOT_PRESENCE_AUTOMATION_UI_V1"
if (-not $workspaceText.Contains($workspaceMarker)) {
    $workspaceText = Replace-Once $workspaceText 'private enum Page { Overview, Plot, Gate, Access, Dungeon, Town, Physical, Visitors }' 'private enum Page { Overview, Plot, Gate, Access, Dungeon, Town, Physical, Visitors, Automation }' 'workspace page enum'

    $oldPages = 'private static readonly string[] Pages = { "OVERVIEW", "PLOT", "GATE", "ACCESS", "DUNGEON", "TOWN", "PHYSICAL DEBUG", "LIVE VISITORS" }; // RIFTWORLD_LIVE_PLOT_VISITORS_LABEL_V1'
    $newPages = 'private static readonly string[] Pages = { "OVERVIEW", "PLOT", "GATE", "ACCESS", "DUNGEON", "TOWN", "PHYSICAL DEBUG", "LIVE VISITORS", "AUTOMATION" }; // RIFTWORLD_PLOT_PRESENCE_AUTOMATION_UI_V1'
    $workspaceText = Replace-Once $workspaceText $oldPages $newPages 'workspace page labels'

    $oldDispatch = '            case Page.Visitors: DrawLiveVisitors(connection, plot, instance, x, y, width); break;'
    $newDispatch = @'
            case Page.Visitors: DrawLiveVisitors(connection, plot, instance, x, y, width); break;
            case Page.Automation: DrawAutomation(connection, plot, instance, x, y, width); break;
'@
    $workspaceText = Replace-Once $workspaceText $oldDispatch ($newDispatch.TrimEnd()) 'workspace page dispatch'

    $startMarker = '    // RIFTWORLD_LIVE_PLOT_VISITORS_PAGE_RENDER_V1'
    $endMarker = '    private static void DrawAccess('
    $startIndex = $workspaceText.IndexOf($startMarker, [System.StringComparison]::Ordinal)
    $endIndex = $workspaceText.IndexOf($endMarker, [System.StringComparison]::Ordinal)
    if ($startIndex -lt 0 -or $endIndex -le $startIndex) {
        throw 'Could not locate the complete live-visitors rendering section.'
    }

    $visitorAndAutomationMethods = @'
    // RIFTWORLD_PLOT_PRESENCE_AUTOMATION_UI_V1
    private static bool IsFreshPlotOccupant(long updatedAtUnixMicroseconds, long nowUnixMicroseconds)
    {
        long age = nowUnixMicroseconds - updatedAtUnixMicroseconds;
        return updatedAtUnixMicroseconds > 0 && age <= 45_000_000L && age >= -5_000_000L;
    }

    private static void DrawLiveVisitors(DbConnection connection, WorldPlotParcel plot, PlotEditorInstance instance,
        float x, float y, float width)
    {
        Heading(x, y, "PLOT PRESENCE  /  OWNER + VISITORS"); y += 34;
        long nowMicroseconds = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 1_000L;

        // The root occupant table is server-calculated from scene AND plot bounds.
        // Unlike the old scene-only WorldPlayer query, this does not list people
        // elsewhere in the same scene. The owner is intentionally retained.
        var occupants = connection.Db.WorldPlotGateOccupant.Iter()
            .Where(row => row.PlotId == plot.PlotId)
            .Where(row => IsFreshPlotOccupant(row.LastSeenUnixMicroseconds, nowMicroseconds))
            .OrderBy(row => row.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(row => row.PlayerIdentity, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var ownerPresence = occupants.FirstOrDefault(row => SameIdentity(row.PlayerIdentity, plot.Owner.ToString()));
        string ownerName = ownerPresence is null || string.IsNullOrWhiteSpace(ownerPresence.DisplayName)
            ? Short(plot.Owner.ToString())
            : ownerPresence.DisplayName;
        var visitors = occupants
            .Where(row => !SameIdentity(row.PlayerIdentity, plot.Owner.ToString()))
            .ToList();

        var members = connection.Db.WorldPlotGateMember.Iter()
            .Where(row => row.PlotId == plot.PlotId).ToList();
        var invitations = connection.Db.WorldPlotGateInvitation.Iter()
            .Where(row => row.PlotId == plot.PlotId && !row.Revoked && row.ExpiresUnixMicroseconds > nowMicroseconds)
            .ToList();
        var blocks = connection.Db.WorldPlotGateBlock.Iter()
            .Where(row => row.PlotId == plot.PlotId).ToList();

        Text(x, y, "PLOT  " + plot.PlotId + "    SCENE  " + plot.SceneId); y += 24;
        Text(x, y, "OWNER  " + Clip(ownerName, 25) + "    " + (ownerPresence is null ? "NOT INSIDE THIS PLOT" : "INSIDE THIS PLOT")); y += 25;
        Text(x, y, "PEOPLE INSIDE  " + occupants.Count.ToString(CultureInfo.InvariantCulture) +
            "    VISITORS  " + visitors.Count.ToString(CultureInfo.InvariantCulture)); y += 27;

        const int pageSize = 7;
        int pageCount = Math.Max(1, (visitors.Count + pageSize - 1) / pageSize);
        instance.VisitorPage = Math.Clamp(instance.VisitorPage, 0, pageCount - 1);
        int first = instance.VisitorPage * pageSize;
        int last = Math.Min(visitors.Count, first + pageSize);

        if (visitors.Count == 0)
        {
            TextDim(x, y, "No other players currently have fresh presence inside this plot's bounds.");
            y += 31;
        }
        else
        {
            for (int index = first; index < last; index++)
            {
                var visitor = visitors[index];
                string identity = visitor.PlayerIdentity;
                var member = members.FirstOrDefault(row => SameIdentity(row.MemberIdentity, identity));
                var activeInvitation = invitations.FirstOrDefault(row => SameIdentity(row.TargetIdentity, identity));
                var block = blocks.FirstOrDefault(row => SameIdentity(row.PlayerIdentity, identity));
                string role = block is not null || (member is not null && string.Equals(member.Role, "blocked", StringComparison.OrdinalIgnoreCase))
                    ? "blocked"
                    : member is not null && !string.IsNullOrWhiteSpace(member.Role)
                        ? member.Role.ToLowerInvariant()
                        : activeInvitation is not null && !string.IsNullOrWhiteSpace(activeInvitation.Role)
                            ? activeInvitation.Role.ToLowerInvariant()
                            : "visitor";

                string displayName = string.IsNullOrWhiteSpace(visitor.DisplayName) ? "Unknown player" : visitor.DisplayName;
                Text(x, y + 2, Clip(displayName, 24) + "  ·  " + Short(identity));
                TextDim(x, y + 20, "ROLE  " + role.ToUpperInvariant());

                float actionX = x + width - 184;
                if (string.Equals(role, "blocked", StringComparison.OrdinalIgnoreCase))
                {
                    if (ActionButton(new Rectangle(actionX + 82, y + 8, 92, 27), "UNBLOCK", true, false))
                    {
                        var result = RiftWorldCommandBus.Dispatch(new WorldPlotGateUnblockPlayerCommand(plot.PlotId, identity));
                        if (member is not null && string.Equals(member.Role, "blocked", StringComparison.OrdinalIgnoreCase))
                            RiftWorldCommandBus.Dispatch(new WorldPlotGateRemoveMemberCommand(plot.PlotId, identity));
                        SetStatus(instance, result.Message);
                    }
                }
                else
                {
                    if (member is null && activeInvitation is null &&
                        ActionButton(new Rectangle(actionX, y + 8, 82, 27), "GRANT", true, false))
                    {
                        var result = RiftWorldCommandBus.Dispatch(new WorldPlotGateSetMemberCommand(plot.PlotId, identity, "visitor"));
                        SetStatus(instance, result.Message);
                    }
                    if (ActionButton(new Rectangle(actionX + 88, y + 8, 86, 27), "BLOCK", true, false))
                    {
                        var result = RiftWorldCommandBus.Dispatch(new WorldPlotGateBlockPlayerCommand(
                            plot.PlotId, identity, "Blocked by the plot owner."));
                        SetStatus(instance, result.Message);
                    }
                }
                y += 43;
            }

            if (pageCount > 1)
            {
                y += 2;
                if (ActionButton(new Rectangle(x, y, 92, 27), "PREVIOUS", instance.VisitorPage > 0, false))
                    instance.VisitorPage--;
                Text(x + 104, y + 7, "PAGE " + (instance.VisitorPage + 1) + " / " + pageCount);
                if (ActionButton(new Rectangle(x + width - 92, y, 92, 27), "NEXT", instance.VisitorPage < pageCount - 1, false))
                    instance.VisitorPage++;
                y += 33;
            }
        }

        TextDim(x, y + 4, "The owner is always shown; the owner is marked inside only while physically within the plot bounds."); y += 21;
        TextDim(x, y + 4, "BLOCK prevents future admission. It does not teleport a player already inside.");
    }

    private static void DrawAutomation(DbConnection connection, WorldPlotParcel plot, PlotEditorInstance instance,
        float x, float y, float width)
    {
        Heading(x, y, "PLOT PRESENCE AUTOMATION"); y += 28;
        TextDim(x, y, "Rules react to owner/visitor entry and exit events. Actions are stored as intents for future consumers."); y += 24;

        var rules = connection.Db.PlotPresenceAutomation.AutomationRule.Iter()
            .Where(row => row.PlotId == plot.PlotId)
            .OrderBy(row => row.EventType, StringComparer.Ordinal)
            .ThenBy(row => row.RuleId, StringComparer.Ordinal)
            .ToList();
        var recentEvents = connection.Db.PlotPresenceAutomation.PresenceEvent.Iter()
            .Where(row => row.PlotId == plot.PlotId)
            .OrderByDescending(row => row.OccurredUnixMicroseconds)
            .Take(5)
            .ToList();
        var intents = connection.Db.PlotPresenceAutomation.AutomationIntent.Iter()
            .Where(row => row.PlotId == plot.PlotId)
            .ToList();
        int pending = intents.Count(row => string.Equals(row.Status, "pending", StringComparison.OrdinalIgnoreCase));

        Text(x, y, "RULES  " + rules.Count + "    RECENT EVENTS  " + recentEvents.Count + "    PENDING INTENTS  " + pending); y += 28;

        float bw = MathF.Max(150, (width - 12) * 0.5f);
        if (ActionButton(new Rectangle(x, y, bw, 29), "ADD OWNER ENTERED", true, false))
            AddPresenceAutomationRule(plot.PlotId, "owner_entered", instance);
        if (ActionButton(new Rectangle(x + bw + 12, y, bw, 29), "ADD OWNER LEFT", true, false))
            AddPresenceAutomationRule(plot.PlotId, "owner_left", instance);
        y += 36;
        if (ActionButton(new Rectangle(x, y, bw, 29), "ADD VISITOR ENTERED", true, false))
            AddPresenceAutomationRule(plot.PlotId, "visitor_entered", instance);
        if (ActionButton(new Rectangle(x + bw + 12, y, bw, 29), "ADD VISITOR LEFT", true, false))
            AddPresenceAutomationRule(plot.PlotId, "visitor_left", instance);
        y += 43;

        Heading(x, y, "AUTOMATION RULES"); y += 25;
        if (rules.Count == 0)
        {
            TextDim(x, y, "No rules yet. Add one above to start recording matching events as intents."); y += 22;
        }
        foreach (var rule in rules.Take(5))
        {
            Text(x, y + 2, Clip(rule.EventType.ToUpperInvariant() + "  →  " + rule.ActionType.ToUpperInvariant(), 56));
            TextDim(x, y + 18, (rule.Enabled ? "ENABLED" : "DISABLED") + "  ·  " + Short(rule.RuleId));
            if (ActionButton(new Rectangle(x + width - 90, y + 4, 82, 26), "DELETE", true, false))
            {
                var result = RiftWorldCommandBus.Dispatch(
                    new WorldPlotPresenceAutomationDeleteRuleCommand(plot.PlotId, rule.RuleId));
                SetStatus(instance, result.Message);
            }
            y += 39;
        }

        y += 2;
        Heading(x, y, "RECENT PRESENCE EVENTS"); y += 24;
        if (recentEvents.Count == 0)
        {
            TextDim(x, y, "No owner/visitor entry or exit events have been recorded yet."); y += 20;
        }
        foreach (var presenceEvent in recentEvents.Take(4))
        {
            TextDim(x, y, presenceEvent.EventType.ToUpperInvariant() + "  ·  " + Clip(presenceEvent.DisplayName, 22));
            y += 19;
        }
        TextDim(x, y + 4, "Queued intents are not executed automatically. NPC, gate and notification consumers can be added later.");
    }

    private static void AddPresenceAutomationRule(string plotId, string eventType, PlotEditorInstance instance)
    {
        var result = RiftWorldCommandBus.Dispatch(new WorldPlotPresenceAutomationUpsertRuleCommand(
            plotId, Guid.NewGuid().ToString("N"), eventType, "log_event", "{}", true));
        SetStatus(instance, result.Message);
    }

'@
    $workspaceText = $workspaceText.Substring(0, $startIndex) + $visitorAndAutomationMethods + $workspaceText.Substring($endIndex)
}

# Ensure the root project reference, assembly namespace, and root integration files do not conflict.
$referenceTarget = 'ProjectReference Include="libraries\RiftWorldPlotPresenceAutomation\RiftWorldPlotPresenceAutomation.csproj"'
Assert-Contains $projectText $referenceTarget 'new automation submodule ProjectReference'
Assert-Contains $presenceText 'WorldPlotPresenceAutomation' 'presence partial integration marker or hook after patch preparation'
Assert-Contains $busText 'WorldPlotPresenceAutomation' 'command bus automation routes after patch preparation'
Assert-Contains $workspaceText 'PlotPresenceAutomation' 'workspace automation page after patch preparation'

if ($DryRun) {
    Write-Host "RIFTWORLD PLOT PRESENCE AUTOMATION - DRY RUN PASSED" -ForegroundColor Green
    Write-Host "Validated targets:"
    Write-Host "  Backend: $SpacetimeDbRoot"
    Write-Host "  Game3D:  $Game3DRoot"
    Write-Host "  Root module language: C# 15 (existing LangVersion 15.0 preserved)"
    Write-Host "  Submodule language: C# 14 (current SpacetimeDB documented boundary)"
    Write-Host "  New native SpacetimeDB C# submodule: plot_presence_automation"
    Write-Host "  Owner remains visible in the plot roster; visitors use exact plot-bound presence."
    Write-Host "  Automation page: owner/visitor enter/exit rules and queued intents."
    Write-Host "No files were changed."
    return
}

$stamp = Get-Date -Format "yyyyMMdd-HHmmss"
$backupRoot = Join-Path $Game3DRoot "Backups\RiftWorldPlotPresenceAutomation\$stamp"
New-Item -ItemType Directory -Path $backupRoot -Force | Out-Null

$filesToBackup = @(
    @{ Path = $BackendProject; Label = "Backend\StdbModule.csproj" },
    @{ Path = $PresencePartial; Label = "Backend\WorldPlotGatePresence.Module.partial.cs" },
    @{ Path = $BusPath; Label = "Game3D\RiftWorldCommandBus.cs" },
    @{ Path = $WorkspacePath; Label = "Game3D\RiftWorldPlotOwnerWorkspace.cs" }
)
foreach ($item in $filesToBackup) { Backup-File $item.Path $backupRoot $item.Label }
$libraryExistedBefore = Test-Path -LiteralPath $libraryTarget
if ($libraryExistedBefore) {
    $libraryBackup = Join-Path $backupRoot 'Backend\RiftWorldPlotPresenceAutomation'
    New-Item -ItemType Directory -Path (Split-Path -Parent $libraryBackup) -Force | Out-Null
    Copy-Item -LiteralPath $libraryTarget -Destination $libraryBackup -Recurse -Force
}

# Preserve any pre-existing add-on files that this package is about to add.
if (Test-Path -LiteralPath $namespaceFile) { Backup-File $namespaceFile $backupRoot "Backend\RiftWorldPlotPresenceAutomation.Namespace.cs" }
if (Test-Path -LiteralPath $rootIntegrationFile) { Backup-File $rootIntegrationFile $backupRoot "Backend\WorldPlotPresenceAutomation.Module.partial.cs" }

try {
    New-Item -ItemType Directory -Path $libraryTarget -Force | Out-Null
    Get-ChildItem -LiteralPath $LibrarySource -Force | Copy-Item -Destination $libraryTarget -Recurse -Force

    [System.IO.File]::WriteAllText($BackendProject, $projectText, [System.Text.UTF8Encoding]::new($false))
    [System.IO.File]::WriteAllText($PresencePartial, $presenceText, [System.Text.UTF8Encoding]::new($false))
    [System.IO.File]::WriteAllText($BusPath, $busText, [System.Text.UTF8Encoding]::new($false))
    [System.IO.File]::WriteAllText($WorkspacePath, $workspaceText, [System.Text.UTF8Encoding]::new($false))
    Copy-Item -LiteralPath (Join-Path $RootSource "RiftWorldPlotPresenceAutomation.Namespace.cs") -Destination $namespaceFile -Force
    Copy-Item -LiteralPath (Join-Path $RootSource "WorldPlotPresenceAutomation.Module.partial.cs") -Destination $rootIntegrationFile -Force

    Write-Host "`nRIFTWORLD PLOT PRESENCE AUTOMATION SUBMODULE INSTALLED." -ForegroundColor Green
    Write-Host "Backup: $backupRoot"
    Write-Host "Submodule: $libraryTarget"
    Write-Host "Namespace: plot_presence_automation"
    Write-Host "C# profile: C# 15 root host + C# 14 SpacetimeDB submodule; root project settings preserved."
    Write-Host "Owner roster includes the owner row and exact per-plot occupant records."
    Write-Host "Owner workspace now includes an AUTOMATION page."
    Write-Host "Existing gate, permission, WorldStreamer, Async IDC, dungeon, World3D and Admin Studio code was preserved."
    Write-Host "`nNext: follow README.md for backend WASM build, bindings generation, Game3D build and controlled publish."
}
catch {
    Write-Warning "Installation failed. Restoring backed-up source files."
    foreach ($item in $filesToBackup) {
        $backupFile = Join-Path $backupRoot $item.Label
        if (Test-Path -LiteralPath $backupFile) {
            Copy-Item -LiteralPath $backupFile -Destination $item.Path -Force
        }
    }
    if ($libraryExistedBefore) {
        $libraryBackup = Join-Path $backupRoot 'Backend\RiftWorldPlotPresenceAutomation'
        if (Test-Path -LiteralPath $libraryBackup) {
            if (Test-Path -LiteralPath $libraryTarget) { Remove-Item -LiteralPath $libraryTarget -Recurse -Force }
            Copy-Item -LiteralPath $libraryBackup -Destination $libraryTarget -Recurse -Force
        }
    }
    elseif (Test-Path -LiteralPath $libraryTarget) {
        Remove-Item -LiteralPath $libraryTarget -Recurse -Force
    }
    foreach ($newFile in @($namespaceFile, $rootIntegrationFile)) {
        $backupRelative = if ($newFile -eq $namespaceFile) { "Backend\RiftWorldPlotPresenceAutomation.Namespace.cs" } else { "Backend\WorldPlotPresenceAutomation.Module.partial.cs" }
        $backupFile = Join-Path $backupRoot $backupRelative
        if (Test-Path -LiteralPath $backupFile) {
            Copy-Item -LiteralPath $backupFile -Destination $newFile -Force
        }
        elseif (Test-Path -LiteralPath $newFile) {
            Remove-Item -LiteralPath $newFile -Force
        }
    }
    throw
}
