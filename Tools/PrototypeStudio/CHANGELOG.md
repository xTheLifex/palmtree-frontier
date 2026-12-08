# Prototype Studio changelog

## Unreleased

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
