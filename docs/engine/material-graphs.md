# Material graphs (`.materialgraph`)

> **Status:** Partial
> **Verified against:** `18d4bb5b3` with the change that adds the file reader and writer
> **Verification:** code, build, tests, manual check missing
> **Summary:** A material graph is a JSON file of boxes and wires that will produce the effect and the `.matdef` file of a material type. This page covers the file. Nothing generates the effect yet, and the editor has no screen for graphs.
> **Code:** `CasaEngine.EditorServices/MaterialGraphs/`

## Objective

A `.matdef` file ([material-definitions.md](material-definitions.md)) still needs an effect written by hand. A graph describes the surface with nodes instead (ADR-0659). The graph is a source of the editor: a game never reads it, and it is not published.

## The file

```json
{
  "version": 1,
  "shader_asset_id": "3a7e0002-9d24-4c61-b0a5-6e2f1c8a4b10",
  "definition_asset_id": "3a7e0003-9d24-4c61-b0a5-6e2f1c8a4b10",
  "surface": "Transparent",
  "two_sided": false,
  "nodes": [
    { "id": "out", "type": "surface", "position": [600.0, 0.0] },
    { "id": "tint", "type": "color", "position": [0.0, 0.0], "key": "tint", "name": "Tint",
      "default": { "r": 64, "g": 160, "b": 255, "a": 255 } }
  ],
  "links": [ { "from": "tint", "output": "color", "to": "out", "input": "color" } ],
  "comments": []
}
```

- `surface` is `Opaque`, `Masked`, `Transparent` or `Additive`. `shader_asset_id` and `definition_asset_id` name the generated files; they are absent before the first generation.
- A node has an `id`, unique in the file, a `type`, a `position` and, when a value is typed on an input, `inputs`. Types and ports are named by stable names, never by a title or a rank.
- Exactly one node has the type `surface`. The other types are `uv`, `time`, `vertex_color`, `world_position`, `fresnel`, `number`, `color`, `texture`, `panner`, `noise`, `add`, `subtract`, `multiply`, `lerp`, `invert`, `saturate`, `step`, `smoothstep`, `split` and `combine`.
- `number`, `color` and `texture` are settings of the materials. They take `key`, `name` and `default`; `number` also `min` and `max`; `texture` also `empty_texture`, `filter` (`Linear` or `Point`) and `wrap` (`Wrap` or `Clamp`).
- A value typed on an input is a number, a vector (`x`, `y`, `z`, `w`) or a colour (`r`, `g`, `b`, `a`).

## Reading and writing

`MaterialGraphJsonSerializer` writes the nodes, links and comments in the order of their ids, numbers in the invariant culture and `\n` line ends: the same graph gives the same bytes.

A file with a newer version or an unknown node type is read with a `ReadOnlyReason`, and writing it is refused: nothing is lost. A file with any other mistake is refused with a message that names the file and the field.

## Limits

- The ports and the wiring rules are not checked yet.
- No effect is generated yet.

## Links

- [ADR-0659](../decisions/0659-a-material-graph-fills-an-engine-template.md)
- [material-definitions.md](material-definitions.md)
