using System.Numerics;
using Raylib_cs;
using SharpEngine.Graphics3D.Scripting;
using Rl = Raylib_cs.Raylib;

namespace SharpEngine.Graphics3D.Editor;

// ====================================================================================================================
//  Dynamic editor: everything the admin editor shows beyond its fixed layout is an EditorItem registered at run time.
//  The engine's own tools (BuiltInTools) and your scripts (Scripts/Editor/*.cs, class X : EditorScript) use the same API,
//  and a script reload re-registers all of it without restarting the editor.
// ====================================================================================================================

/// <summary>
/// One thing a tool adds to the editor: toolbar buttons, menu commands, inspector panels, object inspectors,
/// shortcuts, or standalone editor windows. The editor uses a closed record hierarchy and handles every item kind.
/// </summary>
public abstract record EditorItem
{
    private protected EditorItem() { }

    /// <summary>The tool that registered it (class name), for the error log.</summary>
    public string Owner { get; internal set; } = "";

    /// <summary>Set when its code threw; it is skipped until the scripts are reloaded.</summary>
    public bool Faulted { get; internal set; }
}

/// <summary>A button in the top toolbar.</summary>
public sealed record ToolbarButton(string Label, Action<World> Run) : EditorItem;

/// <summary>An entry in the toolbar's Tools menu.</summary>
public sealed record MenuCommand(string Name, Action<World> Run) : EditorItem;

/// <summary>A collapsible section at the bottom of the Inspector, always visible. <paramref name="Draw"/> runs every frame.</summary>
public sealed record PanelItem(string Title, Action<PanelBuilder> Draw) : EditorItem
{
    public bool Collapsed { get; set; }
}
/// <summary>A draggable, resizable tool window rendered over the editor viewport.</summary>
public sealed record FloatingPanel : EditorItem
{
    public FloatingPanel(string title, Action<PanelBuilder> draw, float width, float height)
    {
        Title = title;
        DrawPanel = draw;
        DefaultSize = new Vector2(width, height);
        Size = DefaultSize;
    }

    public string Title { get; }
    public Action<PanelBuilder> DrawPanel { get; }
    public Vector2 Position { get; set; } = new(float.NaN, float.NaN);
    public Vector2 Size { get; set; }
    public bool Visible { get; set; } = true;
    public bool Locked { get; set; }
    public bool Collapsed { get; set; }
    public bool EditModeOnly { get; set; }

    internal Vector2 DefaultSize { get; }
    internal bool Dragging { get; set; }
    internal bool Resizing { get; set; }
    internal Vector2 GrabOffset { get; set; }
    internal Vector2 ResizeStartMouse { get; set; }
    internal Vector2 ResizeStartSize { get; set; }
    // A field is required because Gui.BeginScroll takes the scroll value by ref.
    internal float Scroll;
    internal float ContentHeight { get; set; } = 480f;

    public void SaveLayout() => EditorExtensions.SaveFloatingLayout(this);
    public void ResetLayout() => EditorExtensions.ResetFloatingLayout(this);
}


/// <summary>A standalone modal editor window. Unlike PanelItem, this is drawn over the editor viewport.</summary>
public sealed record EditorWindowItem(string Title, Action<PanelBuilder> Draw) : EditorItem
{
    public bool IsOpen { get; set; }
    internal float Scroll { get; set; }
    internal float ContentHeight { get; set; }
}

/// <summary>
/// A section in the Inspector for the selected object. <paramref name="Component"/> limits it to objects that have that component
/// (null = every object).
/// </summary>
public sealed record ObjectInspector(Type? Component, string Title, Action<PanelBuilder, GameObject> Draw) : EditorItem
{
    public bool Collapsed { get; set; }
}

/// <summary>A keyboard shortcut (works while the editor is visible and no text box has focus).</summary>
public sealed record ShortcutItem(KeyboardKey Key, bool Ctrl, bool Shift, string Name, Action<World> Run) : EditorItem;

/// <summary>
/// Base class of editor tools. Write them in Scripts/Editor (Code editor: Create Editor Script). One instance is created when the
/// editor starts and again every time the scripts are recompiled; register what you need in <see cref="OnRegister"/>.
/// </summary>
public abstract class EditorScript
{
    /// <summary>The scene being edited.</summary>
    public World World { get; internal set; } = null!;

    /// <summary>Turn the tool off (no more OnUpdate calls). A tool that throws is switched off automatically.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Name of the open scene.</summary>
    public string CurrentScene => SceneManager.CurrentName;

