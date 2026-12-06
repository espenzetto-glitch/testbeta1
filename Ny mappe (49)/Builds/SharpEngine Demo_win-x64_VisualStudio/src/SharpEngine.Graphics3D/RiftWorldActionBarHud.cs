#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Raylib_cs;
using Rl = Raylib_cs.Raylib;

namespace SharpEngine.Graphics3D;

/// <summary>Saved local binding for one action-bar slot. AbilityCode empty means automatic learned-ability order.</summary>
public sealed record class RiftWorldActionBarSlotSettings(
    string AbilityCode,
    string KeyboardKey,
    string GamepadButton);

/// <summary>
/// Gameplay HUD for the RiftWorld MMORPG action bar.
/// It reads the current player's learned abilities from the existing SpacetimeDB cache,
/// sends commands through the already-installed admin command sink, and never owns/pumps the connection.
/// </summary>
public static class RiftWorldActionBarHud
{
    public const int SlotCount = 8;

    private static readonly object Gate = new();
    private static readonly string[] DefaultKeys =
        { "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight" };
    private static readonly string[] DefaultPads =
    {
        nameof(GamepadButton.RightFaceDown),
        nameof(GamepadButton.RightFaceRight),
        nameof(GamepadButton.RightFaceLeft),
        nameof(GamepadButton.RightFaceUp),
        nameof(GamepadButton.LeftTrigger1),
        nameof(GamepadButton.RightTrigger1),
        nameof(GamepadButton.LeftTrigger2),
        nameof(GamepadButton.RightTrigger2)
    };

    private static RiftWorldActionBarSlotSettings[] _slots = CreateDefaults();
    private static bool _loaded;
    private static double _nextAbilityRefresh;
    private static IReadOnlyList<ActionBarAbilityInfo> _abilities = Array.Empty<ActionBarAbilityInfo>();

    /// <summary>True for the frame a numbered action-bar key was consumed, so scene hotkeys do not also fire.</summary>
    public static bool ConsumedSceneHotkey { get; private set; }

    private static string SettingsPath => Path.Combine(GameProject.Root, "RiftWorldActionBar.json");

    private static RiftWorldActionBarSlotSettings[] CreateDefaults()
    {
        var result = new RiftWorldActionBarSlotSettings[SlotCount];
        for (int i = 0; i < SlotCount; i++)
            result[i] = new RiftWorldActionBarSlotSettings("", DefaultKeys[i], DefaultPads[i]);
        return result;
    }

