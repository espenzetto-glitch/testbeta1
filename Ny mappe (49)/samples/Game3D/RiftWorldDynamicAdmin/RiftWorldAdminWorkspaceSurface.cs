#nullable enable
using System;

namespace Game3D.RiftWorldDynamicAdmin;

/// <summary>
/// Rendering boundary. Implement this interface with the existing SharpEngine/Raylib Gui
/// controls; this kit intentionally does not replace RiftWorldAdminHud or its styling.
/// </summary>
public interface IRiftWorldAdminWorkspaceSurface
{
    void BeginWorkspace(RiftWorldAdminWorkspaceState state);
    void DrawNavigationItem(AdminEditorDescriptor editor, bool selected, float uiScale);
    void DrawEditorPanel(AdminEditorDescriptor editor, RiftWorldAdminWorkspaceState state);
    void DrawWorkspaceStatus(string message, bool busy, float uiScale);
    void EndWorkspace();
}

public static class RiftWorldAdminWorkspacePresentation
{
    public static void Render(RiftWorldAdminWorkspaceController controller, IRiftWorldAdminWorkspaceSurface surface)
    {
        ArgumentNullException.ThrowIfNull(controller);
        ArgumentNullException.ThrowIfNull(surface);

        var state = controller.State;
        surface.BeginWorkspace(state);
        foreach (var editor in controller.VisibleEditors)
            surface.DrawNavigationItem(editor,
                string.Equals(editor.Id, state.SelectedEditorId, StringComparison.OrdinalIgnoreCase), state.UiScale);

        if (RiftWorldAdminEditorCatalog.TryGet(state.SelectedEditorId, out var activeEditor))
            surface.DrawEditorPanel(activeEditor, state);

        surface.DrawWorkspaceStatus(state.StatusMessage, state.IsBusy, state.UiScale);
        surface.EndWorkspace();
    }
}

/// <summary>Single registration point for the Game3D command-bus adapter and UI surface.</summary>
public static class RiftWorldDynamicAdminWorkspace
{
    private static RiftWorldAdminWorkspaceController _controller =
        new(new OfflineAdminOperationTransport());

    public static RiftWorldAdminWorkspaceController Controller => _controller;

    public static void Configure(IRiftWorldAdminOperationTransport transport)
        => _controller = new RiftWorldAdminWorkspaceController(transport);

    public static void Render(IRiftWorldAdminWorkspaceSurface surface)
        => RiftWorldAdminWorkspacePresentation.Render(_controller, surface);
}
