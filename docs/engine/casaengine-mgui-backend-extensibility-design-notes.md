# CasaEngine extensible MonoGame backend: design notes

> **Status:** Design only
> **Verified against:** `6ca39ee7d`
> **Verification:** code
> **Summary:** Validation and acceptance items of the extensible UI backend that no code supports: an editor vector overlay sample on the viewport focus overlay, and vector overlays without `IUIDrawContext`.
> **Code:** none (not built); current layering in [casaengine-mgui-backend-extensibility.md](casaengine-mgui-backend-extensibility.md)

The `IEditorVectorCanvas` / `IVectorCanvasSession` contract these items relied on was removed, and no "focus overlay" type exists in `CasaEngine`, `CasaEngine.Editor` or `CasaEngine.EditorServices`. The text below is kept as written.

## Manual validation

- Editor vector overlay sample: validates the dedicated vector canvas path through the viewport focus overlay pilot.

## Acceptance checkpoints

- Editor vector overlays can be added without abusing `IUIDrawContext`.
