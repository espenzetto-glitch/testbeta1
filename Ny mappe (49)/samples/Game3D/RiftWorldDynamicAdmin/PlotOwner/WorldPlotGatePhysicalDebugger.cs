#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Reflection;
using Raylib_cs;
using SharpEngine.Graphics3D;

namespace Game3D;

/// <summary>
/// Runtime-only physical diagnostics anchored to the actual ScenePortal component
/// for a plot. It draws a spatial gate frame and trigger-volume guide without
/// editing, replacing or serializing the portal or its collider.
/// </summary>
public static class WorldPlotGatePhysicalDebugger
{
    private static readonly List<GameObject> Visuals = new();
    private static World? _visualWorld;
    private static string _plotId = string.Empty;
    private static GameObject? _gateObject;
    private static Vector3? _anchor;
    private static Quaternion? _gateRotation;
    private static string _componentSummary = "Not scanned";
    private static string _colliderDetails = "Collider geometry not inspected";
    private static Vector3? _colliderSize;
    private static Vector3 _colliderCenter;
    private static string _status = "Gate physical debugger is idle.";
    private static bool _enabled;
    private static bool _built;

    public static bool Enabled => _enabled;
    public static string GateObjectName => _gateObject?.Name ?? "NOT FOUND";
    public static string AnchorPosition => _anchor is { } p ? $"{p.X:0.00}, {p.Y:0.00}, {p.Z:0.00}" : "--";
    public static string ComponentSummary => _componentSummary;
    public static string ColliderDetails => _colliderDetails;
    public static string Status => _status;
    public static World? CurrentWorld => _visualWorld;

    public static void SelectPlot(string plotId)
    {
        string next = plotId?.Trim() ?? string.Empty;
        if (string.Equals(_plotId, next, StringComparison.Ordinal)) return;
        _plotId = next;
        _gateObject = null;
        _anchor = null;
        _gateRotation = null;
        _built = false;
        _status = string.IsNullOrWhiteSpace(next) ? "No owned plot selected." : "Waiting for the plot's physical ScenePortal.";
    }

    public static void Toggle(string plotId)
    {
        if (!string.Equals(_plotId, plotId, StringComparison.Ordinal)) SelectPlot(plotId);
        _enabled = !_enabled;
        _built = false;
        if (!_enabled)
        {
            if (_visualWorld is not null) ClearVisuals(_visualWorld);
            _status = "Physical gate overlay hidden. No collider or portal changes were made.";
        }
        else
        {
            _status = "Scanning the active scene for the selected plot's ScenePortal...";
        }
    }

    /// <summary>Hooked into World.Render3D alongside the existing plot debugger.</summary>
    public static void Draw3D(World world)
    {
        if (!_enabled || string.IsNullOrWhiteSpace(_plotId))
        {
            if (_visualWorld is not null && Visuals.Count > 0) ClearVisuals(_visualWorld);
            _visualWorld = world;
            _built = false;
            return;
        }

        _visualWorld = world;
        GameObject? gate = FindGateObject(world, _plotId);
        if (gate is null)
        {
            if (Visuals.Count > 0) ClearVisuals(world);
            _gateObject = null;
            _anchor = null;
            _gateRotation = null;
            _built = false;
            _status = "No ScenePortal with GatePlotId='" + _plotId + "' was found in the current loaded world. Open the plot scene and check that the portal has GatePlotId assigned.";
            return;
        }

        Vector3? position = ReadPosition(gate);
        if (position is null)
        {
            _status = "ScenePortal found ('" + gate.Name + "'), but its Transform.Position could not be read.";
            return;
        }

        Quaternion rotation = ReadRotation(gate);
        bool rotationChanged = !_gateRotation.HasValue || MathF.Abs(Quaternion.Dot(rotation, _gateRotation.Value)) < 0.9999f;
        bool changed = !ReferenceEquals(gate, _gateObject) || _anchor is null ||
            Vector3.DistanceSquared(position.Value, _anchor.Value) > 0.0001f || rotationChanged;
        if (changed)
        {
            ClearVisuals(world);
            _gateObject = gate;
            _anchor = position;
            _gateRotation = rotation;
            _built = false;
        }

        _componentSummary = ReadComponents(gate);
        ReadColliderGeometry(gate, position.Value);
        if (!_built)
        {
            BuildPhysicalOverlay(world, gate, position.Value, rotation);
            _built = true;
        }
    }

