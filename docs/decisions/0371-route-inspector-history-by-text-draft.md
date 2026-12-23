# ADR-0371: Route inspector history shortcuts by text draft

- **Status**: Proposed
- **Date**: 2026-12-19
- **Source**: [Inspector undo plan](../tasks/inspector-undo-tasks.md), task T2; [MGUI ADR-0047](../../MGUI/Docs/decisions/0047-inspector-property-text-drafts.md)

## Context

The editor chooses the active history from its active dock panel. Its keyboard shortcuts run before the desktop updates. Previously the editor skipped all shortcuts while the desktop captured keyboard input, including when a property field still had focus after applying its value.

## Decision

Keep the existing keyboard capture rules, except for the editor's Ctrl+Z, Ctrl+Y and Ctrl+Shift+Z shortcuts. These shortcuts also reach the active document when `MGDesktop.IsFocusedInspectorPropertyFieldIdle` is true and there is no active context menu or modal overlay. A property draft, inspector search and other editable text boxes retain their keyboard capture.

MGUI owns local text history and clears it at validation. The editor still owns document history and dispatches on the press edge. The desktop can receive the same frame's input, but an idle field has no local history to undo or redo.

## Consequences

Applying a value does not require clicking away to undo the document change. Play, clipboard and save shortcuts keep their previous capture rules. The Edit menu and remote edit commands still act on the document history.
