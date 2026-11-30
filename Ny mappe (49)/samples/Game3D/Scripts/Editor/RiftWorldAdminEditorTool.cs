/// <summary>
/// Additive RiftWorld administration panel for SharpEngine.
/// This tool monitors the local editor world. SpacetimeDB remains
/// explicitly disconnected until a real client adapter is integrated.
/// </summary>
public sealed class RiftWorldAdminEditorTool : EditorScript
{
    private int _refreshCount;

    public override void OnRegister(EditorApi editor)
    {
        // Add a command to the existing Tools menu.
        editor.AddCommand("RiftWorld Admin - Show Status", world =>
        {
            int objects = world.Objects.Count(o => !o.IsScene && !o.Destroyed);
            int active = world.Objects.Count(o => !o.IsScene && !o.Destroyed && o.Active);

            editor.Say(
                $"RiftWorld Admin | Scene: {SceneManager.CurrentName} | " +
                $"Objects: {objects} | Active: {active} | " +
                "SpacetimeDB: Not connected"
            );
        });

        // Add a live panel to the existing Inspector.
        editor.AddPanel("RiftWorld Admin", ui =>
        {
            var world = editor.World;

            int objects = world.Objects.Count(
                o => !o.IsScene && !o.Destroyed
            );

            int active = world.Objects.Count(
                o => !o.IsScene && !o.Destroyed && o.Active
            );

            int inactive = objects - active;

            int components = world.Objects
                .Where(o => !o.IsScene && !o.Destroyed)
                .Sum(o => o.Components.Count);

            ui.Heading("RIFTWORLD CONTROL");

            ui.Label("Scene: " + SceneManager.CurrentName);
            ui.Label("World objects: " + objects);
            ui.Label("Active objects: " + active);
            ui.Label("Inactive objects: " + inactive);
            ui.Label("Folders: " + world.Folders.All.Count);
            ui.Label("Components: " + components);

            ui.Separator();
            ui.Heading("SPACETIMEDB");

            ui.Dim("Connection: NOT CONFIGURED");
            ui.Dim("Client adapter: Not installed");
            ui.Dim("Admin reducers: Not connected");

            ui.Separator();
            ui.Heading("ADMINISTRATION");

            ui.Dim("This panel currently monitors the local world.");
            ui.Dim("No remote server changes are being sent.");

            if (ui.Button("Refresh World Statistics"))
            {
                _refreshCount++;
                editor.Say("RiftWorld statistics refreshed");
            }

            ui.Dim("Manual refreshes: " + _refreshCount);
            ui.Dim("Panel updates automatically every frame.");
        });
    }
}
