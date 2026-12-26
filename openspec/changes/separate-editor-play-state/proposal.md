# Le jeu lancé depuis l'éditeur ne touche ni aux vraies sauvegardes ni à la sourdine

## Why

Deux défauts trouvés par la relecture des modes de jeu de l'éditeur (ADR-0400), dont l'auteur a demandé la correction le 2026-12-24.

- Un jeu lancé depuis l'éditeur écrit ses sauvegardes dans le dossier du vrai jeu, et le dossier résolu est gardé : après l'ouverture d'un autre projet, son jeu écrit dans le dossier du premier (`CasaEngine/Framework/SaveGames/SaveGameFileStorage.cs`, `ResolveFolderPath`).
- Un jeu qui coupe le son écrit `IsAudioMuted` dans les réglages du projet ; l'arrêt ne le rétablit pas et la sauvegarde suivante du projet l'enregistre (`CasaEngine/Framework/Audio/ProjectAudioSettings.cs`, `SetMuted`).

## What Changes

- Dans l'éditeur, `GameSettings.SaveGames` écrit à côté du dossier du jeu, dans un dossier propre au projet ouvert.
- Les sourdines et solos changés par l'auteur dans le mixeur pendant la partie sont conservés.
- La fin de la partie rétablit les sourdines et le réglage de sourdine du projet.

## Périmètre

Session de jeu du runtime (membres internes), service d'édition. Hors périmètre : migration ou lecture des sauvegardes existantes ; réglages qu'un jeu écrit directement dans `GameSettings.ProjectSettings` ; limiteur, bus et effets ajoutés par le jeu ; réglages d'affichage (déjà simulés).

## Capabilities

### New Capabilities

- `editor-play-isolation`: ce qu'une partie lancée depuis l'éditeur ne laisse pas derrière elle.

## Documentation Impact

- Engine: `docs/engine/save-games.md`.
- Editor: `docs/editor/play-in-editor.md`.
- Architecture: `docs/architecture/play-in-editor-guide.md`.
- Tutorials: None.
- ADR: ADR-0454 ; notes dans ADR-0044 et ADR-0400.
- Screenshots: None.
- Examples: None.
- Documentation validation: `check_docs_fast.py --strict`.
