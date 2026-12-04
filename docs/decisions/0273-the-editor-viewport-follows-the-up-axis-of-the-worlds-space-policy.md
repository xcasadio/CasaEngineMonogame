# ADR-0273: The editor viewport follows the up axis of the world's space policy

- **Status**: Proposed
- **Date**: 2026-12-01
- **Source**: this chantier: `ai-agent/tasks/editor-hidden-entities-up-axis-tasks.md` (decisions D2 and D3, settled with the author on 2026-12-01; proposals P6 and P7, approved by the author on 2026-12-01), branch `chantier/editor-hidden-entities-up-axis`, based on `chantier/walk-mesh`. Follows ADR-0089 (the viewport camera navigation) and ADR-0268 (the `identity_3d_z_up` space policy).
- Renumbered from ADR-0170 on 2026-12-04 when origin/main was merged (its ADR-0170 is another decision)

## Context

- A world names its space policy in `space_policy` (`World.SpacePolicyName`); `SimulationSpacePolicy.CreateByName` resolves it. `Up` is `Vector3.Up` for the base policy, and `Vector3.UnitZ` for `TopDownElevation` and for `identity_3d_z_up` (ADR-0268). `Identity3dZUp` renders the poses as they are; `TopDownElevation` folds the elevation toward +Y when it renders.
- The camera navigation shared by the editor and the demos (`ViewportCameraNavigation`, ADR-0089) and `OrbitCameraComponent` are written for a Y-up world: the pitch is applied on Y, the right vector stays in the XZ plane, the "up in the world" keys move along `Vector3.Up`. The 3D grid of the editor lies in the XZ plane. `CasaEngine.Editor` never reads the space policy.
- A Z-up world rendered as it is therefore opens lying on its side in the editor, with a grid that crosses it. The game camera does not have the problem: its view is the inverse of its transform (ADR-0147). The gizmo handles already work on the world axes, with no notion of up.

## Decision

- **An up axis for the viewport camera.** A public enum `ViewportUpAxis { Y = 0, Z = 1 }` (Y by default). `ViewportCameraState` carries it (`UpAxis`, copied by `From`, written by `ApplyTo`), and so does `OrbitCameraComponent.UpAxis`, **not serialized** (no format changes) and copied by its copy constructor.
- **The Z basis is the Y basis turned by +90 degrees around X.** B(x, y, z) = (x, -z, y). At yaw 0 and pitch 0 the forward vector is -Z with Y up and +Y with Z up; the right vector is +X in both cases; the basis stays direct; a growing yaw turns the view to the right in both cases. `ComputeForward(yaw, pitch, upAxis)`, `ComputeRight(yaw, upAxis)` and `GetUpVector(upAxis)` are added; the orbit orientation for Z is B applied to the Y orientation, and `SetCamera` applies the inverse (x, y, z) to (x, z, -y) to the target-to-position vector before the existing formula. The half turn of a negative distance keeps its expression and applies to the orientation already turned, so it is a rotation around the local up of the camera. Only the "up in the world" fly keys take the axis of the world.
- **The Y behaviour is unchanged.** The overloads without an axis keep their code; for Y, the formulas and the orbit pose are equal bit for bit to the previous ones (tested on a grid of yaws and pitches).
- **The axis comes from the render space of the policy.** In the editor, `ViewportUpAxisResolver` resolves the policy of the opened world by `SimulationSpacePolicy.CreateByName(world.SpacePolicyName)` (the policy of the project when the name is empty, as `PhysicsSystemComponent.ResolveSpacePolicy` does), without depending on the physics world, and takes d = `DeriveRenderPosition(Up)` - `DeriveRenderPosition(0)`, normalized: +Z gives `Z`, +Y gives `Y`, any other result, or an unknown name, gives `Y` with a warning in the Logs. This gives Z for `identity_3d_z_up` and Y for `Identity3d`, `Planar2d`, `TopDownElevation` and an empty name under an `Identity3d` project. `WorldViewportPanel` resolves it again only when the world or the name of its policy changes, and a substituted preview world keeps Y.
- **One place sets the axis in the editor.** `EditorViewportCameraController.UpAxis` gives the same axis to the navigation state and to the orbit. The axis is not part of the saved camera state (Play and preview): it is deduced from the world.
- **The 3D grid follows the axis.** `GridComponent` draws its lines in the XZ plane at Y = 0 for Y (as before), and in the XY plane at Z = 0 for Z, from two arrays built once. The 2D view and the gizmo do not change.

## Consequences

- A world in `identity_3d_z_up` opens upright, with a horizontal grid, and orbit, fly and pan go the right way; a Y-up world behaves exactly as before.
- The up axis of a world is read from its policy only: a game cannot choose another axis, and the editor has no setting for it. A render space whose up is neither +Y nor +Z shows as Y with a warning.
- Not done, and not measured: the light and particle overlays, the shadow, the procedural sky, the image-based lighting and the atmosphere build their own frames from `Vector3.Up`, and may look wrong in a Z-up world. The asset previews (material, animation, cutscene) keep Y.
- `OrbitCameraComponent.UpAxis` is not saved with the entity: the camera of a demo or of a Play session that uses a Z-up world has to set it by code.
- The status stays Proposed until the author has looked at a Z-up world and at a Y-up world in the editor.
