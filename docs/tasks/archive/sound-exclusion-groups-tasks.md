# Plan agent IA — Groupes d'exclusion de lecture dans `.sound` — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/sound-exclusion-groups-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-10.md).

- **Sujet** : un `.sound` peut déclarer un groupe d'exclusion ; lancer un son du groupe arrête la voix en cours du même groupe, par les données seules.
- **Période** : 2026-11-01 (arbitrage de D1, approbation de P1 à P7, vérification indépendante) ; recettes de l'auteur le 2026-11-17.
- **Branche** : `chantier/sound-exclusion-groups`.
- **Fusion** : non précisé dans le plan (le rapport de tri indique une fusion dans `main` le 2026-11-07, avant la recette).
- **ADR produites** : [ADR-0083](../../decisions/0083-sounds-declare-an-exclusion-group.md).
- **Documents** : [audio-system.md](../../engine/audio-system.md), [data-driven-screens.md](../../engine/data-driven-screens.md).

## Résultat

Toutes les tâches (T0.1, T1.1 à T1.4, T2.1) sont ✅. `SoundAsset` gagne `ExclusionGroup`, `ExclusionFadeSeconds` et `MaxExclusionFadeSeconds` (10 s) ; `SaveSoundAsset` écrit les clés `exclusion_group` et `exclusion_fade_seconds` hors défaut ; `AudioService.PlaySoundCore` arrête les voix du groupe avant `PlayClipCore` (le bus Editor reste hors de la règle) ; l'inspecteur (`SoundAssetInspectorPanel`) édite les deux champs ; `PixelUiSample` déclare un groupe dans `cursor_move.sound`. Tests : `AudioServiceExclusionGroupTests.cs` (nouveau) et compléments ; `dotnet test` 4784/4784 à T1.4, plus 13 tests ajoutés par la vérification indépendante.

## Décisions

- D1, P1 à P6 : groupe déclaré dans `.sound`, clés additives, règle d'arrêt (moment, portée, exceptions), bus Editor exclu, ADR-0083.
- D2 : le moteur reste générique (données synthétiques), sans ADR.
- P7 : branche dédiée et boucle `for` sans allocation, sans ADR.
- E1 à E4 : fondu borné à 10 s, champ d'inspecteur sans limite de caractères, deux exceptions documentées, clés écrites hors défaut seulement, ADR-0083.
- E5 : champ de groupe dans `VoiceEntry`, arrêt dans `PlaySoundCore`, sans ADR.
- E6 à E8 : widgets de l'inspecteur, sample à un seul asset, statuts arrivés avec le commit de T2.1, sans ADR.

## Restes à faire et points ouverts

- O1 : le clic éventuel de l'arrêt net n'a pas été posé à part à l'auteur (écoute acceptée sans remarque le 2026-11-17).
- Hors périmètre : limite d'instances par asset, priorité entre groupes, vol de voix ; groupes pour les flux, `MusicPlayer`, `PlayClip` et `PlayClipStereo` ; action d'arrêt d'un son par `.uiscreen` ; deuxième asset dans `PixelUiSample` ; réglage propre à un projet.
- Limites écrites : le smoke `PixelUiSample` ne prouve que la coupure d'un seul asset ; sous le repli MonoGame un fondu plus court qu'une image laisse l'ancienne voix à plein volume jusqu'au premier `Update`.
