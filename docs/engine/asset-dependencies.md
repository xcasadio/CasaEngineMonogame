# Asset dependencies and the asset report

> **Status:** Implemented
> **Verified against:** the change that adds it (tests; the report of every project of `Projects/`)
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** Which files of a project use an asset, and the report of missing files, duplicate names, assets with no user found and assets found by name only.
> **Code:** `CasaEngine.EditorServices/Dependencies/`, `CasaEngine.EditorServices/Publishing/`, `Tools/CasaEngine.Publish/`

## The report

```text
casa-publish report <project.json>
```

The editor uses the same search before deleting files: see [Content Browser](../editor/content-browser.md).

It is also printed at the end of a publication by `casa-publish`, and written to the log by a publication from the editor. It only informs: the command exits with 1 when a catalogued file is missing, or when the project cannot be read, and with 0 otherwise. A publication does not fail on it.

| Section | Meaning |
|---|---|
| Assemblies searched | The script and runtime plugin assemblies, with their date. `casa-publish report` reads the last built ones, a publication those it has just built. |
| Missing files | Catalogue entries whose file does not exist. |
| Names of several assets | Which file a lookup by name finds (the last one in the catalogue), and the others. |
| No user found | Assets that cannot be reached from the project file, the worlds, the plugins, the scripts and `AlwaysInclude`, following the citations. Two assets that only cite each other are listed. It does not mean useless. |
| Found by name only | Reached assets that no file cites by id: a rename would break the link. |
| `AlwaysInclude` patterns that match no asset | Usually a spelling mistake. |
| Not searched | Files that could not be read: the report is incomplete. |

## AlwaysInclude

A name built by code (`"enemy_" + number`) cannot be found without running it. Name such assets in `publish.json`, by patterns on the name or on the path, with `*`, `**` and `?`:

```json
{ "AlwaysInclude": [ "enemy_*", "Music/**" ] }
```

Today every catalogued asset is published whatever this list says: it only keeps them out of "No user found".

## How a use is found

The catalogue ids written in a text file of the project make a certain link; a quoted text equal to a name or a file name makes a probable one; files cited by a relative path (the XAML of a screen, a font page, a glTF buffer, an effect include) are followed; in assemblies, the strings of the code are read. In a XAML file, XML entities are decoded (`Box &amp; Co` names `Box & Co`). See [the assets architecture](../architecture/assets.md#asset-dependency-index) and ADR-0603.

## Limits

- A common name such as `Default` creates false links.
- Names built by code, unquoted texts (XML element content, Yarn) and the strings of custom attributes are not seen.
- XML entities are decoded in XAML only: elsewhere a name with `&`, `<`, `>` or a quote written as an entity is not found.
- Every text file of the project is searched, a README included.
- A lookup by name at run time can be spotted in a development build: see [assets.md](assets.md).
