# ADR-0193: Editor mouse and camera preferences, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan dated 2026-11-14)
- **Source**: `docs/tasks/archive/editor-mouse-preferences-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/editor-mouse-preferences-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-04.md`

## Context

The plan adds a dockable "Editor Preferences" panel that sets the mouse and camera of the 3D and 2D viewports, with one JSON file per user. It was requested, approved and finished on 2026-11-14; all tasks T0.1 to T3.2 are done. The summary does not state the merge (the triage report notes: not merged, not pushed). Other decisions of the plan are recorded in ADR-0091. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **P6**: Model and serializer in `CasaEngine.Editor/Runtime/`, panel in `CasaEngine.Editor/Controls/`; nothing in `CasaEngine` except `InvertY`.
- **E2**: T0.2, APIs introduced (exact names): `EditorPreferences`, `Camera3dPreferences`, `Camera2dPreferences`, `EditorPreferenceBounds`, `EditorPreferencesSerializer` (`Read(string json, Action<string> warn)`, `Write(EditorPreferences)`), `EditorPreferencesStore` (injectable path and clock, `Load`, `Update`, `FlushIfDue`, `Flush`, event `Changed`, `ChangedSubscriberCount`, `WriteCount`); 14 tests in `CasaEngine.Tests/Editor/EditorPreferencesTests.cs`.
- **E3**: T1.1: `EditorViewportCameraController.ApplyPreferences` and `FlySpeed`, `HostedEditorGameAdapter.Preferences`, cached delegate for `Changed`; addition not planned by the plan: in automation mode, temporary file `%TEMP%/CasaEngine/editor.preferences.automation.json` so as not to touch the user's file; `Flush` in `OnExiting`.

## Consequences

- Preferences model and serializer belong to `CasaEngine.Editor`; `CasaEngine` receives only `InvertY`.
- In automation mode the preferences go to a temporary file, not to the user's file.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/editor-mouse-preferences-tasks.md`.
