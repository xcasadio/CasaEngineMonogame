# ADR-0535: A text that looks like a date is read as a text

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: the author's acceptance of 2026-12-26 of the second gap found by the round trip of the tile maps (task 9.1 of `separate-saving-from-runtime`)

## Context

`JObject.Parse` turns a JSON text such as `2026-12-26T10:00:00` into a date. Read back as a text, the value was written another way, which depended on the code that read it and on the culture of the machine: a custom property, a name or a title of a project file was changed at the next save. No code of the engine or of the editor reads a date from JSON.

## Decision

- The public `JsonHelper.ParseObject` reads a document with `DateParseHandling.None`, and otherwise like `JObject.Parse`.
- Every read of project JSON by the engine, the editor services, the editor and the demos uses it, or a reader with `DateParseHandling.None`. A test refuses `JObject.Parse`, `JArray.Parse`, `JToken.Parse`, `JToken.ReadFrom` and a `JsonConvert` deserialization to a token in those projects.
- The asset catalog and the typed data documents are read with System.Text.Json, which does not convert dates.

## Consequences

- A file is saved again with the text it holds.
- A game or a plugin that parses project JSON itself has to use `ParseObject` to get the same texts.
- Files already saved with a rewritten date keep the rewritten text.
