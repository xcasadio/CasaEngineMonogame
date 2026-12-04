# ADR-0166: A collision triangle mesh is a versioned binary asset shared by the fields that use it

- **Status**: Accepted, amended by ADR-0282
- **Date**: 2026-11-26
- **Source**: this chantier: `docs/tasks/triangle-collision-field-tasks.md` (task T1.2; decisions D3 and D11)
- Amended by ADR-0282 on 2026-12-04: version 2 adds a u32 of flags per triangle and a section of segments and points; version 1, described below, stays readable, and a version outside 1 to 2 is refused.

## Context

- ADR-0165 adds a triangle mesh collision field. Its geometry (vertices, triangles, neighbours, groups, masks, surface tags) comes from authored or converted data, not from the world file: `World.CollisionField` is never serialized (`World.cs`).
- Binary assets of the engine follow one pattern: a magic, a version, little-endian fields, a reader that throws an `InvalidDataException` naming the file and the field, and an `IAssetLoader` keyed on an extension of `Constants.FileNameExtensions` (`MdecVideoAsset`, ADR-0128).
- The mutable state of a field (active triangles and groups, masks) must not leak between two worlds that use the same data (decision D7 of the plan).

## Decision

- The data is an immutable `CollisionTriangleMesh` (`CasaEngine/Engine/Physics`), validated at construction. It carries its up axis and its validation tolerance. A field is built over it and holds the mutable state, so one mesh may serve several fields.
- The file extension is `.collisionMesh`. The layout, version 1, little-endian, is documented on `CollisionTriangleMeshFormat`: a 28-byte header (magic `CTRM`, version, flags, up axis code, tolerance, counts), a surface tag string table, the vertices, then 32-byte triangle records (vertex indices, neighbour indices with -1 for none, group, 8-bit mask, tag index with 0xFFFF for none). Reserved bytes must be zero and nothing may follow the last triangle.
- Reading checks the sizes before allocating, then builds the mesh; a validation failure of the mesh is reported as an `InvalidDataException` naming the file. `CollisionTriangleMeshLoader` is the runtime `IAssetLoader`.
- Writing lives in the editor side (`CasaEngine.EditorServices/Physics/CollisionTriangleMeshWriter`): the runtime only reads.
- Neighbour k of a triangle is the triangle across the edge from vertex k to vertex (k + 1) % 3. Two neighbours share an edge when its end points coincide horizontally within the tolerance; their heights may differ.

## Consequences

- A tool or a converter produces a `.collisionMesh` once; the game loads it through the asset content manager and builds a field per world.
- Any change of layout bumps the version; version 1 files stay readable only if the reader keeps a version 1 path.
- A file that does not validate never reaches a field: errors surface at load time with the file and the field named.