    /// <summary>Called once after the tool was created. Add buttons, commands, panels and shortcuts to <paramref name="editor"/>.</summary>
    public virtual void OnRegister(EditorApi editor) { }

    /// <summary>Every frame while the editor runs (edit mode and play mode).</summary>
    public virtual void OnUpdate(float dt) { }

    /// <summary>The selected object changed (null = nothing selected).</summary>
    public virtual void OnSelectionChanged(GameObject? selected) { }

    /// <summary>A scene was opened.</summary>
    public virtual void OnSceneLoaded(string scene) { }
}

/// <summary>What an <see cref="EditorScript"/> uses to add things to the editor.</summary>
public sealed class EditorApi
{
    private readonly string _owner;
    internal EditorApi(string owner, World world) { _owner = owner; World = world; }

    public World World { get; }

    /// <summary>The selected object (null when none or a folder is selected).</summary>
    public GameObject? Selected => AdminEditor.Selected;

    /// <summary>The selected hierarchy folder (like "Town/Houses") or null.</summary>
    public string? SelectedFolder => AdminEditor.SelectedFolder;

    public void Select(GameObject? go) => AdminEditor.Selected = go;

    /// <summary>Flies the editor view to the selection (same as pressing F).</summary>
    public void FocusSelection() => AdminEditor.FocusSelectedPublic(World);

    /// <summary>Shows a message in the editor's status bar.</summary>
    public void Say(string message) => AdminEditor.SayPublic(message);

    private T Add<T>(T item) where T : EditorItem
    {
        item.Owner = _owner;
        EditorExtensions.AddItem(item);
        return item;
    }

    /// <summary>A button in the toolbar.</summary>
    public ToolbarButton AddToolbarButton(string label, Action<World> run) => Add(new ToolbarButton(label, run));

    /// <summary>An entry in the toolbar's Tools menu.</summary>
    public MenuCommand AddCommand(string name, Action<World> run) => Add(new MenuCommand(name, run));

    /// <summary>A section at the bottom of the Inspector. Its <paramref name="draw"/> runs every frame, so it can show live values.</summary>
    public PanelItem AddPanel(string title, Action<PanelBuilder> draw) => Add(new PanelItem(title, draw));
    /// <summary>Adds an independently draggable and resizable editor viewport window.</summary>
    public FloatingPanel AddFloatingPanel(string title, Action<PanelBuilder> draw, float width = 440f, float height = 520f) => Add(new FloatingPanel(title, draw, width, height));

    /// <summary>Registers a standalone dynamic editor window. Set openOnRegister to show it immediately.</summary>
    public EditorWindowItem AddWindow(string title, Action<PanelBuilder> draw, bool openOnRegister = false) =>
        Add(new EditorWindowItem(title, draw) { IsOpen = openOnRegister });

    /// <summary>A section in the Inspector for every selected object.</summary>
    public ObjectInspector AddObjectInspector(string title, Action<PanelBuilder, GameObject> draw) => Add(new ObjectInspector(null, title, draw));

    /// <summary>A section in the Inspector for selected objects that have component <typeparamref name="T"/>.</summary>
    public ObjectInspector AddObjectInspector<T>(string title, Action<PanelBuilder, GameObject> draw) where T : Component =>
        Add(new ObjectInspector(typeof(T), title, draw));

    /// <summary>A keyboard shortcut.</summary>
    public ShortcutItem AddShortcut(KeyboardKey key, Action<World> run, bool ctrl = false, bool shift = false, string name = "") =>
        Add(new ShortcutItem(key, ctrl, shift, name.Length > 0 ? name : key.ToString(), run));
}

/// <summary>Draws labelled controls one below the other inside a panel. Every method returns true when the user changed something.</summary>
public sealed class PanelBuilder
{
    private readonly float _x, _w;
    private int _n;
    private const float LabelW = 112f;

    internal PanelBuilder(float x, float y, float w, int scope)
    {
        _x = x; Y = y; _w = w;
        Gui.SetScope(scope);
    }

    /// <summary>Where the next control is drawn.</summary>
    public float Y { get; private set; }

    /// <summary>Width available for controls.</summary>
    public float Width => _w;

    private string Key() => "x" + (_n++);

    public void Space(float height = 6f) => Y += height;

    public void Heading(string text)
    {
        var r = new Rectangle(_x - 4, Y, _w + 8, Gui.Row);
        Rl.DrawRectangleRec(r, Gui.PanelHeader);
        Gui.TextLeft(r, Gui.FitText(text, r.Width - 8), Gui.TextCol, 6);
        Y += Gui.Row + 4;
    }