    private static void BuildPhysicalOverlay(World world, GameObject gate, Vector3 anchor, Quaternion rotation)
    {
        Vector3 TransformOffset(Vector3 local) => anchor + Vector3.Transform(local, rotation);
        string scene = ReadString(gate, "Scene", "SceneId", "Chunk") ?? "CurrentScene";
        const float postWidth = 0.14f;
        const float gateWidth = 2.2f;
        const float gateHeight = 2.8f;
        Color cyan = new(40, 214, 255, 255);
        Color green = new(95, 245, 160, 255);
        Color amber = new(255, 177, 65, 220);

        AddBox(world, "Gate physical left post", TransformOffset(new Vector3(-gateWidth * 0.5f, gateHeight * 0.5f, 0)), new Vector3(postWidth, gateHeight, postWidth), cyan, scene);
        AddBox(world, "Gate physical right post", TransformOffset(new Vector3(gateWidth * 0.5f, gateHeight * 0.5f, 0)), new Vector3(postWidth, gateHeight, postWidth), cyan, scene);
        AddBox(world, "Gate physical header", TransformOffset(new Vector3(0, gateHeight, 0)), new Vector3(gateWidth, postWidth, postWidth), green, scene);
        AddBox(world, "Gate physical threshold", TransformOffset(new Vector3(0, postWidth * 0.5f, 0)), new Vector3(gateWidth, postWidth, 0.30f), green, scene);
        Vector3 triggerSize = _colliderSize ?? new Vector3(gateWidth - 0.2f, gateHeight - 0.25f, 0.12f);
        Vector3 triggerCenter = _colliderSize.HasValue ? _colliderCenter : new Vector3(0, gateHeight * 0.5f, 0);
        triggerSize = new Vector3(MathF.Max(0.05f, MathF.Abs(triggerSize.X)), MathF.Max(0.05f, MathF.Abs(triggerSize.Y)), MathF.Max(0.05f, MathF.Abs(triggerSize.Z)));
        AddBox(world, "Gate trigger volume guide", TransformOffset(triggerCenter), triggerSize, amber, scene);

        _status = _colliderSize.HasValue
            ? "Physical gate frame drawn at the actual ScenePortal transform. Amber trigger guide uses detected collider dimensions. Runtime-only geometry; not saved to the scene."
            : "Physical gate frame drawn at the actual ScenePortal transform. No collider size was exposed, so amber trigger guide is an approximate 2.0 x 2.55 x 0.12 unit volume. Runtime-only; not saved.";
    }

