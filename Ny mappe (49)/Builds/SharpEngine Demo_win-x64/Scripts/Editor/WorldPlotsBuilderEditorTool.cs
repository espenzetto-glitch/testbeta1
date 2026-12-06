#nullable enable

using Raylib_cs;
using SharpEngine.Graphics3D.Editor;

public sealed class WorldPlotsBuilderEditorTool : EditorScript
{
    private FloatingPanel? _panel;
    private EditorApi? _editor;

    public override void OnRegister(EditorApi editor)
    {
        _editor = editor;

        _panel = editor.AddFloatingPanel(
            "RIFTWORLD / WORLD PLOTS BUILDER",
            DrawPanel,
            570f,
            720f);

        _panel.Visible = false;
        _panel.SaveLayout();

        editor.AddToolbarButton(
            "World Plots",
            _ => SetVisible(true));

        editor.AddCommand(
            "WorldPlots - Open Builder",
            _ => SetVisible(true));

        editor.AddCommand(
            "WorldPlots - Close Builder",
            _ => SetVisible(false));

        editor.AddCommand(
            "WorldPlots - Reset Builder Layout",
            _ => _panel?.ResetLayout());

        editor.AddShortcut(
            KeyboardKey.F10,
            _ => Toggle(),
            name: "Toggle WorldPlots Builder");

        editor.AddPanel("WORLD PLOTS QUICK ACCESS", ui =>
        {
            ui.Heading("PERSISTENT PLAYER LAND");
            ui.Dim("Purchase land and manage persistent construction.");

            if (ui.Button("OPEN WORLD PLOTS BUILDER [F10]"))
                SetVisible(true);

            ui.Label("Scene: " + SceneManager.CurrentName);
        });

        Game3D.WorldPlotsGame3DIntegration.SetActiveScene(
            SceneManager.CurrentName);

        editor.Say(
            "WorldPlots Builder installed. Press F10 or use World Plots.");
    }

    public override void OnUpdate(float dt)
    {
        if (_editor is null)
            return;

        Game3D.WorldPlotsGame3DIntegration.SetActiveScene(
            SceneManager.CurrentName);

        Game3D.WorldPlotsGame3DIntegration.Tick(_editor);
    }

    public override void OnSceneLoaded(string scene)
    {
        Game3D.WorldPlotsGame3DIntegration.SetActiveScene(scene);
    }

    private void DrawPanel(PanelBuilder ui)
    {
        Game3D.WorldPlotsGame3DIntegration.DrawPanel(ui);
    }

    private void Toggle()
    {
        if (_panel is not null)
            SetVisible(!_panel.Visible);
    }

    private void SetVisible(bool visible)
    {
        if (_panel is null)
            return;

        _panel.Visible = visible;
        _panel.SaveLayout();
    }
}
