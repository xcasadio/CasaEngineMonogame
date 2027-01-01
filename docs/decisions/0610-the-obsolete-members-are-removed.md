# ADR-0610: The obsolete members are removed, not kept behind [Obsolete]

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: this chantier: the author's explicit request to remove the seven `[Obsolete]` elements of the engine and the editor

## Context

The engine and the editor held seven elements marked `[Obsolete]`, none of them used by a game (read-only search of the consuming projects): `ModifiedScreenCloseDecision.Decide`, `IPriorityQueue<T>`, `PriorityQueue<T>`, `UniquePriorityQueue<T>`, `SoundEffectLoader`, `EntityComponent.OnEnabledValueChange` and `Entity.UpdatesEnabled`.

## Decision

The seven elements are removed. This is an accepted break of the public API. The key `updates_enabled` of old files is still read and applied as before ([ADR-0529](0529-old-keys-of-the-project-files.md)).

## Consequences

- A game that updates the engine and used one of them no longer compiles. The replacements: `OnEnable` and `OnDisable`; `PolicySourceMode` and `TickPolicy`; `AudioClipLoader`; `System.Collections.Generic.PriorityQueue<TElement, TPriority>`, or `IndexedPriorityQueue<T>` when priorities change; `ModifiedScreenCloseDecision.NeedsAnswer` then `ApplyAnswer`.
- The two `[Obsolete]` constructors of the test project (`GpuDeviceHost.cs`) are imposed by .NET and stay.
