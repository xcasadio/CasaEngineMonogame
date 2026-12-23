# Architecture: design notes

> **Status:** Design only
> **Verified against:** `531d3c42`
> **Verification:** code
> **Summary:** V1 decisions of the UI screen editor architecture that were deferred and are not built, moved out of architecture.md.
> **Code:** none (not built)

Parent document: [architecture.md](architecture.md). Decisions: [ADR-0016](../../decisions/0016-ui-screen-editor-v1.md).

## Deferred decisions

- general incremental preview updates (only a small set of properties is patched in place, see architecture.md §4.2; everything else rebuilds the preview)
- full support for bindings, styles and advanced resources
- advanced visual editing with full drag and drop and smart resize
- reusable components and advanced template authoring
