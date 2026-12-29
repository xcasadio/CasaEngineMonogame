# ADR-0532: An import never rewrites a .texture that is there

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: the author's approval of 2026-12-26, after the review of the partial import (the file loss it found)

## Context

A `.texture` holds the sampler the author chose. The import of a Tiled map or of a model wrote the `.texture` of an image again with the default sampler when the image was gone from the disk, or when the `.texture` had no catalog entry, in which case its id changed too. Nothing warned, and undo did not give the file back.

## Decision

- The import never writes a `.texture` file that exists, whether it succeeds or fails.
- A catalogued `.texture` of the folder that samples the image is used, the one of the base name first, then in name order. One of another name that cannot be opened is passed over.
- A `.texture` of the base name that samples the image and has no catalog entry gets one under its own id, when that id is free.
- Otherwise the file is left, a new wrapper takes a free name and a warning is logged. A wrapper of the base name that cannot be opened refuses the file, naming it.
- Undo removes the entry the import added, never a file that was there.
- The model reimport keeps its own rules (ADR-0514).

## Consequences

- A folder may hold a second wrapper of an image (`wood_2.texture`) beside one that could not be used.
- A `.texture` of another name without a catalog entry is not searched.
