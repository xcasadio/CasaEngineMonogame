# ADR-0603: The asset dependencies are found by searching the texts of the project

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: this chantier: `openspec/changes/add-asset-dependency-report/design.md`

## Context

Nothing told which files use an asset. Assets are cited by id, by name, by file name, or through a file beside them
(the XAML of a screen, the page of a bitmap font, the buffer of a glTF, an include of an effect). The engine has many asset
types and plugins add others; `MaterialDependencyIndex` and `ProjectEffectCache.ReadSources` only cover materials and
effects (`docs/audits/assets-and-packaging-audit.md`, points P6, P7, P14, P15).

## Decision

- `AssetDependencyIndex` (`CasaEngine.EditorServices/Dependencies/`) does not read formats. In every text file of the project
  it looks for the catalogue ids (a certain link) and for the quoted texts equal to a name or a file name of the catalogue,
  slashes and case normalised, with or without extension (a probable link). A quoted text that names a file beside the
  citing one links that file. A quoted text
  of a XAML file is also compared with its XML entities decoded (`Box &amp; Co` names `Box & Co`).
- In the script and plugin assemblies it reads the strings of the code with `System.Reflection.Metadata`, without loading them.
- Each extension the engine reads is declared text, binary or read by its own rule (the JSON part of a GLB). A test fails for
  an undeclared one. An unknown extension is read as text unless its first bytes hold a zero, so a plugin format is covered.
- The catalogue, the publication settings, the import bookkeeping and the editor state files are not searched.
- In doubt the link is added, and nothing is ever forbidden: the index informs, the author decides.

Rejected: loading each asset to record what it asks for (needs a graphics device and misses what only the game asks later);
a "give your references" method per asset type (changes a public API and relies on each type).

## Consequences

- A new text format is covered without a change, a new binary one that cites assets has to be given its rule.
- A common name such as `Default` creates false links, shown as probable.
- A name built by code is not found; `AlwaysInclude` and the warning on name lookups cover it.
- Strings of custom attributes of an assembly and texts that are not quoted (XML element content, Yarn) are not read.
- XML entities are decoded in XAML only: a name with `&`, `<`, `>` or a quote written in another XML file (a font page
  list, a Tiled map) is not found.
- Every text file is searched, a README or a tool script included: such a file can appear as a user.
