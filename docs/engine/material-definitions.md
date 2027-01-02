# Project material types (`.matdef`)

> **Status:** Partial
> **Verified against:** `48a89428c` with the change that reads `.matdef` files
> **Verification:** code, build, tests, manual check missing
> **Summary:** A project declares a material type in a JSON file: its parameters, its effect and, if wanted, how its surface is drawn. This page covers the file, how it is read and what happens to a `.material` when the type changes. Drawing such a material, reloading the file and editing it in the Inspector are not implemented yet.
> **Code:** `CasaEngine/Framework/Materials/Definitions/`, `CasaEngine/Framework/Materials/Serialization/ProjectMaterialDefinitionJsonSerializer.cs`, `CasaEngine.EditorServices/Materials/ProjectMaterialDefinitionJsonWriter.cs`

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

## When the type changes

For a project type only, a value of a `.material` whose key the type no longer has, whose type is not the declared one, or which is outside the bounds, is ignored and the default applies. One warning is written for each material and key. The value is gone when the material is saved. Renaming a parameter's `name` loses nothing. Built-in types still refuse an unknown key.

## Limits

- The effect of a project type is not drawn yet: compiling such a material fails.
- A change to the file is seen only after the project is reopened.
- The editor has no rows, creation command or writer screen for these files; they are written by hand.

## Links

- [materials-and-shaders.md](materials-and-shaders.md)
- [ADR-0658](../decisions/0658-a-project-file-can-define-a-material-type.md)