    public void Label(string text, bool dim = false)
    {
        Gui.TextLeft(new Rectangle(_x, Y, _w, Gui.Row), Gui.FitText(text, _w), dim ? Gui.TextDim : Gui.TextCol);
        Y += Gui.Row + 2;
    }

    public void Dim(string text) => Label(text, dim: true);

    public void Separator()
    {
        Rl.DrawLine((int)_x, (int)(Y + 3), (int)(_x + _w), (int)(Y + 3), new Color(70, 72, 80, 255));
        Y += 8;
    }

    /// <summary>A full-width button. True on the frame it is clicked.</summary>
    public bool Button(string text)
    {
        bool hit = Gui.Button(new Rectangle(_x, Y, _w, Gui.Row + 2), text);
        Y += Gui.Row + 6;
        return hit;
    }

    /// <summary>Several buttons side by side. Returns the index of the clicked one, or -1.</summary>
    public int Buttons(params string[] labels)
    {
        int clicked = -1;
        float gap = 4f, bw = (_w - gap * (labels.Length - 1)) / Math.Max(1, labels.Length);
        for (int i = 0; i < labels.Length; i++)
            if (Gui.Button(new Rectangle(_x + i * (bw + gap), Y, bw, Gui.Row + 2), labels[i])) clicked = i;
        Y += Gui.Row + 6;
        return clicked;
    }

    private Rectangle Field(string label)
    {
        Gui.Text(_x, Y + (Gui.Row - Gui.FontSize) / 2f, Gui.FitText(label, LabelW - 4), Gui.TextDim);
        var r = new Rectangle(_x + LabelW, Y, _w - LabelW, Gui.Row);
        Y += Gui.Row + 3;
        return r;
    }

    public bool Toggle(string label, ref bool value) => Gui.Checkbox(Field(label), Key(), "", ref value);

    public bool Slider(string label, ref float value, float min, float max) => Gui.Slider(Field(label), Key(), ref value, min, max);

    public bool Slider(string label, ref int value, int min, int max)
    {
        float f = value;
        if (!Gui.Slider(Field(label), Key(), ref f, min, max)) return false;
        value = (int)MathF.Round(f);
        return true;
    }

    public bool Text(string label, ref string value) => Gui.TextField(Field(label), Key(), ref value);

    public bool Dropdown(string label, string[] options, ref int index) => Gui.Dropdown(Field(label), Key(), options, ref index);
}

/// <summary>The registry the admin editor draws from.</summary>
public static class EditorExtensions
{
    private static readonly List<EditorItem> _items = new();
    private static readonly Dictionary<string, Action<PanelBuilder>> _adminManagerPages = new(StringComparer.OrdinalIgnoreCase);
    private static readonly List<EditorScript> _scripts = new();
    private static readonly HashSet<System.Reflection.Assembly> _externalAssemblies = new();
    private static bool _dirty = true;
    private static World? _world;
    private static GameObject? _lastSelected;
    private static string _lastScene = "";

    static EditorExtensions() => ScriptManager.Applied += () => _dirty = true;

    public static IReadOnlyList<EditorItem> Items => _items;

    /// <summary>Registers a page inside a host admin manager (not a separate Inspector panel or window).</summary>
    public static void RegisterAdminManagerPage(string key, Action<PanelBuilder> draw)
    {
        if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("A page key is required.", nameof(key));
        if (draw is null) throw new ArgumentNullException(nameof(draw));
        _adminManagerPages[key.Trim()] = draw;
    }

    /// <summary>Draws one dynamically registered page inside the existing manager panel.</summary>
    public static bool DrawAdminManagerPage(string key, PanelBuilder ui)
    {
        if (string.IsNullOrWhiteSpace(key)) return false;
        if (!_adminManagerPages.TryGetValue(key.Trim(), out var draw))
        {
            ui.Dim("The " + key + " module is not registered. Reload Editor Scripts and try again.");
            return false;
        }
        draw(ui);
        return true;
    }
    public static IReadOnlyList<EditorScript> Scripts => _scripts;

    internal static bool HasOpenWindows =>
        _items.OfType<EditorWindowItem>().Any(w => w.IsOpen && !w.Faulted);

    /// <summary>Forget everything and register all tools again on the next frame.</summary>
    public static void Reload() => _dirty = true;

    internal static void AddItem(EditorItem item)
    {
        if (item is FloatingPanel floating) RestoreFloatingLayout(floating);
        _items.Add(item);
    }

