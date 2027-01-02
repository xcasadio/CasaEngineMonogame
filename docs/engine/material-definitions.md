# Project material types (`.matdef`)

> **Status:** Partial
> **Verified against:** `4526ea663` with the change that reloads the files in the editor
> **Verification:** code, build, tests, manual check missing
> **Summary:** A project declares a material type in a JSON file: its parameters, its effect and, if wanted, how its surface is drawn. This page covers the file, how it is read, how its materials are drawn and what happens to a `.material` when the type changes. The editor shows its rows and creates materials from it ([materials-and-shaders-editor.md](../editor/materials-and-shaders-editor.md#materials-of-a-project-type)).
> **Code:** `CasaEngine/Framework/Materials/Definitions/`, `CasaEngine/Framework/Materials/Serialization/ProjectMaterialDefinitionJsonSerializer.cs`, `CasaEngine/Framework/Materials/Runtime/ParameterMaterial.cs`, `CasaEngine.EditorServices/Materials/ProjectMaterialDefinitionJsonWriter.cs`, `CasaEngine.Editor/Runtime/EditorProjectEffectService.cs`

## Objective

A built-in material type is C# code. A `.matdef` file declares a type without code, so that a project can give its own effect its own settings (ADR-0658). A `.material` names the file by its asset id in `definition_id`; its format does not change.

## The file

```json
{
  "version": 1,
  "name": "Energy shield",
  "shader_asset_id": "6f3a1c52-0d7e-4e1a-9a10-2b6a5c1d9e02",
  "surface": "Transparent",
  "two_sided": false,
  "parameters": [
    { "key": "color", "name": "Shield color", "type": "Color", "shader_parameter": "P_color",
      "default": { "r": 64, "g": 160, "b": 255, "a": 255 } },
    { "key": "power", "name": "Edge width", "type": "Float", "shader_parameter": "P_power",
      "default": 3, "min": 0.5, "max": 8 },
    { "key": "pattern", "name": "Pattern", "type": "Texture", "shader_parameter": "P_pattern",
      "empty_texture": "White" }
  ]
}
```

| Key | Meaning |
| --- | --- |
| `version` | 1. A higher version is refused. |
| `name` | The name shown to people. |
| `shader_asset_id` | The effect asset of the type. A `.material` whose own `shader_asset_id` is not empty keeps that one. |
| `surface` | Optional: `Opaque`, `Masked`, `Transparent` or `Additive`. |
| `two_sided` | Optional. |
| `parameters` | The settings, in the order people see them. May be empty or left out. |

A parameter has a `key` that never changes, a free `name`, a `type` (`Float`, `Boolean`, `Color`, `Vector2`, `Vector3`, `Vector4` or `Texture`), the `shader_parameter` of the effect it writes, and an optional `default` written as in a `.material`. Without a default: 0 brought inside the bounds, `false`, white, the zero vector, or no texture. `min` and `max` apply to `Float` only, `empty_texture` (`White` or `Black`) to `Texture` only.

A file is refused, with a message that names the file and the field, when: the version is not supported; two parameters share a key (case ignored) or a `shader_parameter`; a type is unknown; a `shader_parameter` is a name the engine writes itself (every name of `ShaderParameterNames`, among them `World`, `FogColor`, `Alpha` and `MaterialTime`); a default has another type or is outside the bounds.

## How it is read

`MaterialDefinitionRegistry` reads a `.matdef` on the first demand of its id, through the asset catalog, and keeps it until the catalog is cleared or loaded again. A file that cannot be read is reported once; loading a material that uses it fails with the same message. Project types are not listed in `MaterialDefinitionRegistry.All`.

In the editor, a catalogued `.matdef` that is saved, or added to the catalog, is read again without reopening the project: the materials of the type and those that inherit from them are compiled and drawn again ([material-hot-reload-flow.md](material-hot-reload-flow.md)). A file that cannot be read any more is reported, and the last valid type stays in use.

## How its materials are drawn

Every project type is drawn by one runtime class, `ParameterMaterial`, through the effect of the type. Static models only.

- **States.** With a `surface`, every material of the type takes its queue, blending and depth: `Opaque` (opaque queue), `Masked` (alpha test queue), `Transparent` (transparent queue, non-premultiplied blending, depth read only), `Additive` (transparent queue, additive blending, depth read only). With `two_sided`, no face or the back faces are culled. Without them, the `.material` decides.
- **Technique.** `Opaque`, `AlphaTest` or `Transparent` after the queue, with the suffix `_VertexColor` when the mesh has colors and the effect has that technique. An effect with other names is drawn with its first technique.
- **Values.** All of them are written at each draw: `float` for `Float`, `bool` for `Boolean`, `float4` for `Color` (display values), `float2`, `float3` and `float4` for the vectors, a texture for `Texture`. A parameter declared with another type (a `Boolean` on a `float`, a vector on integers, an array) is not written. Neither is a `shader_parameter` the effect does not have, because it is misspelled or because the compiler removed an unused one. Both are reported once, with the `.matdef` file and the field. The engine names are written only when their declared type takes the value. A texture that is not set is a one-pixel white or black image (`empty_texture`, white by default).
- **Engine values.** The effect may declare `WorldViewProj`, `World`, `WorldInverseTranspose`, `MaterialTime` and the other names of `ShaderParameterNames` it needs. `MaterialTime` is `World.ScaledTime` of the world that draws, in seconds, as a `float`: after ten hours its precision is about 4 ms.
- **Sampling.** A `sampler_state` written in the effect applies to its draw only: the renderer puts the previous sampling back.
- **Per object.** An entity can override every parameter but the textures (`MaterialInstanceData`), without changing the material. A value of another type is ignored with a warning, and the value of the material applies; a number outside the bounds is brought to the nearest one. NaN or an infinity, alone or in a vector, is ignored with a warning. The warning about the value of an object names its entity and component, once for each.
- **Shadows.** The material casts the solid shadow of its model and fills the scene depth, even where its effect drops pixels.

## When the type changes

For a project type only, a value of a `.material` whose key the type no longer has, or whose type is not the declared one, is ignored and the default applies. The value is gone when the material is saved. A number outside the bounds is brought to the nearest one, which the next save writes; this holds too for a material already read when the bounds of its type are narrowed. One warning is written for each material and key; for a number out of bounds it names the file of the material, the parameter, the number read and the number used. NaN and the infinities are never used: a value that holds one is ignored with a warning and the default applies, and a `.matdef` with one in `default`, `min` or `max` is refused. Renaming a parameter's `name` loses nothing. Built-in types still refuse an unknown key.

## Limits

- Static models only.
- Shadows and the scene depth ignore what the effect cuts out; `cast_shadows` set to `false` in the `.material` removes the shadow.
- Only the editor reads a changed file again; a game that runs keeps the types it read.
- The editor has no screen to write these files; they are written by hand.

## Links

- [materials-and-shaders.md](materials-and-shaders.md)
- [ADR-0658](../decisions/0658-a-project-file-can-define-a-material-type.md)
