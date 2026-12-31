# ADR-0600: Ship Liberation Sans, and the license text of every shipped font

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: this chantier: OpenSpec change `replace-microsoft-fonts`, decisions of the author; audit `assets-and-packaging-audit.md` section 5.3, point P1

## Context

Every published game held fonts of Microsoft, `tahoma.ttf` of the engine content and the Arial that MGUI converted, and the repository held no permission to redistribute them. The editor gizmos also added the Arial of the Windows folder to the font system of the game.

## Decision

- The default font of game text and of the debug overlay is Liberation Sans 2.1.5 (SIL OFL 1.1), unmodified. MGUI ships the same font as its built-in family `Sans` (MGUI ADR-0064).
- The files come from <https://github.com/liberationfonts/liberation-fonts>, release archive `liberation-fonts-ttf-2.1.5.tar.gz`, SHA-256 `7191c669bf38899f73a2094ed00f7b800553364f90e2637010a69c0e268f25d0`. `LiberationSans-Regular.ttf` of the engine content has SHA-256 `76d04c18ea243f426b7de1f3ad208e927008f961dc5945e5aad352d0dfde8ee8`.
- The license texts are `Licences/LiberationSans.txt` and `Licences/JetBrainsMono.txt`. The content projects copy them into the folder of each shipped font, so a publication carries them whatever tool made it.
- A test refuses a font shipped by the engine or editor content without its license text in the same folder, or whose `name` table gives Microsoft or Monotype as the manufacturer.
- The editor gizmos use the font system of the game as it is, and no longer read the Windows font folder.
- The git history is not rewritten: the old files stay in past commits of the public repository.

## Consequences

- A screen that names the family `Arial` falls back to the default family without an error. A script that asks for it by name must write `Sans`.
- Text in the default font changes width slightly; each game checks its own screens.
- Liberation Sans lacks characters that Tahoma had, among them Arabic, Armenian and Thai. Nothing between U+0020 and U+024F is lost.
- A font of another origin than Microsoft or Monotype still needs its own license review: the manufacturer check is a guard, not a proof.