    /// <summary>Every EditorScript class: the engine's own and the ones compiled from Scripts/.</summary>
    /// <summary>Register public EditorScript types from a host application assembly.</summary>
    public static void RegisterAssembly(System.Reflection.Assembly assembly)
    {
        if (assembly is null) throw new ArgumentNullException(nameof(assembly));
        if (_externalAssemblies.Add(assembly)) _dirty = true;
    }
    public static IReadOnlyList<Type> ScriptTypes()
    {
        var found = new List<Type>(typeof(EditorScript).Assembly.GetTypes()
            .Where(t => t.IsPublic && !t.IsAbstract && typeof(EditorScript).IsAssignableFrom(t) && t.GetConstructor(Type.EmptyTypes) is not null));
        foreach (var assembly in _externalAssemblies)
        {
            Type[] externalTypes;
            try { externalTypes = assembly.GetTypes(); }
            catch (System.Reflection.ReflectionTypeLoadException ex)
            {
                externalTypes = ex.Types.Where(t => t is not null).Cast<Type>().ToArray();
            }
            found.AddRange(externalTypes.Where(t => t.IsPublic && !t.IsAbstract
                && typeof(EditorScript).IsAssignableFrom(t)
                && t.GetConstructor(Type.EmptyTypes) is not null));
        }        found.AddRange(ScriptManager.EditorTypes);
        return found.Distinct().OrderBy(t => t.Name, StringComparer.Ordinal).ToList();
    }

    private static void Rebuild(World world)
    {
        _items.Clear();
        _adminManagerPages.Clear();
        _scripts.Clear();
        _dirty = false;
        _world = world;
        foreach (var type in ScriptTypes())
        {
            try
            {
                var s = (EditorScript)Activator.CreateInstance(type)!;
                s.World = world;
                _scripts.Add(s);
                s.OnRegister(new EditorApi(type.Name, world));
            }
            catch (Exception ex) when (ErrorLog.IsRecoverable(ex))
            {
                ErrorLog.Report("editor script " + type.Name + ".OnRegister", ex);
            }
        }
    }

    private static void Guard(EditorScript s, string what, Action action)
    {
        try { action(); }
        catch (Exception ex) when (ErrorLog.IsRecoverable(ex))
        {
            s.Enabled = false;
            ErrorLog.Report($"editor script {s.GetType().Name}.{what}", ex);
        }
    }

    /// <summary>Runs an item's code; when it throws the item is switched off and the error goes to the log.</summary>
    internal static void Run(EditorItem item, Action action)
    {
        if (item.Faulted) return;
        try { action(); }
        catch (Exception ex) when (ErrorLog.IsRecoverable(ex))
        {
            item.Faulted = true;
            ErrorLog.Report($"editor tool {item.Owner} ({item.GetType().Name})", ex);
        }
    }

    /// <summary>Once per frame: (re)registers tools after a script reload and lets them update.</summary>
    public static void Update(World world, float dt)
    {
        if (_dirty || !ReferenceEquals(_world, world)) Rebuild(world);
        string scene = SceneManager.CurrentName;
        var sel = AdminEditor.Selected;
        bool selChanged = !ReferenceEquals(sel, _lastSelected), sceneChanged = scene != _lastScene;
        _lastSelected = sel; _lastScene = scene;
        foreach (var s in _scripts.ToList())
        {
            if (!s.Enabled) continue;
            if (selChanged) Guard(s, "OnSelectionChanged", () => s.OnSelectionChanged(sel));
            if (sceneChanged) Guard(s, "OnSceneLoaded", () => s.OnSceneLoaded(scene));
            Guard(s, "OnUpdate", () => s.OnUpdate(dt));
        }
    }

    /// <summary>Checks the shortcuts. <paramref name="queue"/> receives the code to run after the frame's drawing.</summary>
    internal static void HandleShortcuts(World world, bool ctrl, bool shift, Action<Action> queue)
    {
        foreach (var item in _items.ToList())
            if (item is ShortcutItem sc && !sc.Faulted && sc.Ctrl == ctrl && sc.Shift == shift && Rl.IsKeyPressed(sc.Key))
                queue(() => Run(sc, () => sc.Run(world)));
    }

