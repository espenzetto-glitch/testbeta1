// RIFTWORLD_ADMIN_STUDIO_ASYNC_IDC_MODULE_V1
#nullable enable
using System;
using System.Linq;
using SpacetimeDB;

// Additive server module for the in-play-mode RiftWorld Admin Studio.
// It reuses the existing Module.WorldPlotAdmin table and the existing
// RiftWorld Async IDC outbox/reducer. It does not create another database,
// connection, player wallet, or authentication system.

public sealed record RiftWorldAdminStudioUpsertModuleCommand(
    string ModuleId,
    string Title,
    string Description,
    string ViewId,
    uint SortOrder,
    bool Enabled,
    string ConfigJson);

public sealed record RiftWorldAdminStudioSetModuleEnabledCommand(string ModuleId, bool Enabled);
public sealed record RiftWorldAdminStudioDeleteModuleCommand(string ModuleId);

public union RiftWorldAdminStudioServerCommand(
    RiftWorldAdminStudioUpsertModuleCommand,
    RiftWorldAdminStudioSetModuleEnabledCommand,
    RiftWorldAdminStudioDeleteModuleCommand);

public static partial class Module
{
    [SpacetimeDB.Table(Accessor = "RiftWorldAdminStudioModule", Public = true)]
    public partial struct RiftWorldAdminStudioModule
    {
        [SpacetimeDB.PrimaryKey]
        public string ModuleId;
        public string Title;
        public string Description;
        // ViewId selects a renderer already installed in the local game client.
        // This field is never interpreted as code or loaded as a remote assembly.
        public string ViewId;
        public uint SortOrder;
        public bool Enabled;
        public string ConfigJson;
        public long UpdatedUnixMicroseconds;
        public Identity UpdatedBy;
    }

    private static void DispatchRiftWorldAdminStudioCommand(
        ReducerContext ctx,
        RiftWorldAdminStudioServerCommand command)
    {
        switch (command)
        {
            case RiftWorldAdminStudioUpsertModuleCommand c:
                UpsertRiftWorldAdminStudioModuleCore(ctx, c);
                break;
            case RiftWorldAdminStudioSetModuleEnabledCommand c:
                SetRiftWorldAdminStudioModuleEnabledCore(ctx, c);
                break;
            case RiftWorldAdminStudioDeleteModuleCommand c:
                DeleteRiftWorldAdminStudioModuleCore(ctx, c);
                break;
            default:
                throw new Exception("Unsupported RiftWorld Admin Studio command.");
        }
    }

    private static bool IsRiftWorldAdminStudioAdmin(ReducerContext ctx) =>
        ctx.Db.WorldPlotAdmin.Iter().Any(row => row.Identity == ctx.Sender);

    private static void RequireRiftWorldAdminStudioAdmin(ReducerContext ctx)
    {
        if (!IsRiftWorldAdminStudioAdmin(ctx))
            throw new Exception("RiftWorld administrator permission required.");
    }

    private static void ValidateRiftWorldAdminStudioText(string value, string field, int maximumLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new Exception(field + " is required.");
        if (value.Length > maximumLength)
            throw new Exception(field + " exceeds " + maximumLength + " characters.");
    }

