# ADR-0153: A camera keeps its depth range when it joins a world

- **Status**: Accepted
- **Date**: 2026-11-22
- **Source**: `ai-agent/tasks/camera-depth-range-tasks.md`, decisions D1 to D6, answer of the author on 2026-11-22

## Context

A survey on 2026-11-22 found:

- The file of a camera holds its near and far planes: `viewport.min_depth` and `viewport.max_depth`, read by `CameraComponent.Load` and written by the editor serializer.
- The editor shows both as editable fields, `NearPlane` and `FarPlane`.
- `CameraComponent.InitializeWithWorld` replaced both with 1 and 1000 every time a camera joined a world. A value typed in the editor was saved, read back, then lost.
- So a scene whose camera stands more than 1000 units away from what it looks at could not be described by data.
- In the data of the repository, 16 cameras held 1 and 1000 and 2 held 0 and 0. None held another value.
- A camera created by code, without `Load`, holds 0 and 0 until it joins a world.
- The editor cameras knew about the reset: `EditorCameraFactory` applies their infinite far plane after the initialization (ADR-0121).

## Decision

- **A camera keeps the depth range it carries when it joins a world**, when the range is valid: the near plane above 0 and the far plane above the near plane. An infinite far plane is valid. `CameraComponent.IsValidDepthRange` holds the rule.
- **Otherwise the camera gets the default**, 1 and 1000 (`CameraComponent.DefaultNearPlane`, `DefaultFarPlane`).
- **A range that is not valid is reported once**, by a warning that names the camera and its entity, when the camera joins the world. A camera that carries no range, 0 and 0, is not reported: it is the normal state of a camera created by code.
- **No change of format.** The keys that existed are the ones that are kept.
- **The width and height of the viewport still come from the screen** when the camera joins a world; the values of the file are not used.
- **An infinite far plane written in data is out of scope**: the JSON files do not write it, and only the editor uses it, by code.

## Consequences

- The near and far planes typed in the editor, or written by a tool, now have an effect.
- The data of the repository renders as before: every camera in it holds 1 and 1000, or nothing.
- A project outside the repository that wrote other valid values, which had no effect until now, renders with those values from now on.
- A depth range set by code after a camera joined a world now survives the next time the camera joins one. Before, it was reset each time.
- The choice of the planes is now the responsibility of the author of the data. A large ratio between the far and the near plane lowers the precision of the depth buffer far from the camera; the engine does not check it, and it has not been measured.
- A reversed or logarithmic depth buffer is not part of this decision.