    /// <summary>One exhaustive switch over every kind of item: what the editor shows for each.</summary>
    public static string Describe(EditorItem item) => item switch
    {
        ToolbarButton b => $"toolbar button '{b.Label}'",
        MenuCommand c => $"Tools command '{c.Name}'",
<<<<<<< Updated upstream
        PanelItem p => $"inspector panel '{p.Title}'",
        EditorWindowItem w => $"editor window '{w.Title}'",
=======
        PanelItem p => $"inspector panel '{p.Title}'",        FloatingPanel f => $"floating panel '{f.Title}'",
>>>>>>> Stashed changes
        ObjectInspector o => $"object inspector '{o.Title}'" + (o.Component is null ? "" : $" for {o.Component.Name}"),
        ShortcutItem s => $"shortcut {(s.Ctrl ? "Ctrl+" : "")}{(s.Shift ? "Shift+" : "")}{s.Key}",
        _ => item.GetType().Name,
    };

    // ---- drawing (called by AdminEditor) -------------------------------------------------------------------------

    internal static IEnumerable<ToolbarButton> ToolbarButtons => _items.OfType<ToolbarButton>().Where(b => !b.Faulted);
    internal static List<MenuCommand> Commands => _items.OfType<MenuCommand>().Where(c => !c.Faulted).ToList();

