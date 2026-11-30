// SHARPENGINE WORLSTREAM IN-GAME HUD
// Additive UI: does not modify player.js, riftworld.js or WorldStreamBridge.

(function () {
    "use strict";

    if (window.__worldStreamHudInstalled) return;
    window.__worldStreamHudInstalled = true;

    const bridge = window.WorldStreamBridge;

    const css = `
      #wsu-root {
        position: fixed;
        inset: 0;
        z-index: 2147483000;
        pointer-events: none;
        font-family: Inter, Segoe UI, Arial, sans-serif;
        color: #e8edf7;
      }
      #wsu-panel {
        pointer-events: auto;
        position: absolute;
        top: 18px;
        right: 18px;
        width: 330px;
        max-width: calc(100vw - 36px);
        max-height: calc(100vh - 36px);
        overflow-y: auto;
        background: rgba(12, 17, 29, .96);
        border: 1px solid rgba(130, 160, 210, .27);
        border-radius: 13px;
        box-shadow: 0 12px 40px rgba(0,0,0,.5);
        backdrop-filter: blur(14px);
      }
      #wsu-header {
        display: flex;
        align-items: center;
        justify-content: space-between;
        padding: 14px 15px;
        border-bottom: 1px solid rgba(255,255,255,.09);
      }
      #wsu-title {
        font-size: 13px;
        font-weight: 800;
        letter-spacing: 1.5px;
      }
      #wsu-subtitle {
        color: #8f9bb0;
        font-size: 10px;
        margin-top: 4px;
      }
      .wsu-header-right {
        display: flex;
        align-items: center;
        gap: 9px;
      }
      #wsu-status {
        font-size: 10px;
        font-weight: 800;
        letter-spacing: .8px;
        color: #e7bd66;
      }
      #wsu-dot {
        display: inline-block;
        width: 7px;
        height: 7px;
        margin-right: 5px;
        border-radius: 50%;
        background: #d5a64f;
      }
      #wsu-dot.good { background: #45d994; }
      #wsu-dot.bad { background: #f16b72; }
      .wsu-button {
        border: 1px solid rgba(255,255,255,.13);
        background: rgba(255,255,255,.07);
        color: #e8edf7;
        border-radius: 6px;
        padding: 6px 9px;
        font-size: 11px;
        cursor: pointer;
      }
      .wsu-button:hover { background: rgba(255,255,255,.15); }
      #wsu-body { padding: 13px; }
      #wsu-database {
        color: #8b9bb5;
        font-size: 10px;
        margin-bottom: 12px;
        overflow-wrap: anywhere;
      }
      #wsu-counts {
        display: grid;
        grid-template-columns: repeat(3, 1fr);
        gap: 7px;
        margin-bottom: 15px;
      }
      .wsu-count {
        background: rgba(255,255,255,.045);
        border: 1px solid rgba(255,255,255,.07);
        border-radius: 8px;
        padding: 10px 8px;
      }
      .wsu-count strong {
        display: block;
        font-size: 23px;
        color: #f4f7ff;
      }
      .wsu-count span {
        font-size: 9px;
        color: #93a1b7;
        letter-spacing: .7px;
        text-transform: uppercase;
      }
      .wsu-section { margin-top: 14px; }
      .wsu-section-title {
        display: flex;
        align-items: center;
        justify-content: space-between;
        color: #9eacc2;
        font-size: 10px;
        font-weight: 800;
        letter-spacing: 1px;
        margin-bottom: 7px;
      }
      .wsu-list { display: grid; gap: 5px; }
      .wsu-item {
        padding: 8px 9px;
        border: 1px solid rgba(255,255,255,.07);
        background: rgba(255,255,255,.035);
        border-radius: 7px;
        overflow-wrap: anywhere;
      }
      .wsu-item-title {
        font-size: 11px;
        font-weight: 700;
        color: #e7edf8;
      }
      .wsu-item-detail {
        margin-top: 4px;
        color: #8796ad;
        font-size: 9px;
        line-height: 1.4;
      }
      .wsu-empty {
        padding: 10px;
        color: #75839a;
        font-size: 10px;
        border: 1px dashed rgba(255,255,255,.12);
        border-radius: 7px;
      }
      #wsu-error {
        color: #f18d8d;
        font-size: 10px;
        overflow-wrap: anywhere;
        margin-top: 9px;
      }
      #wsu-footer {
        display: flex;
        gap: 7px;
        padding-top: 12px;
        margin-top: 12px;
        border-top: 1px solid rgba(255,255,255,.09);
      }
      #wsu-launcher {
        pointer-events: auto;
        position: absolute;
        top: 18px;
        right: 18px;
        padding: 11px 14px;
        color: #eaf2ff;
        background: rgba(12,17,29,.96);
        border: 1px solid rgba(130,160,210,.35);
        border-radius: 9px;
        font-weight: 800;
        font-size: 11px;
        letter-spacing: 1px;
        cursor: pointer;
        display: none;
      }
      @media(max-width: 500px) {
        #wsu-panel {
          top: 8px;
          right: 8px;
          max-width: calc(100vw - 16px);
          width: 310px;
        }
        #wsu-launcher { top: 8px; right: 8px; }
      }
    `;

    const style = document.createElement("style");
    style.id = "wsu-style";
    style.textContent = css;
    document.head.appendChild(style);

    const root = document.createElement("div");
    root.id = "wsu-root";

    root.innerHTML = `
      <button id="wsu-launcher">WORLD STREAM</button>

      <section id="wsu-panel">
        <header id="wsu-header">
          <div>
            <div id="wsu-title">WORLD STREAM</div>
            <div id="wsu-subtitle">SHARPENGINE WORLD SYSTEM</div>
          </div>
          <div class="wsu-header-right">
            <span id="wsu-status"><i id="wsu-dot"></i>CONNECTING</span>
            <button class="wsu-button" id="wsu-close" title="Minimize">—</button>
          </div>
        </header>

        <div id="wsu-body">
          <div id="wsu-database">
            Maincloud · my-spacetime-app-xch90
          </div>

          <div id="wsu-counts">
            <div class="wsu-count">
              <strong id="wsu-chunk-count">0</strong>
              <span>Chunks</span>
            </div>
            <div class="wsu-count">
              <strong id="wsu-player-count">0</strong>
              <span>Players</span>
            </div>
            <div class="wsu-count">
              <strong id="wsu-entity-count">0</strong>
              <span>Entities</span>
            </div>
          </div>

          <div class="wsu-section">
            <div class="wsu-section-title">WORLD CHUNKS</div>
            <div class="wsu-list" id="wsu-chunks"></div>
          </div>

          <div class="wsu-section">
            <div class="wsu-section-title">ONLINE PLAYERS</div>
            <div class="wsu-list" id="wsu-players"></div>
          </div>

          <div class="wsu-section">
            <div class="wsu-section-title">WORLD ENTITIES</div>
            <div class="wsu-list" id="wsu-entities"></div>
          </div>

          <div id="wsu-error"></div>

          <div id="wsu-footer">
            <button class="wsu-button" id="wsu-refresh">Refresh display</button>
            <button class="wsu-button" id="wsu-connect">Connect</button>
          </div>
        </div>
      </section>
    `;

    document.body.appendChild(root);

    const $ = id => document.getElementById("wsu-" + id);
    function setDotClass(className) {
        const dot = root.querySelector("#wsu-dot");
        if (dot) {
            dot.className = className;
        }
    }

    let isOpen = true;

    $("close").addEventListener("click", () => {
        isOpen = false;
        $("panel").style.display = "none";
        $("launcher").style.display = "block";
    });

    $("launcher").addEventListener("click", () => {
        isOpen = true;
        $("panel").style.display = "block";
        $("launcher").style.display = "none";
        render();
    });

    $("refresh").addEventListener("click", render);

    $("connect").addEventListener("click", () => {
        try {
            if (bridge && typeof bridge.connect === "function") {
                bridge.connect();
                render();
            }
        } catch (error) {
            $("error").textContent = String(error);
        }
    });

    function value(row, names, fallback) {
        for (const name of names) {
            if (row && row[name] !== undefined && row[name] !== null) {
                return row[name];
            }
        }
        return fallback || "";
    }

    function makeItem(title, detail) {
        const item = document.createElement("div");
        item.className = "wsu-item";

        const heading = document.createElement("div");
        heading.className = "wsu-item-title";
        heading.textContent = String(title || "Unnamed");

        const description = document.createElement("div");
        description.className = "wsu-item-detail";
        description.textContent = String(detail || "");

        item.appendChild(heading);
        item.appendChild(description);
        return item;
    }

    function renderList(element, rows, kind) {
        element.replaceChildren();

        if (!Array.isArray(rows) || rows.length === 0) {
            const empty = document.createElement("div");
            empty.className = "wsu-empty";
            empty.textContent = "Waiting for live records...";
            element.appendChild(empty);
            return;
        }

        rows.slice(0, 5).forEach(row => {
            let title = "";
            let detail = "";

            if (kind === "chunks") {
                title = value(row, ["scene"], "Unnamed scene");
                detail =
                    "Position: " +
                    value(row, ["x"], 0) + ", " +
                    value(row, ["y"], 0) +
                    " · Asset: " +
                    value(row, ["assetPath", "asset_path"], "Not specified");
            }

            if (kind === "players") {
                title = value(row, ["displayName", "display_name"], "Player");
                detail =
                    "Scene: " + value(row, ["scene"], "-") +
                    " · Chunk: " +
                    value(row, ["chunkX", "chunk_x"], 0) + ", " +
                    value(row, ["chunkY", "chunk_y"], 0);
            }

            if (kind === "entities") {
                title =
                    value(row, ["kind"], "Entity") +
                    " · " +
                    value(row, ["archetype"], "Unknown archetype");

                detail =
                    "Scene: " + value(row, ["scene"], "-") +
                    " · ID: " + value(row, ["entityId", "entity_id"], "-");
            }

            element.appendChild(makeItem(title, detail));
        });

        if (rows.length > 5) {
            const more = document.createElement("div");
            more.className = "wsu-item-detail";
            more.textContent = "+" + (rows.length - 5) + " more records";
            element.appendChild(more);
        }
    }

    function render() {
        if (!bridge) {
            $("status").textContent = "BRIDGE MISSING";
            setDotClass("");
            $("error").textContent = "WorldStreamBridge was not loaded.";
            return;
        }

        let status = {};
        let chunks = [];
        let players = [];
        let entities = [];

        try {
            status = bridge.getStatus();
            chunks = bridge.getChunks();
            players = bridge.getPlayers();
            entities = bridge.getEntities();
        } catch (error) {
            $("error").textContent = String(error);
            return;
        }

        const currentStatus = status.status || "offline";
        const connected = currentStatus === "subscribed";
        const failed = currentStatus.includes("error") ||
                       currentStatus === "disconnected";

        $("status").textContent =
            connected ? "LIVE" : currentStatus.toUpperCase();

        setDotClass(connected ? "good" : (failed ? "bad" : ""));

        $("chunk-count").textContent = chunks.length;
        $("player-count").textContent = players.length;
        $("entity-count").textContent = entities.length;

        renderList($("chunks"), chunks, "chunks");
        renderList($("players"), players, "players");
        renderList($("entities"), entities, "entities");

        $("error").textContent = status.error || "";
    }

    if (bridge && typeof bridge.on === "function") {
        ["status", "ready", "chunks", "players", "entities"].forEach(name => {
            bridge.on(name, render);
        });
    }

    window.addEventListener("keydown", event => {
        if (event.altKey && event.code === "KeyW") {
            isOpen = !isOpen;
            $("panel").style.display = isOpen ? "block" : "none";
            $("launcher").style.display = isOpen ? "none" : "block";
            render();
        }
    });

    render();

    console.log(
        "[WorldStream HUD] Installed. Press Alt+W to toggle the interface."
    );
})();