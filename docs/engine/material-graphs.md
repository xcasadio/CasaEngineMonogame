# Material graphs (`.materialgraph`)

> **Status:** Partial
> **Verified against:** `18d4bb5b3` with the changes that add the file reader, writer, validation, translation and save
> **Verification:** code, build, tests, manual check missing
> **Summary:** A material graph is a JSON file of boxes and wires that produces the effect and the `.matdef` file of a material type. This page covers the file and what is generated from it. The editor screen is described in [material-graph-editor.md](../editor/material-graph-editor.md).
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

## Nodes, ports and wires

`MaterialGraphNodeDescription` describes each type once. A name in the tables is the stable name of a port.

| Type | Inputs (value when nothing feeds it) | Outputs |
| --- | --- | --- |
| `surface` | `color` (white), `emissive` (black), `opacity` (1), `opacity_mask` (1) | none |
| `uv`, `time`, `vertex_color`, `world_position` | none | `uv`, `time`, `color`, `position` |
| `fresnel` | `power` (5) | `value` |
| `number`, `color` | none | `value`, `color` |
| `texture` | `uv` (the mesh) | `color` |
| `panner` | `uv` (the mesh), `speed` (0.1, 0) | `uv` |
| `noise` | `uv` (the mesh), `scale` (8) | `value` |
| `add`, `subtract` | `a` (0), `b` (0) | `value` |
| `multiply` | `a` (1), `b` (1) | `value` |
| `lerp` | `a` (0), `b` (1), `t` (0.5) | `value` |
| `invert`, `saturate` | `value` (0) | `value` |
| `step` | `edge` (0.5), `value` (0) | `value` |
| `smoothstep` | `min` (0), `max` (1), `value` (0) | `value` |
| `split` | `value` (0) | `r`, `g`, `b`, `a` |
| `combine` | `r`, `g`, `b` (0), `a` (1) | `vector2`, `vector3`, `color` |

A wire joins equal types. A number is also copied over a vector or a colour. Every other change of size is refused: use `split` and `combine`. The math nodes, `lerp` (but `t`) and `split` take the type of what feeds them, and two different sizes cannot be mixed. An input takes one wire, and wires cannot go round in a loop.

`MaterialGraphValidation` checks a graph without compiling it. It blocks the generation for a refused wire, a loop, an unknown port, a `key` that is not a letter followed by letters, digits or `_` (64 at most) or that is used twice, bad bounds, and more than 16 textures. It only warns above 6 textures or 16 settings, and when `opacity_mask` is wired, because the shadow stays solid. Only the nodes that reach `surface` are counted and generated.

## Reading and writing

`MaterialGraphJsonSerializer` writes the nodes, links and comments in the order of their ids, numbers in the invariant culture and `\n` line ends: the same graph gives the same bytes.

A file with a newer version or an unknown node type is read with a `ReadOnlyReason`, and writing it is refused: nothing is lost. What this engine cannot read of a newer file is left out of what is shown. A file with any other mistake is refused with a message that names the file and the field; an unknown key (saving would lose it) and a value that is not a finite number are such mistakes.

## What a graph generates

`MaterialGraphTranslator.Translate` turns a valid graph into the text of a complete `.fx` file and into the `.matdef` type that goes with it:

- The effect is the engine template (`UnlitStaticMesh.fxtemplate`) with the code of the graph in it. It includes no file of the engine.
- Each setting is a parameter of the type: `key`, `name`, `default` and bounds come from the node, and the effect declares it as `P_<key>` (with a sampler `S_<key>` for a texture).
- Only the nodes that reach `surface` are written, one variable each, under a comment with the title of the node. `NodeAtLine` gives the node of a line of the effect, for compiler errors.
- The order of the file and the places of the boxes change nothing: the same graph gives the same bytes in any culture.
- `surface` and `two_sided` are written in the type.

What each node computes is what its name says; `fresnel` is `(1 - dot(normal, view)) ^ power`, `panner` adds `speed * time` to `uv`, `noise` is a value noise between 0 and 1, and `split` gives 0 for a channel its input does not have.

## Saving

A save has two halves, so that the compiler does not run on the game thread:

```csharp
var build = MaterialGraphBuild.Create(graph, "Materials\\Shield.materialgraph", Path.Combine(projectFolder, ".cache", "material-graphs"));
var result = MaterialGraphFiles.Save(build);
```

`Create` checks, translates and compiles a copy of the graph and writes nothing of the project: what `Save` writes is what was compiled. `CreateAsync` does the same with the compilation off the calling thread. The name of the graph file is the name of the material type. Its `Errors` name the node at fault, or none for a defect of the template; its `Warnings` include the limits of the graph; `AddedInstructions` is the number of pixel instructions the graph adds to the empty template (a warning above 128, not a duration). `Save` changes the asset catalog, so it runs on the game thread:

| Case | `.materialgraph` | `.fx` and `.matdef` |
| --- | --- | --- |
| The build succeeded | written | written when their content changes, beside the graph the first time, then wherever their ids lead |
| Errors in the graph or in the compilation | written | the last valid ones stay |
| A generated file changed by hand, or a file of the same name that no graph wrote | written | kept, and listed in `EditedByHand`; `replaceEditedFiles` overwrites them |
| Read-only graph | not written | not written |
| Another `.materialgraph` of the project names the same generated files | written | not written; `Refusal` says why and what to do |

A graph without ids, or whose ids the catalog does not know, takes the ids of the catalogued `.fx` and `.matdef` files beside it, so that a file never gets a second catalog entry. When the effect cannot be written, the `.matdef` file is put back as it was.

A copy of a graph made in the Content Browser names no generated file, and generates its own. A copy made outside the editor keeps the ids of the original: both graphs are saved, but neither generates its files until the copy is deleted, or closed, freed of the two ids in its file and opened again. A new graph that takes the name of a renamed one finds the files of that graph beside it: it is saved, and needs another name.

The first lines of the generated effect hold the version of the template and hashes of the graph, of the `.matdef` file and of the effect itself. Line ends do not count, so a checkout that changes them is not seen as an edit. `MaterialGraphFiles.IsFromOlderTemplate` tells that an effect was generated by an older template; nothing rewrites it until it is saved.

## Limits

- The shadow of a masked or transparent material stays solid.

## Example

`Projects/MaterialGraphSample` holds two graphs, their generated files, and `GraphWorld.world`: three energy shields that share one effect, and a dissolve.

## Links

- [ADR-0659](../decisions/0659-a-material-graph-fills-an-engine-template.md)
- [material-definitions.md](material-definitions.md)