    private static GameObject? FindGateObject(World world, string plotId)
    {
        foreach (GameObject candidate in world.Objects)
        {
            foreach (object component in candidate.Components)
            {
                string? componentPlot = ReadString(component, "GatePlotId", "PlotId", "GatePlotID");
                if (componentPlot is not null && string.Equals(componentPlot.Trim(), plotId, StringComparison.Ordinal))
                    return candidate;
            }
        }

        // Fallback for editor scenes where the portal tag is stored on the object name.
        foreach (GameObject candidate in world.Objects)
        {
            string name = candidate.Name ?? string.Empty;
            if (name.IndexOf(plotId, StringComparison.OrdinalIgnoreCase) >= 0 &&
                (name.IndexOf("gate", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("portal", StringComparison.OrdinalIgnoreCase) >= 0))
                return candidate;
        }
        return null;
    }

    private static Vector3? ReadPosition(GameObject gameObject)
    {
        object? transform = ReadMember(gameObject, "Transform");
        object? value = transform is null ? null : ReadMember(transform, "Position", "WorldPosition", "LocalPosition");
        value ??= ReadMember(gameObject, "Position", "WorldPosition");
        return value is Vector3 vector ? vector : null;
    }

    private static Quaternion ReadRotation(GameObject gameObject)
    {
        object? transform = ReadMember(gameObject, "Transform");
        object? value = transform is null ? null : ReadMember(transform, "Rotation", "WorldRotation");
        return value is Quaternion quaternion ? quaternion : Quaternion.Identity;
    }

    private static string ReadComponents(GameObject gameObject)
    {
        var names = new List<string>();
        foreach (object component in gameObject.Components)
        {
            string name = component.GetType().Name;
            if (name.Contains("Portal", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("Collider", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("Trigger", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("Gate", StringComparison.OrdinalIgnoreCase))
                names.Add(name);
        }
        return names.Count == 0 ? "No portal/collider component names found" : string.Join(", ", names.Distinct(StringComparer.Ordinal));
    }


    private static void ReadColliderGeometry(GameObject gameObject, Vector3 gateAnchor)
    {
        _colliderSize = null;
        _colliderCenter = Vector3.Zero;
        foreach (object component in gameObject.Components)
        {
            string typeName = component.GetType().Name;
            if (!typeName.Contains("Collider", StringComparison.OrdinalIgnoreCase) &&
                !typeName.Contains("Trigger", StringComparison.OrdinalIgnoreCase))
                continue;

            object? sizeValue = ReadMember(component, "Size", "BoxSize", "Dimensions");
            bool isExtents = false;
            if (sizeValue is null)
            {
                sizeValue = ReadMember(component, "Extents");
                isExtents = sizeValue is not null;
            }

            if (sizeValue is Vector3 size)
            {
                _colliderSize = isExtents ? size * 2f : size;
                object? centerValue = ReadMember(component, "Center", "LocalCenter", "Offset");
                if (centerValue is Vector3 center) _colliderCenter = center;
                _colliderDetails = typeName + " size " + F(_colliderSize.Value) + " center " + F(_colliderCenter);
                return;
            }

            object? bounds = ReadMember(component, "Bounds", "WorldBounds");
            if (bounds is not null)
            {
                object? boundsSize = ReadMember(bounds, "Size");
                object? boundsCenter = ReadMember(bounds, "Center");
                if (boundsSize is Vector3 bSize)
                {
                    _colliderSize = bSize;
                    if (boundsCenter is Vector3 bCenter) _colliderCenter = bCenter - gateAnchor;
                    _colliderDetails = typeName + " bounds size " + F(bSize) + " center " + F(_colliderCenter);
                    return;
                }
            }

            object? radiusValue = ReadMember(component, "Radius");
            object? heightValue = ReadMember(component, "Height");
            if (radiusValue is not null && heightValue is not null)
            {
                try
                {
                    float radius = Convert.ToSingle(radiusValue, CultureInfo.InvariantCulture);
                    float height = Convert.ToSingle(heightValue, CultureInfo.InvariantCulture);
                    _colliderSize = new Vector3(radius * 2f, height, radius * 2f);
                    _colliderDetails = typeName + " radius " + radius.ToString("0.##", CultureInfo.InvariantCulture) + " height " + height.ToString("0.##", CultureInfo.InvariantCulture);
                    return;
                }
                catch { }
            }
            _colliderDetails = typeName + " detected; size/center members are not exposed.";
            return;
        }
        _colliderDetails = "No collider/trigger component found on the ScenePortal GameObject.";
    }

    private static string F(Vector3 value) => value.X.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + ", " +
        value.Y.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + ", " +
        value.Z.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

    private static void AddBox(World world, string name, Vector3 position, Vector3 scale, Color color, string scene)
    {
        GameObject marker = world.CreatePrimitive("Cube", color, position);
        marker.Name = "[GATE PHYSICAL DEBUG] " + name;
        marker.Folder = "WorldPlots/Diagnostics/Gates/" + scene;
        marker.Transform.Scale = scale;
        MarkAsRuntimeOnly(marker, scene);
        Visuals.Add(marker);
    }

    private static void MarkAsRuntimeOnly(GameObject gameObject, string scene)
    {
        try
        {
            typeof(GameObject).GetProperty("Chunk", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(gameObject, scene);
        }
        catch (Exception ex)
        {
            _status = "Debug geometry exists, but runtime-only Chunk tagging failed: " + ex.Message;
        }
    }

    private static void ClearVisuals(World world)
    {
        foreach (GameObject marker in Visuals.ToList())
            if (!marker.Destroyed) world.Destroy(marker);
        Visuals.Clear();
    }

    private static object? ReadMember(object target, params string[] names)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.IgnoreCase;
        for (Type? type = target.GetType(); type is not null; type = type.BaseType)
        {
            foreach (string name in names)
            {
                PropertyInfo? property = type.GetProperty(name, flags | BindingFlags.DeclaredOnly);
                if (property is not null && property.CanRead && property.GetIndexParameters().Length == 0)
                {
                    try { return property.GetValue(target); } catch { }
                }
                FieldInfo? field = type.GetField(name, flags | BindingFlags.DeclaredOnly);
                if (field is not null)
                {
                    try { return field.GetValue(target); } catch { }
                }
            }
        }
        return null;
    }

    private static string? ReadString(object target, params string[] names) => ReadMember(target, names)?.ToString();
}