    private static void EnsureLoaded()
    {
        lock (Gate)
        {
            if (_loaded) return;
            _loaded = true;
            try
            {
                if (!File.Exists(SettingsPath)) return;
                var loaded = JsonSerializer.Deserialize<RiftWorldActionBarSlotSettings[]>(File.ReadAllText(SettingsPath));
                if (loaded is null) return;
                for (int i = 0; i < Math.Min(SlotCount, loaded.Length); i++)
                {
                    var slot = loaded[i];
                    if (slot is null) continue;
                    _slots[i] = new RiftWorldActionBarSlotSettings(
                        slot.AbilityCode ?? "",
                        ValidKeyboard(slot.KeyboardKey) ? slot.KeyboardKey : DefaultKeys[i],
                        ValidGamepad(slot.GamepadButton) ? slot.GamepadButton : DefaultPads[i]);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
            {
                Console.WriteLine("[ACTION BAR] Could not load RiftWorldActionBar.json: " + ex.Message);
            }
        }
    }

    private static void SaveLocked()
    {
        try
        {
            Directory.CreateDirectory(GameProject.Root);
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(_slots, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            Console.WriteLine("[ACTION BAR] Could not save slot bindings: " + ex.Message);
        }
    }

    private static bool ValidKeyboard(string? name) =>
        !string.IsNullOrWhiteSpace(name) && Enum.TryParse(name, true, out KeyboardKey key) &&
        Enum.IsDefined(typeof(KeyboardKey), key) && key != KeyboardKey.Null;

    private static bool ValidGamepad(string? name) =>
        !string.IsNullOrWhiteSpace(name) && Enum.TryParse(name, true, out GamepadButton button) &&
        Enum.IsDefined(typeof(GamepadButton), button) && button != GamepadButton.Unknown;

    public static RiftWorldActionBarSlotSettings GetSlotSettings(int slot)
    {
        EnsureLoaded();
        if ((uint)slot >= SlotCount) throw new ArgumentOutOfRangeException(nameof(slot));
        lock (Gate)
            return _slots[slot] with { };
    }

    public static void SetSlotAbilityCode(int slot, string? abilityCode)
    {
        EnsureLoaded();
        if ((uint)slot >= SlotCount) throw new ArgumentOutOfRangeException(nameof(slot));
        lock (Gate)
        {
            var current = _slots[slot];
            _slots[slot] = current with { AbilityCode = (abilityCode ?? "").Trim() };
            SaveLocked();
        }
    }

    public static void SetSlotControllerBindings(int slot, string keyboardKey, string gamepadButton)
    {
        EnsureLoaded();
        if ((uint)slot >= SlotCount) throw new ArgumentOutOfRangeException(nameof(slot));
        if (!ValidKeyboard(keyboardKey)) throw new ArgumentException("Unknown keyboard key: " + keyboardKey, nameof(keyboardKey));
        if (!ValidGamepad(gamepadButton)) throw new ArgumentException("Unknown gamepad button: " + gamepadButton, nameof(gamepadButton));
        lock (Gate)
        {
            var current = _slots[slot];
            _slots[slot] = current with { KeyboardKey = keyboardKey, GamepadButton = gamepadButton };
            SaveLocked();
        }
    }

    private static void RefreshAbilities()
    {
        if (Rl.GetTime() < _nextAbilityRefresh) return;
        _nextAbilityRefresh = Rl.GetTime() + 0.25;
        var service = RiftWorldAdminServiceRegistry.Current;
        _abilities = service is { IsDisposed: false }
            ? service.GetLearnedAbilities()
            : Array.Empty<ActionBarAbilityInfo>();
    }

    private static ActionBarAbilityInfo? ResolveAbility(int slot)
    {
        var settings = GetSlotSettings(slot);
        if (!string.IsNullOrWhiteSpace(settings.AbilityCode))
            return _abilities.FirstOrDefault(a => string.Equals(a.AbilityCode, settings.AbilityCode, StringComparison.OrdinalIgnoreCase));
        return slot < _abilities.Count ? _abilities[slot] : null;
    }

    /// <summary>Called by App3D once per frame, immediately after KeyEvents.Poll(). Does not call FrameTick/Pump.</summary>
    public static void Update(World world)
    {
        ConsumedSceneHotkey = false;
        if (!world.PlayMode) return;

        EnsureLoaded();
        RefreshAbilities();
        var service = RiftWorldAdminServiceRegistry.Current;
        if (service is null || service.IsDisposed) return;

        bool gamepadAvailable = Rl.IsGamepadAvailable(0);
        bool keyboardAvailable = !Editor.Gui.WantsKeyboard;
        for (int i = 0; i < SlotCount; i++)
        {
            var ability = ResolveAbility(i);
            if (ability is null || !ability.Enabled) continue;

            var settings = GetSlotSettings(i);
            // Initialise before the short-circuit expression: when keyboard input is
            // unavailable (for example while an editor text field owns focus), the
            // parser is not evaluated and C# definite-assignment analysis must still
            // see a valid value for the later key-number check.
            KeyboardKey key = KeyboardKey.Null;
            bool keyPressed = keyboardAvailable &&
                Enum.TryParse(settings.KeyboardKey, true, out key) &&
                Enum.IsDefined(typeof(KeyboardKey), key) && KeyEvents.WasPressed(key);
            bool padPressed = gamepadAvailable &&
                Enum.TryParse(settings.GamepadButton, true, out GamepadButton pad) &&
                Enum.IsDefined(typeof(GamepadButton), pad) && Rl.IsGamepadButtonPressed(0, pad);

            if (!keyPressed && !padPressed) continue;
            if (service.Enqueue(new UseActionBarAbilityAction(ability.AbilityCode)))
            {
                // Number keys are also SharpEngine's scene-switch shortcuts. Consume them when used as abilities.
                int keyNumber = (int)key;
                if (keyPressed && keyNumber >= (int)KeyboardKey.One && keyNumber <= (int)KeyboardKey.Eight)
                    ConsumedSceneHotkey = true;
            }
        }
    }

    /// <summary>Draws the eight-slot HUD at the bottom centre of the game view.</summary>
    public static void Draw(World world)
    {
        if (!world.PlayMode) return;
        EnsureLoaded();
        RefreshAbilities();

        int slotWidth = 88;
        int slotHeight = 66;
        int gap = 7;
        int totalWidth = SlotCount * slotWidth + (SlotCount - 1) * gap;
        int startX = Math.Max(10, (Rl.GetScreenWidth() - totalWidth) / 2);
        int y = Rl.GetScreenHeight() - slotHeight - 24;
        int panelX = startX - 10;
        int panelY = y - 30;
        int panelWidth = totalWidth + 20;

        Rl.DrawRectangle(panelX, panelY, panelWidth, slotHeight + 42, new Color(12, 15, 22, 218));
        Rl.DrawRectangleLines(panelX, panelY, panelWidth, slotHeight + 42, new Color(75, 91, 116, 230));
        Rl.DrawText("MMORPG ACTION BAR", panelX + 10, panelY + 6, 14, Color.White);

        var service = RiftWorldAdminServiceRegistry.Current;
        bool canClick = service is { IsDisposed: false } && !Editor.AdminEditor.MouseOverUi;
        var mouse = Rl.GetMousePosition();
        bool mousePressed = canClick && !Editor.Gui.WantsKeyboard && Rl.IsMouseButtonPressed(MouseButton.Left);

        for (int i = 0; i < SlotCount; i++)
        {
            int x = startX + i * (slotWidth + gap);
            var rect = new Rectangle(x, y, slotWidth, slotHeight);
            bool hover = Rl.CheckCollisionPointRec(mouse, rect);
            var ability = ResolveAbility(i);
            bool active = ability is { Enabled: true } && service is { IsDisposed: false };
            var fill = active
                ? (hover ? new Color(65, 91, 130, 255) : new Color(39, 54, 78, 255))
                : new Color(31, 34, 42, 238);

            Rl.DrawRectangleRec(rect, fill);
            Rl.DrawRectangleLinesEx(rect, hover ? 2f : 1f, hover ? new Color(135, 185, 255, 255) : new Color(82, 91, 108, 255));

            var settings = GetSlotSettings(i);
            string keyLabel = FriendlyKey(settings.KeyboardKey) + " / " + FriendlyPad(settings.GamepadButton);
            Rl.DrawText(Fit(keyLabel, slotWidth - 10), x + 6, y + 5, 11, new Color(200, 215, 235, 255));
            string name = ability?.DisplayName ?? (settings.AbilityCode.Length > 0 ? "Not learned" : "Empty");
            Rl.DrawText(Fit(name, slotWidth - 10), x + 5, y + 25, 13, active ? Color.White : new Color(145, 151, 162, 255));
            string footer = ability is null ? "—" : ability.Enabled ? ability.AbilityCode : "DISABLED";
            Rl.DrawText(Fit(footer, slotWidth - 10), x + 5, y + 45, 10, new Color(172, 182, 197, 255));

            if (mousePressed && hover && ability is { Enabled: true } && service is { IsDisposed: false })
                service.Enqueue(new UseActionBarAbilityAction(ability.AbilityCode));
        }

        string inputStatus = Rl.IsGamepadAvailable(0) ? "Keyboard + controller connected" : "Keyboard controls active | connect a gamepad for controller bindings";
        Rl.DrawText(Fit(inputStatus, panelWidth - 16), panelX + 10, y + slotHeight + 8, 10, new Color(145, 154, 169, 255));
    }

    private static string FriendlyKey(string name) => name switch
    {
        "One" => "1", "Two" => "2", "Three" => "3", "Four" => "4",
        "Five" => "5", "Six" => "6", "Seven" => "7", "Eight" => "8",
        _ => name
    };

    private static string FriendlyPad(string name) => name switch
    {
        "RightFaceDown" => "A/×", "RightFaceRight" => "B/○",
        "RightFaceLeft" => "X/□", "RightFaceUp" => "Y/△",
        "LeftTrigger1" => "LB", "RightTrigger1" => "RB",
        "LeftTrigger2" => "LT", "RightTrigger2" => "RT",
        _ => name
    };

    private static string Fit(string value, int width)
    {
        string result = value;
        while (result.Length > 1 && Rl.MeasureText(result, 13) > width)
            result = result[..^1];
        return result;
    }
}
