# RiftWorld C# 15 Code Studio — additive companion package

This package is a **local-only companion editor** for the existing RiftWorld Web Admin Studio and SpacetimeDB backend. It does not overwrite the existing Web Admin Studio, Game3D project, backend source, or database.

## What it includes

- A sidebar for the 12 existing administration areas: Overview, Players & Characters, World Rules, Abilities, Plots & Ownership, Gate & Admission, Town Economy, WorldStream, Dungeons, World3D Cloud, Activity & Audits, and Module Manager.
- Per-section C# source discovery based on filename keywords, plus a general list/search through backend C# files.
- Read and edit existing `.cs` files in the configured backend folder.
- Automatic timestamped backups outside the backend project before every source-file save.
- New C# draft files stored in this package's `drafts` folder, outside the backend build until deliberately moved.
- Local `dotnet build StdbModule.csproj -c Release` validation.
- An explicit Maincloud publish workflow restricted to `my-spacetime-app-xch90`, with a successful build required, WASM signature/size checks, and `--delete-data=never`.
- Strict Content Security Policy, loopback-only binding (`127.0.0.1`), a per-run request token, no browser `eval`, and no external CDN dependencies.

## Important integration boundary

The package is intentionally delivered as a **separate companion site on port 4175**. The current `RiftWorldWebAdminWebsite` source project (`App.tsx`, CSS, Vite config and generated bindings) was not supplied in this request, so this ZIP does not guess at its React navigation internals or overwrite that working website. The existing Admin Studio remains on port 4174. A true embedded Code Studio navigation item can be added once the current website source ZIP is supplied for a safe, additive merge.

The section-to-file association is a filename-based suggestion, not a claim that every file belongs exclusively to one system. The editor shows the full backend file search so you can open the correct source file.

## Install

1. Extract this ZIP to a stable folder, for example:
   `E:\mmorpggo\testbeta1\RiftWorldCSharp15CodeStudio`
2. Check `config\settings.json`. The default backend folder is:
   `E:\Ny mappe (65)\my-spacetime-app\spacetimedb`
3. Make sure `StdbModule.csproj` exists in that folder and Node.js 18+ is installed.
4. Run `Start-RiftWorldCSharp15CodeStudio.ps1` from PowerShell:

   ```powershell
   Set-ExecutionPolicy -Scope Process Bypass
   .\Start-RiftWorldCSharp15CodeStudio.ps1
   ```

5. Open `http://127.0.0.1:4175`.

The existing Web Admin Studio continues to run at `http://127.0.0.1:4174` in its own PowerShell window.

## Editing and build workflow

1. Select one of the 12 systems.
2. Choose a matching source file. The right panel opens its full C# content.
3. Edit and press **Save file** or `Ctrl+S`. Before saving an existing backend file, the service copies the original into:
   `%USERPROFILE%\AppData\Local\RiftWorldCodeStudio\Backups\<timestamp>\...`
4. Use **New C# draft** for new source that is not ready to enter the backend build. Drafts stay under this package's `drafts` folder.
5. When backend source edits are ready, use **Build backend**. This invokes the existing `StdbModule.csproj` with the installed SDK selected by your backend `global.json`.
6. Review the entire build output before publishing.

## Maincloud publishing safety

Publishing is an explicit, separate operation. The button becomes available only after a successful build in the current Code Studio session. The service checks the expected WASM location, WebAssembly magic bytes and a minimum size. It will only target the database configured in `settings.json` (`my-spacetime-app-xch90`) and uses:

```powershell
spacetime publish my-spacetime-app-xch90 --server maincloud --bin-path "<validated StdbModule.wasm>" --delete-data=never --no-config
```

The browser requires the exact confirmation `PUBLISH my-spacetime-app-xch90`. The SpacetimeDB CLI still performs its own confirmation. **Review the CLI migration plan carefully before accepting it.** The package does not add a database reset or data-deletion option.

## C# 15 unions

The editor reads and edits the actual backend source, so it can work with your existing C# 15 union declarations and the existing project polyfill. New drafts are deliberately generic comments rather than guessed union syntax. Copy the current conventions from the existing backend union/polyfill code when authoring new types. Do not replace the existing union polyfill or shared type definitions as part of a section-specific edit without reviewing all consumers.

## Limitations

- This is a local source editor and build/publish companion, not a browser-side C# compiler.
- It does not execute arbitrary C# snippets in the browser.
- Section file lists are keyword suggestions; use search to find files whose names do not match a section's keywords.
- It does not hot-reload or mutate running gameplay logic. Server code changes take effect only after a successful module publish.
- Live gameplay configuration should continue to use existing reducers rather than recompiling C# for every setting change.
- The standalone editor uses a focused code textarea with line numbers and indentation support. It is intentionally dependency-free and does not bundle a third-party syntax-highlighting editor.