    /// <summary>Draws the object inspectors for <paramref name="selected"/> and then the panels. Returns the new y.</summary>
    internal static float DrawInspector(World world, GameObject? selected, float x, float y, float w)
    {
        int scope = 20000;
        foreach (var item in _items.ToList())
        {
            if (item.Faulted) continue;
            switch (item)
            {
                case ObjectInspector oi when selected is not null && !selected.IsScene && (oi.Component is null || selected.Components.Any(c => oi.Component.IsInstanceOfType(c))):
                    y = Section(oi.Title, oi.Collapsed, c => oi.Collapsed = c, x, y, w, scope++, ui => Run(oi, () => oi.Draw(ui, selected)));
                    break;
                case PanelItem p:
                    y = Section(p.Title, p.Collapsed, c => p.Collapsed = c, x, y, w, scope++, ui => Run(p, () => p.Draw(ui)));
                    break;
<<<<<<< Updated upstream
                case EditorWindowItem or ObjectInspector or ToolbarButton or MenuCommand or ShortcutItem:
=======
                case FloatingPanel:
                    break;   // drawn in the editor viewport, not the Inspector
                case ObjectInspector or ToolbarButton or MenuCommand or ShortcutItem:
>>>>>>> Stashed changes
                    break;   // not drawn in the inspector
            }
        }
        return y;
    }

<<<<<<< Updated upstream
    /// <summary>Draws standalone dynamic editor windows above the regular editor UI.</summary>
    internal static void DrawWindows()
    {
        var windows = _items.OfType<EditorWindowItem>()
            .Where(w => w.IsOpen && !w.Faulted)
            .ToList();
        if (windows.Count == 0) return;

        int scope = 42000;
        foreach (var window in windows)
        {
            float sw = Gui.ScreenWidth;
            float sh = Gui.ScreenHeight;
            float width = MathF.Min(960f, MathF.Max(360f, sw - 40f));
            float height = MathF.Min(820f, MathF.Max(280f, sh - 40f));
            var d = new Rectangle((sw - width) * 0.5f, (sh - height) * 0.5f, width, height);

            Rl.DrawRectangle(0, 0, (int)sw, (int)sh, new Color(0, 0, 0, 155));
            Rl.DrawRectangleRec(new Rectangle(d.X + 5, d.Y + 6, d.Width, d.Height), new Color(0, 0, 0, 100));
            Rl.DrawRectangleRec(d, Gui.PanelBg);
            Rl.DrawRectangleLinesEx(d, 1f, Gui.Border);

            var header = new Rectangle(d.X, d.Y, d.Width, 40f);
            Rl.DrawRectangleRec(header, Gui.PanelHeader);
            Gui.TextSized(d.X + 14f, d.Y + 8f, window.Title, 18, Gui.TextCol);

            var close = new Rectangle(d.X + d.Width - 38f, d.Y + 6f, 28f, 28f);
            if (Gui.Button(close, "X"))
            {
                window.IsOpen = false;
                continue;
            }

            var view = new Rectangle(d.X + 14f, d.Y + 48f, d.Width - 28f, d.Height - 62f);
            float scroll = window.Scroll;
            Gui.BeginScroll(view, ref scroll, MathF.Max(window.ContentHeight, view.Height));
            window.Scroll = scroll;
            float contentY = view.Y - scroll;
            var ui = new PanelBuilder(view.X + 2f, contentY, view.Width - 4f, scope++);
            Run(window, () => window.Draw(ui));
            window.ContentHeight = MathF.Max(view.Height, ui.Y - contentY + 6f);
            Gui.EndScroll(view);
=======

    // ---- draggable floating editor windows ----------------------------------------------------

    public static bool MouseOverFloatingUi { get; private set; }
    private static System.Text.Json.Nodes.JsonObject? _floatingLayouts;
    private static bool _floatingLayoutsLoaded;
    private static string FloatingLayoutPath => System.IO.Path.Combine(GameProject.Root, "EditorFloatingLayouts.json");

    private static System.Text.Json.Nodes.JsonObject FloatingLayouts
    {
        get
        {
            if (_floatingLayoutsLoaded && _floatingLayouts is not null) return _floatingLayouts;
            _floatingLayoutsLoaded = true;
            try
            {
                if (System.IO.File.Exists(FloatingLayoutPath) &&
                    System.Text.Json.Nodes.JsonNode.Parse(System.IO.File.ReadAllText(FloatingLayoutPath)) is System.Text.Json.Nodes.JsonObject parsed)
                    _floatingLayouts = parsed;
            }
            catch (Exception ex) when (ex is System.IO.IOException or System.UnauthorizedAccessException or System.Text.Json.JsonException)
            {
                System.Diagnostics.Debug.WriteLine("Could not read editor floating layouts: " + ex.Message);
            }
            return _floatingLayouts ??= new System.Text.Json.Nodes.JsonObject();
        }
    }

    private static string FloatingKey(FloatingPanel panel) => panel.Owner + "::" + panel.Title;

    private static float ReadLayoutFloat(System.Text.Json.Nodes.JsonObject node, string key, float fallback)
    {
        return float.TryParse(node[key]?.ToString(), System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out float value) && float.IsFinite(value) ? value : fallback;
    }

    private static bool ReadLayoutBool(System.Text.Json.Nodes.JsonObject node, string key, bool fallback)
    {
        return bool.TryParse(node[key]?.ToString(), out bool value) ? value : fallback;
    }

    private static void RestoreFloatingLayout(FloatingPanel panel)
    {
        if (FloatingLayouts[FloatingKey(panel)] is not System.Text.Json.Nodes.JsonObject saved) return;
        float x = ReadLayoutFloat(saved, "x", float.NaN);
        float y = ReadLayoutFloat(saved, "y", float.NaN);
        panel.Position = new Vector2(x, y);
        panel.Size = new Vector2(
            ReadLayoutFloat(saved, "width", panel.DefaultSize.X),
            ReadLayoutFloat(saved, "height", panel.DefaultSize.Y));
        panel.Visible = ReadLayoutBool(saved, "visible", true);
        panel.Locked = ReadLayoutBool(saved, "locked", false);
        panel.Collapsed = ReadLayoutBool(saved, "collapsed", false);
    }

    internal static void SaveFloatingLayout(FloatingPanel panel)
    {
        try
        {
            var saved = new System.Text.Json.Nodes.JsonObject
            {
                ["x"] = float.IsFinite(panel.Position.X) ? panel.Position.X : 0f,
                ["y"] = float.IsFinite(panel.Position.Y) ? panel.Position.Y : 0f,
                ["width"] = panel.Size.X,
                ["height"] = panel.Size.Y,
                ["visible"] = panel.Visible,
                ["locked"] = panel.Locked,
                ["collapsed"] = panel.Collapsed
            };
            FloatingLayouts[FloatingKey(panel)] = saved;
            System.IO.Directory.CreateDirectory(GameProject.Root);
            System.IO.File.WriteAllText(FloatingLayoutPath,
                FloatingLayouts.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) when (ex is System.IO.IOException or System.UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            System.Diagnostics.Debug.WriteLine("Could not save editor floating layout: " + ex.Message);
        }
    }

    internal static void ResetFloatingLayout(FloatingPanel panel)
    {
        FloatingLayouts.Remove(FloatingKey(panel));
        panel.Position = new Vector2(float.NaN, float.NaN);
        panel.Size = panel.DefaultSize;
        panel.Visible = true;
        panel.Locked = false;
        panel.Collapsed = false;
        panel.Dragging = false;
        panel.Resizing = false;
        try
        {
            System.IO.Directory.CreateDirectory(GameProject.Root);
            System.IO.File.WriteAllText(FloatingLayoutPath,
                FloatingLayouts.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) when (ex is System.IO.IOException or System.UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            System.Diagnostics.Debug.WriteLine("Could not reset editor floating layout: " + ex.Message);
        }
    }

    /// <summary>Draw registered floating panels after the normal editor docks. Called every editor frame.</summary>
    internal static void DrawFloatingPanels(World world)
    {
        MouseOverFloatingUi = false;
        if (AdminEditor.ModalOpen) return;

        float screenW = Gui.ScreenWidth;
        float screenH = Gui.ScreenHeight;
        foreach (var panel in _items.OfType<FloatingPanel>().ToList())
        {
            if (panel.Faulted || !panel.Visible || (panel.EditModeOnly && world.PlayMode)) continue;

            Vector2 oldPosition = panel.Position;
            Vector2 oldSize = panel.Size;
            bool oldVisible = panel.Visible;
            bool oldLocked = panel.Locked;
            bool oldCollapsed = panel.Collapsed;

            float minW = MathF.Min(320f, MathF.Max(240f, screenW - 16f));
            float minH = MathF.Min(180f, MathF.Max(140f, screenH - 16f));
            float width = Math.Clamp(panel.Size.X, minW, MathF.Max(minW, screenW - 16f));
            float height = Math.Clamp(panel.Size.Y, minH, MathF.Max(minH, screenH - 16f));
            panel.Size = new Vector2(width, height);

            if (!float.IsFinite(panel.Position.X) || !float.IsFinite(panel.Position.Y))
            {
                const float editorLeftDock = 238f;
                const float editorRightDock = 350f;
                float viewportWidth = screenW - editorLeftDock - editorRightDock;
                float startX = viewportWidth >= width
                    ? editorLeftDock + (viewportWidth - width) * 0.5f
                    : MathF.Max(8f, (screenW - width) * 0.5f);
                panel.Position = new Vector2(startX, MathF.Max(46f, (screenH - height) * 0.5f));
            }

            float x = Math.Clamp(panel.Position.X, 8f, MathF.Max(8f, screenW - width - 8f));
            float y = Math.Clamp(panel.Position.Y, 8f, MathF.Max(8f, screenH - (panel.Collapsed ? 34f : height) - 8f));
            panel.Position = new Vector2(x, y);
            float drawnHeight = panel.Collapsed ? 34f : height;
            var bounds = new Rectangle(x, y, width, drawnHeight);
            var header = new Rectangle(x, y, width, 34f);
            var closeRect = new Rectangle(x + width - 27f, y + 6f, 19f, 20f);
            var collapseRect = new Rectangle(x + width - 51f, y + 6f, 19f, 20f);
            var resizeRect = new Rectangle(x + width - 16f, y + height - 16f, 14f, 14f);

            if (!panel.Locked && !Gui.Busy && Gui.LeftPressed && !panel.Collapsed &&
                Rl.CheckCollisionPointRec(Gui.Mouse, resizeRect))
            {
                panel.Resizing = true;
                panel.ResizeStartMouse = Gui.Mouse;
                panel.ResizeStartSize = panel.Size;
            }
            else if (!panel.Locked && !Gui.Busy && Gui.LeftPressed &&
                     Rl.CheckCollisionPointRec(Gui.Mouse, header) &&
                     !Rl.CheckCollisionPointRec(Gui.Mouse, closeRect) &&
                     !Rl.CheckCollisionPointRec(Gui.Mouse, collapseRect))
            {
                panel.Dragging = true;
                panel.GrabOffset = Gui.Mouse - panel.Position;
            }

            if (panel.Dragging)
            {
                if (Gui.LeftDown)
                {
                    x = Math.Clamp(Gui.Mouse.X - panel.GrabOffset.X, 8f, MathF.Max(8f, screenW - width - 8f));
                    y = Math.Clamp(Gui.Mouse.Y - panel.GrabOffset.Y, 8f, MathF.Max(8f, screenH - drawnHeight - 8f));
                    panel.Position = new Vector2(x, y);
                }
                else if (Gui.LeftReleased)
                {
                    panel.Dragging = false;
                    SaveFloatingLayout(panel);
                }
            }

            if (panel.Resizing)
            {
                if (Gui.LeftDown)
                {
                    Vector2 delta = Gui.Mouse - panel.ResizeStartMouse;
                    float newW = Math.Clamp(panel.ResizeStartSize.X + delta.X, minW, MathF.Max(minW, screenW - x - 8f));
                    float newH = Math.Clamp(panel.ResizeStartSize.Y + delta.Y, minH, MathF.Max(minH, screenH - y - 8f));
                    panel.Size = new Vector2(newW, newH);
                    width = newW;
                    height = newH;
                }
                else if (Gui.LeftReleased)
                {
                    panel.Resizing = false;
                    SaveFloatingLayout(panel);
                }
            }

            x = panel.Position.X;
            y = panel.Position.Y;
            width = panel.Size.X;
            height = panel.Size.Y;
            drawnHeight = panel.Collapsed ? 34f : height;
            bounds = new Rectangle(x, y, width, drawnHeight);
            header = new Rectangle(x, y, width, 34f);
            closeRect = new Rectangle(x + width - 27f, y + 6f, 19f, 20f);
            collapseRect = new Rectangle(x + width - 51f, y + 6f, 19f, 20f);

            Rl.DrawRectangleRec(new Rectangle(x + 5f, y + 6f, width, drawnHeight), new Color(0, 0, 0, 110));
            Rl.DrawRectangleRec(bounds, new Color(12, 14, 19, 246));
            Rl.DrawRectangleLinesEx(bounds, 1.4f, new Color(127, 96, 48, 255));
            Rl.DrawRectangleRec(header, new Color(27, 29, 36, 255));
            Rl.DrawRectangleRec(new Rectangle(x, y + 32f, width, 2f), new Color(190, 145, 65, 255));
            Gui.TextSized(x + 12f, y + 9f, panel.Title, 15, new Color(235, 197, 121, 255), bold: true);

            int scope = (System.HashCode.Combine(panel.Owner, panel.Title) & 0x3ffffffe);
            Gui.SetScope(scope);
            if (Gui.Button(closeRect, "x"))
            {
                panel.Visible = false;
                SaveFloatingLayout(panel);
            }
            else if (Gui.Button(collapseRect, panel.Collapsed ? "+" : "-"))
            {
                panel.Collapsed = !panel.Collapsed;
                SaveFloatingLayout(panel);
            }

            if (!panel.Collapsed)
            {
                var body = new Rectangle(x + 8f, y + 40f, width - 16f, height - 48f);
                Rl.DrawRectangleRec(body, new Color(18, 21, 28, 248));
                Rl.DrawRectangleLinesEx(body, 1f, new Color(72, 60, 42, 255));
                Gui.BeginScroll(body, ref panel.Scroll, panel.ContentHeight);
                float contentStart = body.Y + 7f - panel.Scroll;
                var builder = new PanelBuilder(body.X + 8f, contentStart, body.Width - 16f, scope + 1);
                Run(panel, () => panel.DrawPanel(builder));
                panel.ContentHeight = MathF.Max(body.Height, builder.Y - contentStart + 8f);
                Gui.EndScroll(body);

                Rl.DrawLineEx(new Vector2(x + width - 12f, y + height - 4f), new Vector2(x + width - 4f, y + height - 12f), 1.5f, new Color(190, 145, 65, 255));
                Rl.DrawLineEx(new Vector2(x + width - 8f, y + height - 4f), new Vector2(x + width - 4f, y + height - 8f), 1.5f, new Color(190, 145, 65, 255));
            }

            if (Rl.CheckCollisionPointRec(Gui.Mouse, bounds) || panel.Dragging || panel.Resizing)
                MouseOverFloatingUi = true;

            if (panel.Position != oldPosition || panel.Size != oldSize || panel.Visible != oldVisible ||
                panel.Locked != oldLocked || panel.Collapsed != oldCollapsed)
            {
                // Persist edits made by the tool UI; active drags save on release to avoid disk writes every frame.
                if (!panel.Dragging && !panel.Resizing)
                    SaveFloatingLayout(panel);
            }
>>>>>>> Stashed changes
        }
    }
    private static float Section(string title, bool collapsed, Action<bool> setCollapsed, float x, float y, float w, int scope, Action<PanelBuilder> draw)
    {
        y += 6;
        Gui.SetScope(scope + 5000);
        var head = new Rectangle(x - 4, y, w + 8, Gui.Row);
        bool hot = Gui.IsHot(head);
        Rl.DrawRectangleRec(head, hot ? Gui.Hover : Gui.PanelHeader);
        Gui.TextLeft(head, (collapsed ? "[+] " : "[-] ") + Gui.FitText(title, head.Width - 30), Gui.TextCol, 6);
        if (hot && Gui.LeftPressed && !Gui.Busy) setCollapsed(!collapsed);
        y += Gui.Row + 4;
        if (collapsed) return y;
        var ui = new PanelBuilder(x, y, w, scope);
        draw(ui);
        return ui.Y;
    }
}
