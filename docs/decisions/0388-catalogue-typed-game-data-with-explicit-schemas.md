# ADR-0388: Catalogue typed game data with explicit schemas

- **Status**: Accepted
- **Date**: 2026-12-23
- **Source**: Typed game data pilot assignment, target contract and incremental plan steps 1-2.

## Context

The content manager already loads project assets by GUID and provides both shared handles and independent copies. The JSON editor writer dispatches by asset type. Game-specific data needs the same workflow without adding game-specific types to the engine or resolving a CLR type name from a file.

## Decision

- A `.typeddata` catalog entry identifies a JSON document by GUID. Its envelope contains `id`, `schema`, `version`, `data` and `provenance`. The document GUID must match the requested catalog entry. A content manager explicitly maps `(schema, version)` to a trusted DTO.
- The runtime document is immutable and exposes detached typed snapshots. EditorServices creates and saves documents and projects edits onto the original JSON, leaving unknown fields and provenance intact.

## Consequences

Existing readers and asset formats do not change. Ordered arrays are edited by position, and edits that would discard unknown subfields are rejected. Saving does not invalidate existing shared handles. Schema migration, source reimport and editor UI are outside this contract.