    private static void ValidateRiftWorldAdminStudioId(string value, string field)
    {
        ValidateRiftWorldAdminStudioText(value, field, 64);
        foreach (char c in value)
        {
            if (!((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-' || c == '_' || c == '.'))
                throw new Exception(field + " may contain only letters, numbers, dot, dash and underscore.");
        }
    }

    private static long RiftWorldAdminStudioNowMicroseconds(ReducerContext ctx) =>
        Convert.ToInt64(ctx.Timestamp.MicrosecondsSinceUnixEpoch);

    private static void UpsertRiftWorldAdminStudioModuleCore(
        ReducerContext ctx,
        RiftWorldAdminStudioUpsertModuleCommand command)
    {
        RequireRiftWorldAdminStudioAdmin(ctx);
        ValidateRiftWorldAdminStudioId(command.ModuleId, "ModuleId");
        ValidateRiftWorldAdminStudioText(command.Title, "Title", 80);
        ValidateRiftWorldAdminStudioText(command.ViewId, "ViewId", 64);
        if (command.Description is null || command.Description.Length > 512)
            throw new Exception("Description must be 512 characters or fewer.");

        string config = string.IsNullOrWhiteSpace(command.ConfigJson) ? "{}" : command.ConfigJson;
        if (config.Length > 8192)
            throw new Exception("ConfigJson must be 8192 characters or fewer.");

        var old = ctx.Db.RiftWorldAdminStudioModule.Iter()
            .FirstOrDefault(row => row.ModuleId == command.ModuleId);
        if (!string.IsNullOrWhiteSpace(old.ModuleId))
            ctx.Db.RiftWorldAdminStudioModule.Delete(old);

        ctx.Db.RiftWorldAdminStudioModule.Insert(new RiftWorldAdminStudioModule
        {
            ModuleId = command.ModuleId,
            Title = command.Title,
            Description = command.Description ?? string.Empty,
            ViewId = command.ViewId,
            SortOrder = command.SortOrder,
            Enabled = command.Enabled,
            ConfigJson = config,
            UpdatedUnixMicroseconds = RiftWorldAdminStudioNowMicroseconds(ctx),
            UpdatedBy = ctx.Sender
        });
    }

    private static void SetRiftWorldAdminStudioModuleEnabledCore(
        ReducerContext ctx,
        RiftWorldAdminStudioSetModuleEnabledCommand command)
    {
        RequireRiftWorldAdminStudioAdmin(ctx);
        ValidateRiftWorldAdminStudioId(command.ModuleId, "ModuleId");

        var old = ctx.Db.RiftWorldAdminStudioModule.Iter()
            .FirstOrDefault(row => row.ModuleId == command.ModuleId);
        if (string.IsNullOrWhiteSpace(old.ModuleId))
            throw new Exception("Admin Studio module was not found: " + command.ModuleId);

        ctx.Db.RiftWorldAdminStudioModule.Delete(old);
        old.Enabled = command.Enabled;
        old.UpdatedUnixMicroseconds = RiftWorldAdminStudioNowMicroseconds(ctx);
        old.UpdatedBy = ctx.Sender;
        ctx.Db.RiftWorldAdminStudioModule.Insert(old);
    }

    private static void DeleteRiftWorldAdminStudioModuleCore(
        ReducerContext ctx,
        RiftWorldAdminStudioDeleteModuleCommand command)
    {
        RequireRiftWorldAdminStudioAdmin(ctx);
        ValidateRiftWorldAdminStudioId(command.ModuleId, "ModuleId");

        // Built-in navigation entries are part of the client. They may be disabled,
        // but are not deleted from the server manifest by this reducer.
        if (command.ModuleId is "overview" or "players" or "world-rules" or "abilities" or
            "world-plots" or "gate" or "town-economy" or "worldstream" or "diskshape" or
            "world3d" or "async-idc" or "activity" or "modules")
            throw new Exception("Built-in Admin Studio modules cannot be deleted; disable them instead.");

        var old = ctx.Db.RiftWorldAdminStudioModule.Iter()
            .FirstOrDefault(row => row.ModuleId == command.ModuleId);
        if (!string.IsNullOrWhiteSpace(old.ModuleId))
            ctx.Db.RiftWorldAdminStudioModule.Delete(old);
    }

    [SpacetimeDB.Reducer]
    public static void UpsertRiftWorldAdminStudioModule(
        ReducerContext ctx,
        string moduleId,
        string title,
        string description,
        string viewId,
        uint sortOrder,
        bool enabled,
        string configJson) =>
        DispatchRiftWorldServerCommand(ctx,
            new RiftWorldAdminStudioServerCommandEnvelope(
                new RiftWorldAdminStudioUpsertModuleCommand(
                    moduleId, title, description, viewId, sortOrder, enabled, configJson)));

    [SpacetimeDB.Reducer]
    public static void SetRiftWorldAdminStudioModuleEnabled(
        ReducerContext ctx,
        string moduleId,
        bool enabled) =>
        DispatchRiftWorldServerCommand(ctx,
            new RiftWorldAdminStudioServerCommandEnvelope(
                new RiftWorldAdminStudioSetModuleEnabledCommand(moduleId, enabled)));

    [SpacetimeDB.Reducer]
    public static void DeleteRiftWorldAdminStudioModule(
        ReducerContext ctx,
        string moduleId) =>
        DispatchRiftWorldServerCommand(ctx,
            new RiftWorldAdminStudioServerCommandEnvelope(
                new RiftWorldAdminStudioDeleteModuleCommand(moduleId)));
}
