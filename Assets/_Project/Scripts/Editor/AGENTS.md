# Project instructions: TempoBlade: editor-validation

Inherit root AGENTS.md project rules. Routing owner: editor-validation. Relevant tests: . These paths are repository-relative; resolve them from the repository root.

## Critical rules

- `unity-editor-safe-setup` (`Assets/_Project/Scripts/Editor/**`, error): Use repeatable duplicate-safe Undo-supported setup tools; do not silently save scenes or change project packages/settings.
