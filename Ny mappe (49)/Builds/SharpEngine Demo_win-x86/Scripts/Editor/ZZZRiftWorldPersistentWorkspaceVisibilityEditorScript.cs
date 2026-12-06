#nullable enable

/// <summary>
/// Keeps the existing RiftWorld Unified Control Center visible in SharpEngine
/// edit mode and across transitions into and out of editor play mode.
///
/// This is editor UI only: it does not create GameObjects, cameras, a second
/// SpacetimeDB connection, subscriptions, reducers, or a replacement HUD.
/// It works over 2D or 3D scene content because the panel is hosted by the
/// editor rather than rendered as a scene object.
/// </summary>
// RIFTWORLD_PERSISTENT_WORKSPACE_VISIBILITY_V1
public sealed class ZZZRiftWorldPersistentWorkspaceVisibilityEditorScript : EditorScript
{
    private const string WorkspaceTitle = "RIFTWORLD / UNIFIED CONTROL CENTER";

    private EditorApi? _editor;
    private FloatingPanel? _panel;
    private bool _lastPlayMode;
    private bool _hasPlayModeSnapshot;

    public override void OnRegister(EditorApi editor)
    {
        _editor = editor;
        _panel = FindWorkspacePanel();

        // The existing UnifiedWorkspace EditorScript normally registers first.
        // If its panel is absent, register that same workspace once rather than
        // creating a second implementation or a second database connection.
        if (_panel is null)
        {
            Game3D.RiftWorldUnifiedWorkspace.Register(editor);
            _panel = FindWorkspacePanel();
        }

        RevealExistingWorkspace();
        _lastPlayMode = World.PlayMode;
        _hasPlayModeSnapshot = true;
    }

    public override void OnUpdate(float dt)
    {
        if (_panel is null)
            _panel = FindWorkspacePanel();

        bool playing = World.PlayMode;
        if (!_hasPlayModeSnapshot || playing != _lastPlayMode)
        {
            _lastPlayMode = playing;
            _hasPlayModeSnapshot = true;
            RevealExistingWorkspace();
        }
    }

    public override void OnSceneLoaded(string scene)
    {
        _panel = FindWorkspacePanel();
        RevealExistingWorkspace();
    }

    private FloatingPanel? FindWorkspacePanel()
    {
        foreach (var item in EditorExtensions.Items)
        {
            if (item is FloatingPanel panel &&
                string.Equals(panel.Title, WorkspaceTitle, StringComparison.OrdinalIgnoreCase))
            {
                return panel;
            }
        }

        return null;
    }

    private void RevealExistingWorkspace()
    {
        _panel ??= FindWorkspacePanel();

        if (_panel is null && _editor is not null)
        {
            // Reuse the existing workspace registration and all of its tabs.
            Game3D.RiftWorldUnifiedWorkspace.Register(_editor);
            _panel = FindWorkspacePanel();
        }

        if (_panel is null)
        {
            _editor?.Say("RiftWorld workspace panel is not registered yet. Check the existing UnifiedWorkspace EditorScript.");
            return;
        }

        _panel.Visible = true;
        _panel.Collapsed = false;
        _panel.SaveLayout();
    }
}
