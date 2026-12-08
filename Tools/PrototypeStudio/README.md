# Prototype Studio

A standalone C#/Avalonia editor for Space Station 14 entity prototypes, with a clothing-first
resprite workflow. It lives beside the game code in `Tools/PrototypeStudio/` and is deliberately
not referenced by `SpaceStation14.sln`, `Content.*`, or `RobustToolbox`.

## What it does today

- Finds an SS14 checkout from the current directory (or a path you paste).
- Indexes every entity prototype under `Resources/Prototypes` and resolves inheritance.
- Filters **Clothes**, **Guns**, **Melee**, **Projectiles**, **Items** and **Other** entities.
  Clothes means real apparel slots (head/eyes/ears/mask/outer/inner/neck/gloves/shoes); belt/back
  storage items such as grenades, pouches and backpacks stay under **Items**.
- Shows effective components, parent chains, sprite references and RSI metadata.
- Lists explicit and derived clothing states (`equipped-HELMET`, `equipped-OUTERCLOTHING`, ...)
  and weapon/item in-hand states.
- Previews the first frame of every referenced RSI state.
- Opens selected PNGs, all referenced PNGs, the RSI folder, or `meta.json` in an external editor.
- Edits `name`, `description`, `suffix` and a curated set of component fields (including
  comma-separated `Clothing.slots`) without reformatting the rest of the YAML.
- Has a full YAML tab for arbitrary entity edits.
- Creates variants of any selected prototype by generating a child prototype that inherits from it.
  A variant can copy the donor RSI to a new `_PS` path and point its visual components at the copy.
  This works for clothing, hitscan guns, projectile guns, melee weapons, projectiles and items.

## What it deliberately does not do yet

- No in-app pixel painting. The workflow is to open PNGs in Pinta/Paint.NET/Aseprite/LibreSprite/GIMP.
- `clothingVisuals`, sprite layers, damage mappings and other nested structures are edited in the
  YAML tab rather than dedicated widgets.
- Texture copying refuses prototypes that use more than one RSI or explicit per-layer RSI paths;
  copy those manually.
- No loadout/starting-gear wiring, map editing, or automatic git commits.
- No deep schema reflection yet. The quick-field catalogue is intentionally small and explicit.

## Requirements

- .NET 9 SDK.
- Linux or Windows. Avalonia handles both; the external editor list is platform-aware.

## Build and run

```bash
cd Tools/PrototypeStudio
dotnet build PrototypeStudio.sln
dotnet run --project src/PrototypeStudio.App
```

The first launch auto-detects the repository by walking up from the current directory and opens the
**Clothes** filter. If that fails, paste the repository root into the Workspace box and press **Load**.

## Tests

All tests are headless. They do not open a window.

```bash
cd Tools/PrototypeStudio
dotnet test src/PrototypeStudio.Tests/PrototypeStudio.Tests.csproj
```

The suite includes a real-repository scan (about 19,500 entity prototypes), representative
clothing/gun/melee asset resolution, YAML patch round-trips, variant generation, an Avalonia
headless window smoke test, and a headless Skia render of the Overview and Assets tabs.

The **Validation** tab does not run the existing `bin/Content.YAMLLinter` blindly. It first runs
`dotnet build Content.YAMLLinter/Content.YAMLLinter.csproj -c Debug`, which refreshes the copied
Content.Server/Content.Client assemblies, then runs the linter. This avoids false failures caused
by an old linter output directory (for example the removed ShellMap system).

## External image editor

Detection order:

- Windows: **Paint.NET**, Aseprite, LibreSprite, GIMP, then the system handler.
- Linux: **Pinta**, Aseprite, LibreSprite, GIMP, then `xdg-open`.

The top bar shows the detected editor. You can override it in the app's **Settings** tab or in the
settings file outside the repository:

- Linux: `~/.config/PrototypeStudio/settings.json`
- Windows: `%APPDATA%\PrototypeStudio\settings.json`

You can force a command with an `ExternalEditorCommand` value, using `{file}` as the placeholder:

```json
{
  "LastWorkspace": "/path/to/palmtree-frontier",
  "ExternalEditorCommand": "krita {file}",
  "BackupsEnabled": true
}
```

## Safe-save behaviour

- Writes are limited to `Resources/Prototypes/**` and `Resources/Textures/**`.
- Every existing file is backed up outside the repository by default.
  Linux: `~/.local/share/PrototypeStudio/backups/...`
- Saves are atomic (temporary file then rename).
- A save is refused if the file changed on disk since it was opened.
- YAML edits are targeted text patches: comments, ordering, quoting style, BOM and line endings are
  preserved. Untouched load/save is byte-identical.
- No changes to the game solution, engine submodule, server projects, or main CI.

## Settings

The **Settings** tab can override the image editor command, toggle backups, change the backup
directory, enable **Advanced user mode**, and choose whether variants copy their donor RSI by default.

### Editing permissions

By default, Prototype Studio only edits prototypes it owns:

- **Managed** prototypes — those with the `prototype-studio: managed` marker — are editable normally.
- **Unmanaged** prototypes are read-only. You can inspect them, open their assets, and duplicate them
  into a managed `_PS` variant, but identity fields, quick fields and YAML saving are locked.
- Enabling **Advanced user mode** allows editing unmanaged prototypes too.

This keeps accidental edits away from upstream and manually maintained content while leaving the
main artist workflow — duplicate a donor, repaint it, keep the managed copy — open.

## Generated content ownership

Prototype Studio is intentionally conservative about where new content lives:

- Generated prototypes are written **only** under `Resources/Prototypes/_PS/...`.
- Copied RSIs are written **only** under `Resources/Textures/_PS/...`.
- The tool refuses any other destination instead of accidentally adding fork content to upstream folders.
- Every generated block starts with markers:

```yaml
# prototype-studio: managed
# prototype-studio-source: ClothingOuterCoatSoviet
# Generated by Prototype Studio. Keep these markers so the tool can recognize this prototype.
```

The scanner reads those markers and shows a green **managed** badge in the list and detail header.
Prototypes without the marker are treated as manually maintained and are left alone; you can still
edit them, but the tool does not claim ownership of them.

## Creating a clothing variant

1. Pick **Clothes** and select a donor or base prototype (for example `ClothingOuterCoatSoviet`).
2. In **Overview**, fill the new ID, name, description and destination file.
3. Check **Copy donor RSI**, choose a new RSI path under `_PS/...`, and press **Create variant**.
4. Open **Assets / Resprite**, press **Open all referenced images**, and repaint them.
5. Use **Quick component fields** or the **YAML** tab for slots, layers and special components.
6. Run the **Validation** tab's YAML linter before committing. It rebuilds
   `Content.YAMLLinter` first, so stale copied server assemblies cannot produce false errors.

The generated prototype is a child of the donor, so it inherits everything except the fields you
override. This keeps diffs small and makes upstream merges less painful. It is written under `_PS`
and marked as managed by Prototype Studio.

## Packaging

```bash
./packaging/package-linux.sh
```

```powershell
.\packaging\package-windows.ps1
```

Both produce framework-dependent archives under `artifacts/`. The .NET 9 runtime must be installed
on the target machine. Build outputs are ignored by Git.
