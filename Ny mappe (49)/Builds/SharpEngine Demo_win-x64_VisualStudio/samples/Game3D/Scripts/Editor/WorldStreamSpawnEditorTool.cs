using System;
using System.Numerics;
using Raylib_cs;

/// <summary>
/// Additive WorldStream entity spawner.
/// Creates native SharpEngine objects that use the normal editor gizmos.
/// These are local editor objects, not yet synchronized with SpacetimeDB.
/// </summary>
public sealed class WorldStreamSpawnEditorTool : EditorScript
{
    private int _spawnCount;

    public override void OnRegister(EditorApi editor)
    {
        editor.AddToolbarButton("Spawn WS Entity", world =>
        {
            SpawnEntity(world, editor, "Cube");
        });

        editor.AddCommand(
            "WorldStream - Spawn Cube Near Camera",
            world => SpawnEntity(world, editor, "Cube")
        );

        editor.AddCommand(
            "WorldStream - Spawn Sphere Near Camera",
            world => SpawnEntity(world, editor, "Sphere")
        );

        editor.AddPanel("WORLDSTREAM ENTITY SPAWNER", ui =>
        {
            ui.Heading("WORLDSTREAM SPAWNER");

            ui.Label("Spawned entities: " + _spawnCount);
            ui.Dim("Objects are created in the local editor world.");

            ui.Separator();

            if (ui.Button("Spawn Cube Near Camera"))
                SpawnEntity(editor.World, editor, "Cube");

            if (ui.Button("Spawn Sphere Near Camera"))
                SpawnEntity(editor.World, editor, "Sphere");

            ui.Separator();
            ui.Dim("Select, move, rotate and scale with native editor tools.");
            ui.Dim("SpacetimeDB synchronization is a separate next step.");
        });
    }

    private void SpawnEntity(
        World world,
        EditorApi editor,
        string primitive)
    {
        Vector3 position = GetCameraSpawnPosition(world);

        GameObject entity = world.CreatePrimitive(
            primitive,
            Color.White,
            position
        );

        _spawnCount++;

        entity.Name =
            "WorldStream Entity " + _spawnCount.ToString("D3");

        // Give this native scene object a persistent WorldStream identity.
        entity.AddComponent(new WorldStreamEntityLink
        {
            EntityId = Guid.NewGuid().ToString("N"),
            Scene = SceneManager.CurrentName,
            Kind = "editor_object",
            Archetype = primitive,
            ChunkX = 0,
            ChunkY = 0
        });

        entity.Transform.Scale =
            new Vector3(1.25f, 1.25f, 1.25f);

        // Use the actual SharpEngine editor selection and focus.
        editor.Select(entity);
        editor.FocusSelection();

        editor.Say(
            "Created " + entity.Name +
            " near the editor camera. Ready for editing."
        );
    }

    private Vector3 GetCameraSpawnPosition(World world)
    {
        if (world.TryGetCamera(out var camera))
        {
            Vector3 direction = camera.Target - camera.Position;

            if (direction.LengthSquared() < 0.0001f)
                direction = Vector3.UnitZ;

            direction = Vector3.Normalize(direction);

            return camera.Position + direction * 5.0f;
        }

        return new Vector3(0.0f, 1.0f, 5.0f);
    }
}
