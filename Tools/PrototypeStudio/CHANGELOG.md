# Prototype Studio changelog

## Unreleased

- Added the Marking Editor: category/species filtering, layered species preview, rotation,
  character YAML reference import, marking YAML/authoring, full marking cloning, and a transparent
  pixel editor.
- Added the Character Preview tab for clothing, backpacks, guns and item in-hand sprites.
- Added a Markings category to the main library with clone and "Open in Marking Editor" actions.
- Added a **Managed only** filter to the main prototype and marking library.
- Added the **Paperwork Editor**: paper template discovery and grouping, live rendered preview,
  `Paper.content` editing with block-scalar preservation, and managed `_PS` paper cloning.
- Unmanaged markings are read-only unless Advanced user mode is enabled; cloned markings are marked
  as managed.
- Added managed-only **Delete** actions for prototypes and markings. Deletion is confirmed, backed up,
  removes only the managed YAML block, and cleans up files whose only content was that block.


- UI polish: themed dark shell, brand header, category counts, selected-item cards,
  rounded panels, tab styling, crisp pixel previews, wrapped action buttons, and a headless
  Skia render test.
- Weapon components now take priority over Clothing when categorising entities, so belt-worn
  guns and melee weapons are no longer listed as clothes.
- Generated variants are restricted to `_PS` prototype/texture folders and marked with
  `prototype-studio: managed` / `prototype-studio-source` comments.
- Unmanaged prototypes are read-only unless **Advanced user mode** is enabled in Settings.
- Added a copy-donor-RSI-by-default variant setting.
- Clothes now requires a real apparel slot; belt/back storage items are classified as Items.

## 0.1.0

- Initial standalone Avalonia application.
- Entity prototype index with clothing, gun, melee, projectile, item and other filters.
- Inheritance resolution and effective component inspection.
- Clothing/weapon/item sprite resolution, RSI state previews, and external editor launching.
- Safe YAML editing for top-level fields and curated component fields, including `Clothing.slots`.
- Settings tab for external editor command and backups.
- YAML linter button rebuilds Content.YAMLLinter before running, avoiding stale-assembly failures.
- Full YAML editor tab.
- Variant creation with optional donor RSI copying.
- Headless test suite.
