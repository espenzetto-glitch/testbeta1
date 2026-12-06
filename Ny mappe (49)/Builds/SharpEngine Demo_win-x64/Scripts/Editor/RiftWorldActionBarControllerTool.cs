#nullable enable
using System;
using System.Linq;

/// <summary>Dynamic editor panel for assigning learned abilities and keyboard/gamepad controls to the MMORPG action bar.</summary>
public sealed class RiftWorldActionBarControllerTool : EditorScript
{
    private enum Page { Abilities, Controller }

    private static readonly string[] KeyboardChoices =
    {
        "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight",
        "Q", "E", "R", "F", "Z", "X", "C", "V", "T", "G", "H", "J", "K", "L", "U", "I", "O", "P"
    };

    private static readonly string[] GamepadChoices = Enum.GetNames<Raylib_cs.GamepadButton>()
        .Where(x => x != nameof(Raylib_cs.GamepadButton.Unknown)).ToArray();

    private FloatingPanel? _panel;
    private Page _page;
    private string _status = "Ready. Bind your learned abilities to action-bar slots.";

    public override void OnRegister(EditorApi editor)
    {
        _panel = editor.AddFloatingPanel("MMORPG ACTION BAR CONTROLLER", DrawPanel, 520f, 650f);
        editor.AddToolbarButton("Action Bar", _ => TogglePanel());
        editor.AddCommand("Show MMORPG Action Bar Controller", _ => SetPanelVisible(true));
        editor.AddCommand("Hide MMORPG Action Bar Controller", _ => SetPanelVisible(false));
        editor.AddShortcut(KeyboardKey.F9, _ => TogglePanel(), name: "Toggle MMORPG Action Bar Controller");
    }

    private void TogglePanel()
    {
        if (_panel is null) return;
        _panel.Visible = !_panel.Visible;
        _panel.SaveLayout();
    }

    private void SetPanelVisible(bool visible)
    {
        if (_panel is null) return;
        _panel.Visible = visible;
        _panel.SaveLayout();
    }

    private void DrawPanel(PanelBuilder ui)
    {
        if (_panel is null) return;

        var service = RiftWorldAdminServiceRegistry.Current;
        var abilities = service is { IsDisposed: false }
            ? service.GetLearnedAbilities()
            : Array.Empty<ActionBarAbilityInfo>();

        ui.Heading("MMORPG ACTION BAR");
        ui.Label(service is { IsDisposed: false } ? "Player ability cache: online" : "Player ability cache: waiting for connection",
            dim: service is null || service.IsDisposed);
        ui.Label($"Learned abilities for this player: {abilities.Count}");
        if (abilities.Count > 0)
            ui.Dim("Available: " + string.Join(", ", abilities.Select(a => a.AbilityCode + " (" + a.DisplayName + ")")));
        else
            ui.Dim("Learn abilities first. The bar updates automatically when PlayerAbility rows arrive.");

        int tab = ui.Buttons("Ability Slots", "Controller");
        if (tab >= 0) _page = (Page)tab;
        ui.Separator();

        if (_page == Page.Abilities)
            DrawAbilitySlots(ui, abilities);
        else
            DrawControllerSlots(ui);

        ui.Separator();
        ui.Dim(_status);
        ui.Dim("The HUD appears while the world is playing. Bindings are saved in RiftWorldActionBar.json.");
    }

    private void DrawAbilitySlots(PanelBuilder ui, System.Collections.Generic.IReadOnlyList<ActionBarAbilityInfo> abilities)
    {
        string[] options = new[] { "Auto (learned order)" }
            .Concat(abilities.Select(a => a.AbilityCode + " | " + a.DisplayName + (a.Enabled ? "" : " [disabled]")))
            .ToArray();

        ui.Heading("ASSIGN LEARNED ABILITIES");
        for (int i = 0; i < RiftWorldActionBarHud.SlotCount; i++)
        {
            var saved = RiftWorldActionBarHud.GetSlotSettings(i);
            int selected = 0;
            if (!string.IsNullOrWhiteSpace(saved.AbilityCode))
            {
                int found = abilities.ToList().FindIndex(a => string.Equals(a.AbilityCode, saved.AbilityCode, StringComparison.OrdinalIgnoreCase));
                selected = found >= 0 ? found + 1 : 0;
            }

            ui.Dropdown("Slot " + (i + 1), options, ref selected);
            // Selection is applied immediately by comparing the current value with the saved slot code.
            string desired = selected > 0 && selected - 1 < abilities.Count ? abilities[selected - 1].AbilityCode : "";
            if (!string.Equals(saved.AbilityCode, desired, StringComparison.OrdinalIgnoreCase))
            {
                RiftWorldActionBarHud.SetSlotAbilityCode(i, desired);
                _status = desired.Length == 0
                    ? "Slot " + (i + 1) + " follows learned-ability order."
                    : "Slot " + (i + 1) + " assigned to " + desired + ".";
            }
        }

        ui.Space(4f);
        if (ui.Button("Reset all slots to automatic learned order"))
        {
            for (int i = 0; i < RiftWorldActionBarHud.SlotCount; i++)
                RiftWorldActionBarHud.SetSlotAbilityCode(i, "");
            _status = "All eight slots now follow the player's learned-ability order.";
        }
    }

    private void DrawControllerSlots(PanelBuilder ui)
    {
        ui.Heading("KEYBOARD + GAMEPAD BINDINGS");
        ui.Dim("Default keyboard keys are 1–8. Defaults use the four face buttons and four shoulder buttons.");

        for (int i = 0; i < RiftWorldActionBarHud.SlotCount; i++)
        {
            var saved = RiftWorldActionBarHud.GetSlotSettings(i);
            int keyIndex = Array.IndexOf(KeyboardChoices, saved.KeyboardKey);
            if (keyIndex < 0) keyIndex = Math.Min(i, KeyboardChoices.Length - 1);
            int padIndex = Array.IndexOf(GamepadChoices, saved.GamepadButton);
            if (padIndex < 0) padIndex = Math.Min(i, GamepadChoices.Length - 1);

            bool keyChanged = ui.Dropdown("Slot " + (i + 1) + " key", KeyboardChoices, ref keyIndex);
            bool padChanged = ui.Dropdown("Slot " + (i + 1) + " pad", GamepadChoices, ref padIndex);
            if (keyChanged || padChanged)
            {
                string key = KeyboardChoices[Math.Clamp(keyIndex, 0, KeyboardChoices.Length - 1)];
                string pad = GamepadChoices[Math.Clamp(padIndex, 0, GamepadChoices.Length - 1)];
                RiftWorldActionBarHud.SetSlotControllerBindings(i, key, pad);
                _status = "Slot " + (i + 1) + " controls saved: " + key + " / " + pad + ".";
            }
            ui.Space(3f);
        }

        if (ui.Button("Restore default keyboard + gamepad controls"))
        {
            string[] keys = { "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight" };
            string[] pads =
            {
                "RightFaceDown", "RightFaceRight", "RightFaceLeft", "RightFaceUp",
                "LeftTrigger1", "RightTrigger1", "LeftTrigger2", "RightTrigger2"
            };
            for (int i = 0; i < RiftWorldActionBarHud.SlotCount; i++)
                RiftWorldActionBarHud.SetSlotControllerBindings(i, keys[i], pads[i]);
            _status = "Default keyboard and gamepad bindings restored.";
        }
    }
}
