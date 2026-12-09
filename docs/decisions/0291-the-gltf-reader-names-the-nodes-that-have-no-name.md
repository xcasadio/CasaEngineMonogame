# ADR-0291: The glTF reader names the nodes that have no name

- **Status**: Accepted
- **Date**: 2026-12-05
- **Source**: this chantier: [gltf-unnamed-nodes-tasks.md](../tasks/gltf-unnamed-nodes-tasks.md)

## Context

The glTF format does not require a node to have a name. `GltfRiggedModelReader` turns every node of the scene into a node of the `RiggedModel`, and `RiggedModel` turns every node into a joint of its `SkeletonDefinition`. `SkeletonDefinition` refuses a joint whose name is empty or white space, and two joints with the same name, because joints are found by name: tracks of animation assets, retarget profiles and foot locks name the joint they act on. A file with one unnamed node therefore failed to load ("Joint at index N has no name."), although glTF exporters can write such files.

## Decision

- A node with no name (absent, empty or white space) is named `node-<index>` when the file is read, where `<index>` is the index of the node in the `nodes` array of the file.
- If that name is already taken by a name of the file or by another generated name, the reader appends `_<n>`, with the smallest `n` from 1 that makes the name free.
- A node that has a name keeps it unchanged. Two nodes with the same real name are still refused.
- The reader writes one information line per file that has unnamed nodes, with their count.

## Consequences

- Files with unnamed nodes load at runtime and in the editor import; their animation channels, which target nodes by index, bind to the generated names.
- A generated name depends on the order of the nodes in the file. If the file is exported again in another order, an animation asset or a retarget profile that names `node-12` may name another joint without an error. A node that animation assets or profiles refer to should be named in the authoring tool.
- The static reader builds no skeleton and is not changed.
