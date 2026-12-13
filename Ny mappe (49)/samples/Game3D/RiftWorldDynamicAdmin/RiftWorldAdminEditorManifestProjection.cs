#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Game3D.RiftWorldDynamicAdmin;

/// <summary>
/// Applies the subscribed server manifest to the local editor allow-list. The
/// manifest can rename, order or disable an installed editor, but cannot add
/// executable code or remote view implementations.
/// </summary>
public static class RiftWorldAdminEditorManifestProjection
{
    public static IReadOnlyList<AdminEditorDescriptor> Visible(
        IReadOnlyList<AdminEditorDescriptor> localAllowList,
        IReadOnlyList<RiftWorldAdminLiveRow> manifest,
        string searchText)
    {
        var resolved = new List<AdminEditorDescriptor>(localAllowList.Count);
        foreach (AdminEditorDescriptor local in localAllowList)
        {
            RiftWorldAdminLiveRow? remote = manifest.FirstOrDefault(row =>
                string.Equals(row.Get("ModuleId"), local.Id, StringComparison.OrdinalIgnoreCase));

            // Keep Overview and Modules reachable so an administrator can recover
            // from an accidental disable of the rest of the workspace.
            if (remote is not null && !remote.GetBool("Enabled", true) &&
                local.Id != "overview" && local.Id != "modules")
                continue;

            string title = remote?.Get("Title", local.Title) ?? local.Title;
            string description = remote?.Get("Description", local.Description) ?? local.Description;
            int sortOrder = local.SortOrder;
            if (remote is not null && uint.TryParse(remote.Get("SortOrder"), out uint remoteOrder))
                sortOrder = remoteOrder > int.MaxValue ? int.MaxValue : (int)remoteOrder;

            resolved.Add(local with
            {
                Title = string.IsNullOrWhiteSpace(title) ? local.Title : title,
                Description = string.IsNullOrWhiteSpace(description) ? local.Description : description,
                SortOrder = sortOrder
            });
        }

        IEnumerable<AdminEditorDescriptor> ordered = resolved
            .OrderBy(editor => editor.SortOrder)
            .ThenBy(editor => editor.Title, StringComparer.OrdinalIgnoreCase);
        string query = (searchText ?? string.Empty).Trim();
        if (query.Length == 0) return ordered.ToArray();

        return ordered.Where(editor =>
            editor.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            editor.Group.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            editor.Description.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
    }
}
