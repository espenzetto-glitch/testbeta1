// SHARPENGINE WORLDSTREAM DYNAMIC ADMIN STUDIO
// Separate additive UI. Uses existing WorldStreamBridge APIs.

(function () {
    "use strict";

    if (window.__worldStreamAdminInstalled) return;
    window.__worldStreamAdminInstalled = true;

    const host = document.createElement("div");
    host.id = "wsa-root";

    const style = document.createElement("style");

    style.textContent = `
      #wsa-root {
        position: fixed;
        inset: 0;
        z-index: 2147483100;
        pointer-events: none;
        font-family: Segoe UI, Arial, sans-serif;
        color: #e9efff;
      }

      #wsa-launch {
        position: absolute;
        bottom: 22px;
        right: 20px;
        pointer-events: auto;
        cursor: pointer;
        border: 1px solid #5877ad;
        border-radius: 9px;
        padding: 12px 17px;
        background: rgba(17,25,43,.97);
        color: #e9efff;
        font-weight: 800;
        letter-spacing: .8px;
        box-shadow: 0 7px 24px #0008;
      }

      #wsa-panel {
        pointer-events: auto;
        display: none;
        position: absolute;
        top: 55px;
        left: 20px;
        width: 440px;
        max-width: calc(100vw - 40px);
        max-height: calc(100vh - 100px);
        overflow-y: auto;
        background: rgba(11,16,29,.98);
        border: 1px solid #405477;
        border-radius: 12px;
        box-shadow: 0 14px 50px #000b;
        padding: 15px;
      }

      #wsa-header {
        display: flex;
        justify-content: space-between;
        align-items: center;
        gap: 10px;
        margin-bottom: 12px;
      }

      #wsa-title {
        font-weight: 900;
        letter-spacing: 1.3px;
        font-size: 14px;
      }

      #wsa-subtitle {
        color: #8c9cb7;
        font-size: 10px;
        margin-top: 4px;
      }

      .wsa-section {
        border-top: 1px solid #ffffff18;
        padding-top: 13px;
        margin-top: 13px;
      }

      .wsa-section h3 {
        font-size: 11px;
        letter-spacing: 1px;
        color: #9db6df;
        margin: 0 0 11px;
      }

      .wsa-grid {
        display: grid;
        grid-template-columns: 1fr 1fr;
        gap: 8px;
      }

      .wsa-field {
        display: flex;
        flex-direction: column;
        gap: 4px;
        min-width: 0;
      }

      .wsa-field.full {
        grid-column: 1 / -1;
      }

      .wsa-field label {
        color: #9ba9bf;
        font-size: 10px;
      }

      .wsa-field input,
      .wsa-field select,
      .wsa-field textarea {
        box-sizing: border-box;
        width: 100%;
        border: 1px solid #394862;
        background: #151f32;
        color: #f0f4ff;
        border-radius: 6px;
        padding: 9px;
        font: 12px Segoe UI, Arial, sans-serif;
      }

      .wsa-field textarea {
        min-height: 90px;
        resize: vertical;
        font-family: Consolas, monospace;
      }

      .wsa-actions {
        display: flex;
        flex-wrap: wrap;
        gap: 7px;
        margin-top: 10px;
      }

      .wsa-btn {
        border: 1px solid #526789;
        color: #edf3ff;
        background: #243653;
        cursor: pointer;
        border-radius: 6px;
        padding: 8px 10px;
        font-size: 11px;
        font-weight: 700;
      }

      .wsa-btn:hover {
        background: #344c70;
      }

      .wsa-btn.danger {
        background: #492632;
        border-color: #87505d;
      }

      .wsa-btn.primary {
        background: #225a51;
        border-color: #398d7b;
      }

      #wsa-message {
        white-space: pre-wrap;
        overflow-wrap: anywhere;
        color: #94ddb9;
        font-size: 11px;
        margin-top: 12px;
      }

      #wsa-message.error {
        color: #ff929b;
      }

      .wsa-record {
        display: flex;
        justify-content: space-between;
        align-items: center;
        gap: 8px;
        padding: 8px;
        background: #ffffff09;
        border: 1px solid #ffffff14;
        border-radius: 7px;
        margin-top: 6px;
      }

      .wsa-record-main {
        min-width: 0;
        overflow-wrap: anywhere;
        font-size: 11px;
      }

      .wsa-record-detail {
        color: #8fa0bb;
        font-size: 9px;
        margin-top: 3px;
      }

      .wsa-record-actions {
        display: flex;
        gap: 4px;
        flex-shrink: 0;
      }

      .wsa-record-actions button {
        cursor: pointer;
        color: white;
        background: #293954;
        border: 1px solid #526789;
        border-radius: 5px;
        padding: 5px 7px;
        font-size: 10px;
      }

      #wsa-access {
        color: #d4b779;
        font-size: 10px;
        line-height: 1.5;
        overflow-wrap: anywhere;
      }
    `;

    document.head.appendChild(style);

    host.innerHTML = `
      <button id="wsa-launch">WORLD ADMIN STUDIO</button>

      <section id="wsa-panel">
        <div id="wsa-header">
          <div>
            <div id="wsa-title">WORLDSTREAM ADMIN STUDIO</div>
            <div id="wsa-subtitle">DYNAMIC WORLD CONTROL</div>
          </div>
          <button class="wsa-btn" id="wsa-close">CLOSE</button>
        </div>

        <div id="wsa-access">
          Browser identity permissions are checked by Maincloud.
          CLI administrator access does not automatically authorize this browser.
        </div>

        <div class="wsa-section">
          <h3>01 · WORLD CHUNK EDITOR</h3>

          <div class="wsa-grid">
            <div class="wsa-field full">
              <label>Scene identifier</label>
              <input id="wsa-scene" placeholder="MainWorld">
            </div>

            <div class="wsa-field">
              <label>Chunk X</label>
              <input id="wsa-chunk-x" type="number" value="0">
            </div>

            <div class="wsa-field">
              <label>Chunk Y</label>
              <input id="wsa-chunk-y" type="number" value="0">
            </div>

            <div class="wsa-field">
              <label>Width</label>
              <input id="wsa-width" type="number" value="64" min="0.01">
            </div>

            <div class="wsa-field">
              <label>Depth</label>
              <input id="wsa-depth" type="number" value="64" min="0.01">
            </div>

            <div class="wsa-field full">
              <label>Asset path</label>
              <input id="wsa-asset" placeholder="assets/world/main.glb">
            </div>

            <div class="wsa-field full">
              <label>
                <input id="wsa-enabled" type="checkbox" checked>
                Chunk enabled
              </label>
            </div>
          </div>

          <div class="wsa-actions">
            <button class="wsa-btn primary" id="wsa-save-chunk">SAVE CHUNK</button>
            <button class="wsa-btn danger" id="wsa-remove-chunk">REMOVE CHUNK</button>
            <button class="wsa-btn" id="wsa-clear-chunk">CLEAR FORM</button>
          </div>

          <div id="wsa-chunk-list"></div>
        </div>

        <div class="wsa-section">
          <h3>02 · ENTITY AND NPC EDITOR</h3>

          <div class="wsa-grid">
            <div class="wsa-field full">
              <label>Entity ID</label>
              <input id="wsa-entity-id" placeholder="npc_guard_001">
            </div>

            <div class="wsa-field">
              <label>Scene</label>
              <input id="wsa-entity-scene" value="MainWorld">
            </div>

            <div class="wsa-field">
              <label>Kind</label>
              <input id="wsa-kind" value="npc">
            </div>

            <div class="wsa-field">
              <label>Archetype</label>
              <input id="wsa-archetype" value="guard">
            </div>

            <div class="wsa-field">
              <label>Chunk X</label>
              <input id="wsa-entity-cx" type="number" value="0">
            </div>

            <div class="wsa-field">
              <label>Chunk Y</label>
              <input id="wsa-entity-cy" type="number" value="0">
            </div>

            <div class="wsa-field">
              <label>Position X</label>
              <input id="wsa-x" type="number" value="0" step="0.1">
            </div>

            <div class="wsa-field">
              <label>Position Y</label>
              <input id="wsa-y" type="number" value="0" step="0.1">
            </div>

            <div class="wsa-field">
              <label>Position Z</label>
              <input id="wsa-z" type="number" value="0" step="0.1">
            </div>

            <div class="wsa-field">
              <label>Yaw</label>
              <input id="wsa-yaw" type="number" value="0" step="1">
            </div>

            <div class="wsa-field full">
              <label>Entity state JSON</label>
              <textarea id="wsa-state">{"active":true,"behavior":"idle"}</textarea>
            </div>
          </div>

          <div class="wsa-actions">
            <button class="wsa-btn primary" id="wsa-save-entity">UPSERT ENTITY</button>
            <button class="wsa-btn danger" id="wsa-delete-entity">DELETE ENTITY</button>
            <button class="wsa-btn" id="wsa-clear-entity">NEW ENTITY</button>
          </div>

          <div id="wsa-entity-list"></div>
        </div>

        <div class="wsa-section">
          <h3>03 · DYNAMIC WORLD EVENT PRESETS</h3>

          <div class="wsa-field full">
            <label>Event type</label>
            <select id="wsa-preset">
              <option value="arcane_storm">Arcane Storm</option>
              <option value="rift_portal">Rift Portal</option>
              <option value="loot_beacon">Loot Beacon</option>
              <option value="boss_encounter">Boss Encounter</option>
              <option value="invasion">World Invasion</option>
              <option value="custom">Custom Event</option>
            </select>
          </div>

          <div class="wsa-actions">
            <button class="wsa-btn" id="wsa-apply-preset">LOAD EVENT PRESET</button>
          </div>

          <div class="wsa-record-detail">
            Event presets are stored as world entity state JSON.
            SharpEngine runtime handlers are required to execute their gameplay effects.
          </div>
        </div>

        <div id="wsa-message">Waiting for WorldStream...</div>
      </section>
    `;

    document.body.appendChild(host);

    const $ = id => host.querySelector("#wsa-" + id);

    function message(text, isError) {
        const node = $("message");
        if (!node) return;

        node.textContent = text;
        node.className = isError ? "error" : "";
    }

    function bridge() {
        const api = window.WorldStreamBridge;
        if (!api) throw new Error("WorldStreamBridge is not loaded.");
        return api;
    }

    function num(id) {
        const result = Number($(id).value);
        if (!Number.isFinite(result)) throw new Error("Invalid number: " + id);
        return result;
    }

    function randomId(prefix) {
        const suffix = window.crypto && crypto.randomUUID
            ? crypto.randomUUID()
            : Date.now() + "_" + Math.random().toString(36).slice(2);

        return prefix + "_" + suffix;
    }

    async function submit(label, operation) {
        try {
            message(label + ": sending to Maincloud...", false);

            const result = await Promise.resolve(operation());

            message(
                label + " submitted. Waiting for live subscription confirmation.",
                false
            );

            renderAll();
            return result;
        } catch (error) {
            console.error("[WorldStream Admin]", error);
            message(
                label + " failed: " + String(error) +
                "\nCheck browser identity administrator permissions.",
                true
            );
        }
    }

    function chunkArgs() {
        const scene = $("scene").value.trim();
        const assetPath = $("asset").value.trim();

        if (!scene) throw new Error("Scene identifier is required.");
        if (!assetPath) throw new Error("Asset path is required.");
        if (num("width") <= 0 || num("depth") <= 0) {
            throw new Error("Width and depth must be greater than zero.");
        }

        return {
            scene,
            x: num("chunk-x"),
            y: num("chunk-y"),
            width: num("width"),
            depth: num("depth"),
            assetPath,
            enabled: $("enabled").checked
        };
    }

    function entityArgs() {
        let id = $("entity-id").value.trim();

        if (!id) {
            id = randomId("world_entity");
            $("entity-id").value = id;
        }

        const scene = $("entity-scene").value.trim();
        if (!scene) throw new Error("Entity scene is required.");

        const stateText = $("state").value;
        let parsed;

        try {
            parsed = JSON.parse(stateText);
        } catch (error) {
            throw new Error("Entity state must be valid JSON: " + error.message);
        }

        return {
            entityId: id,
            scene,
            chunkX: num("entity-cx"),
            chunkY: num("entity-cy"),
            kind: $("kind").value.trim(),
            archetype: $("archetype").value.trim(),
            x: num("x"),
            y: num("y"),
            z: num("z"),
            yaw: num("yaw"),
            stateJson: JSON.stringify(parsed)
        };
    }

    function addRecord(container, title, detail, onEdit, onDelete) {
        const row = document.createElement("div");
        row.className = "wsa-record";

        const main = document.createElement("div");
        main.className = "wsa-record-main";

        const name = document.createElement("div");
        name.textContent = title;

        const sub = document.createElement("div");
        sub.className = "wsa-record-detail";
        sub.textContent = detail;

        main.appendChild(name);
        main.appendChild(sub);

        const actions = document.createElement("div");
        actions.className = "wsa-record-actions";

        const edit = document.createElement("button");
        edit.textContent = "EDIT";
        edit.addEventListener("click", onEdit);

        const remove = document.createElement("button");
        remove.textContent = "X";
        remove.addEventListener("click", onDelete);

        actions.appendChild(edit);
        actions.appendChild(remove);

        row.appendChild(main);
        row.appendChild(actions);
        container.appendChild(row);
    }

    function renderChunks() {
        const target = $("chunk-list");
        target.replaceChildren();

        let rows = [];
        try { rows = bridge().getChunks(); } catch (_) {}

        rows.forEach(row => {
            addRecord(
                target,
                row.scene,
                "Position: " + row.x + ", " + row.y +
                    " · " + row.width + " × " + row.depth,
                () => {
                    $("scene").value = row.scene || "";
                    $("chunk-x").value = row.x ?? 0;
                    $("chunk-y").value = row.y ?? 0;
                    $("width").value = row.width ?? 64;
                    $("depth").value = row.depth ?? 64;
                    $("asset").value = row.assetPath ?? row.asset_path ?? "";
                    $("enabled").checked = !!row.enabled;
                },
                () => submit(
                    "Remove chunk",
                    () => bridge().removeChunk(row.scene)
                )
            );
        });
    }

    function renderEntities() {
        const target = $("entity-list");
        target.replaceChildren();

        let rows = [];
        try { rows = bridge().getEntities(); } catch (_) {}

        rows.forEach(row => {
            addRecord(
                target,
                row.kind + " · " + row.archetype,
                row.entityId + " · " + row.scene +
                    " · (" + row.x + ", " + row.y + ", " + row.z + ")",
                () => {
                    $("entity-id").value = row.entityId || row.entity_id || "";
                    $("entity-scene").value = row.scene || "";
                    $("kind").value = row.kind || "";
                    $("archetype").value = row.archetype || "";
                    $("entity-cx").value = row.chunkX ?? row.chunk_x ?? 0;
                    $("entity-cy").value = row.chunkY ?? row.chunk_y ?? 0;
                    $("x").value = row.x ?? 0;
                    $("y").value = row.y ?? 0;
                    $("z").value = row.z ?? 0;
                    $("yaw").value = row.yaw ?? 0;
                    $("state").value = row.stateJson || row.state_json || "{}";
                },
                () => submit(
                    "Delete entity",
                    () => bridge().deleteWorldEntity(row.entityId || row.entity_id)
                )
            );
        });
    }

    function renderAll() {
        renderChunks();
        renderEntities();

        const status = bridge().getStatus();
        const access = $("access");

        if (access) {
            access.textContent =
                "Connection: " + status.status +
                " · Browser identity: " + (status.identity || "not connected") +
                ". Server-side administrator permission is required for writes.";
        }
    }

    $("launch").addEventListener("click", () => {
        $("panel").style.display = "block";
        renderAll();
    });

    $("close").addEventListener("click", () => {
        $("panel").style.display = "none";
    });

    $("save-chunk").addEventListener("click", () => {
        try {
            const args = chunkArgs();
            submit("Save chunk", () => bridge().setChunk(args));
        } catch (error) {
            message(String(error), true);
        }
    });

    $("remove-chunk").addEventListener("click", () => {
        const scene = $("scene").value.trim();
        if (!scene) return message("Enter the scene to remove.", true);

        if (!window.confirm("Remove chunk " + scene + " from Maincloud?")) return;

        submit("Remove chunk", () => bridge().removeChunk(scene));
    });

    $("clear-chunk").addEventListener("click", () => {
        $("scene").value = "";
        $("chunk-x").value = 0;
        $("chunk-y").value = 0;
        $("width").value = 64;
        $("depth").value = 64;
        $("asset").value = "";
        $("enabled").checked = true;
    });

    $("save-entity").addEventListener("click", () => {
        try {
            const args = entityArgs();
            submit("Save entity", () => bridge().upsertWorldEntity(args));
        } catch (error) {
            message(String(error), true);
        }
    });

    $("delete-entity").addEventListener("click", () => {
        const id = $("entity-id").value.trim();
        if (!id) return message("Enter an entity ID.", true);

        if (!window.confirm("Delete entity " + id + "?")) return;

        submit("Delete entity", () => bridge().deleteWorldEntity(id));
    });

    $("clear-entity").addEventListener("click", () => {
        $("entity-id").value = "";
        $("kind").value = "npc";
        $("archetype").value = "guard";
        $("state").value = '{"active":true,"behavior":"idle"}';
    });

    $("apply-preset").addEventListener("click", () => {
        const preset = $("preset").value;

        const presets = {
            arcane_storm: {
                kind: "world_event",
                archetype: "arcane_storm",
                state: {
                    eventType: "arcane_storm",
                    active: true,
                    intensity: 0.8,
                    radius: 30,
                    durationSeconds: 90,
                    behavior: "storm"
                }
            },

            rift_portal: {
                kind: "world_event",
                archetype: "rift_portal",
                state: {
                    eventType: "rift_portal",
                    active: true,
                    destinationScene: "RiftDimension",
                    radius: 5,
                    behavior: "portal"
                }
            },

            loot_beacon: {
                kind: "world_event",
                archetype: "loot_beacon",
                state: {
                    eventType: "loot_beacon",
                    active: true,
                    rarity: "legendary",
                    respawnSeconds: 300,
                    behavior: "loot"
                }
            },

            boss_encounter: {
                kind: "boss",
                archetype: "rift_boss",
                state: {
                    eventType: "boss_encounter",
                    active: true,
                    health: 50000,
                    phase: 1,
                    phases: 3,
                    behavior: "boss_ai"
                }
            },

            invasion: {
                kind: "world_event",
                archetype: "invasion",
                state: {
                    eventType: "invasion",
                    active: true,
                    waveCount: 5,
                    difficulty: 3,
                    behavior: "invasion"
                }
            },

            custom: {
                kind: "world_event",
                archetype: "custom_event",
                state: {
                    eventType: "custom",
                    active: true,
                    behavior: "custom"
                }
            }
        };

        const selected = presets[preset];
        if (!selected) return;

        $("entity-id").value = randomId(preset);
        $("kind").value = selected.kind;
        $("archetype").value = selected.archetype;
        $("state").value = JSON.stringify(selected.state, null, 2);

        message("Preset loaded. Set the scene and position, then save the entity.", false);
    });

    if (window.WorldStreamBridge && typeof window.WorldStreamBridge.on === "function") {
        ["chunks", "entities", "status"].forEach(name => {
            window.WorldStreamBridge.on(name, renderAll);
        });
    }

    window.addEventListener("keydown", event => {
        if (event.altKey && event.code === "KeyA") {
            $("panel").style.display =
                $("panel").style.display === "block" ? "none" : "block";
            renderAll();
        }
    });

    console.log("[WorldStream Admin Studio] Installed. Alt+A opens the editor.");
})();