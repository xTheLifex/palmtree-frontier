# Prototype Studio

A standalone C#/Avalonia editor for Space Station 14 entity prototypes, with a clothing-first
resprite workflow. It lives beside the game code in `Tools/PrototypeStudio/` and is deliberately
not referenced by `SpaceStation14.sln`, `Content.*`, or `RobustToolbox`.

## What it does today

- Finds an SS14 checkout from the current directory (or a path you paste).
- Indexes every entity prototype under `Resources/Prototypes` and resolves inheritance.
- Filters **Clothes**, **Guns**, **Melee**, **Projectiles**, **Items** and **Other** entities, with a
  **Managed only** toggle that applies to prototypes and markings.
- Includes a **Marking Editor** for searching, categorising, previewing and authoring marking prototypes.
- Includes a **Paperwork Editor** for browsing paper templates, editing their markup and previewing
  the rendered page.
- Includes a **Character Preview** tab for clothing, backpacks, guns and other items with equipped or in-hand sprites.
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

- The marking pixel editor is intentionally basic: it edits one frame at a time and does not edit
  RSI metadata, layering, alt sprites or marking properties.
- The paperwork preview is a visual approximation of the in-game paper window. It renders the
  whitelisted paper markup and paper textures, but form/signature/check controls are shown as
  placeholders and localized content keys are not resolved.
- The marking preview does not yet apply sex-specific base sprites, leg-style alt sprites, or
  layer offsets/scales; the default plantigrade body is used.
- Outside the marking pixel editor, the workflow is to open PNGs in
  Pinta/Paint.NET/Aseprite/LibreSprite/GIMP.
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
- **Delete** is available for managed prototypes and markings. It creates a backup first, removes only
  the managed YAML block, and deletes the file when that block was the file's only content. Textures
  and RSIs are left untouched. Unmanaged content cannot be deleted, even in Advanced user mode.
- No changes to the game solution, engine submodule, server projects, or main CI.

## Settings

The **Settings** tab can override the image editor command, toggle backups, change the backup
directory, enable **Advanced user mode**, and choose whether variants copy their donor RSI by default.

### Editing permissions

By default, Prototype Studio only edits prototypes it owns:

- **Managed** prototypes, markings and papers — those with the `prototype-studio: managed` marker —
  are editable normally.
- **Unmanaged** prototypes, markings and papers are read-only. You can inspect them, open their
  assets, and clone/duplicate them into managed `_PS` content, but YAML and identity editing is locked.
- Enabling **Advanced user mode** allows editing unmanaged content too.

This keeps accidental edits away from upstream and manually maintained content while leaving the
main artist workflow — duplicate a donor, repaint it, keep the managed copy — open.

## Marking Editor

Markings are also listed in the main window under **Markings** in the library. From there you can
clone a marking into a managed `_PS` variant or open it in the full Marking Editor.

Open the full editor from **Marking editor** in the top bar. It has:

- category and search filters, hidden-marking toggle, and species compatibility filtering
- a layered character preview with S/N/E/W rotation
- a species selector, skin colour and marking colour controls
- sprite/layer inspection for every marking sprite
- **Import character .yml** reference support: species, skin, hair and non-genital/non-underwear
  markings are used; loadouts and genitals are ignored
- a **YAML / Author** tab for editing the selected marking file and creating new markings under
  `_PS`
- **Clone selected** which copies every marking property into a managed `_PS` variant
- **Delete** for managed markings, with confirmation, backup and safe block removal
- read-only protection for unmanaged markings; managed clones remain editable without Advanced mode
- a basic **pixel editor** for one frame at a time, with transparency, right-click erasing, undo and
  PNG save-back into the RSI sheet

The main **Character Preview** tab uses the same compositor for clothes, backpacks, gun in-hands and
other item sprites. Marking properties (body part, layering overrides) determine where each sprite
draws; the pixel editor only changes the pixels.

## Paperwork Editor

Open it from **Paperwork editor** in the top bar. The editor scans every prototype with a `Paper`
component and groups the results by source (NFSD forms, Station Representative forms, STC forms, DoC
forms, Medical forms, Shipyard manuals, Mail, miscellaneous paperwork and paper items).

It has:

- **Templates only** (on by default) and **Managed only** filters, plus search over ID, name, group
  and content
- a live preview of the paper page using the paper's `PaperVisuals` background, header, footer,
  content-line texture, margins, colours and stamp
- the same whitelisted markup the in-game paper window uses: `[bold]`, `[italic]`, `[head=1..3]`,
  `[color]`, `[mono]`, `[bullet]`, `[form]`, `[signature]` and `[check]`
- direct editing of the `Paper.content` field with block-scalar preservation
- **Save content** for managed papers, or for unmanaged papers when **Advanced user mode** is enabled
- **Clone as managed paper** to create a `_PS/Paperwork/Generated` copy that inherits the selected
  template's visuals and overrides its content

The preview follows the same font sizing and tag whitelist as `PaperWindow`/`PaperWrittenText`; the
standalone `ss14-paper-sim` reference was used for the markup rules. It is still a preview, not a
full UI replica: form, signature and check controls are rendered as fill-in placeholders.

## Generated content ownership

Prototype Studio is intentionally conservative about where new content lives:

- Generated prototypes, markings and paper are written **only** under
  `Resources/Prototypes/_PS/...`.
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
