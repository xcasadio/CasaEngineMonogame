# Plan agent IA — Voix stéréo logicielles et son coupé du projet — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/audio-stereo-voices-mute-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-01.md).

- **Sujet** : jouer un clip mono sur une voix stéréo logicielle aux gains gauche/droite exacts, et couper le son d'un projet par un réglage du projet (partie moteur d'un plan parent d'un projet consommateur).
- **Période** : approuvé le 2026-09-25 (mode AUTO), terminé le 2026-09-26
- **Branche** : `chantier/audio-mix-exact`
- **Fusion** : non précisé dans le plan (le plan écrit « le merge sur `main` reste une décision humaine ») ; commits vérifiés cités : `7968a608`, `7c017ae5`, `af5246ca`
- **ADR produites** : [ADR-0039](../../decisions/0039-software-stereo-voices.md), [ADR-0040](../../decisions/0040-project-audio-mute-setting.md)
- **Documents** : [audio-system.md](../../engine/audio-system.md)

## Résultat

T1, T2, T3 ✅. `AudioService.PlayClipStereo`, `SetVoiceStereoGains` et `GetVoiceStereoGains` avec un nourrisseur interne, `MonoGameAudioClip` qui garde le PCM 16 bits, touche `B` dans `AudioDemo` ; `ProjectSettings.IsAudioMuted`, `ProjectAudioSettings`, `AudioSystemComponent.IsMuted`, abonné éditeur `EditorProjectAudioMuteSync` créé par `GameEditor`. `CasaEngine.Tests` 1914/1914, mutations réelles toutes tuées, vérificateur frais CONFIRMED le 2026-09-25, contrôle en direct du Launcher et de l'éditeur validé par l'auteur le 2026-09-26.

## Décisions

- D1 à D3 : voix stéréo logicielle, rééchantillonnage et tampons, PCM 16 bits gardé ; ADR-0039.
- D4 : son coupé par `ProjectSettings.IsAudioMuted`, sans interface ; ADR-0040.
- E1 : mutations en vrai (conduite) ; E2 : un seul arrondi après le gain (ADR-0039) ; E3 : repli du chargeur limité à deux exceptions, E4 : instance de `GameSettings.ProjectSettings` lue par l'abonné (sans ADR) ; E5, E6 : reclassement d'un avis et remarques reportées (sans ADR).

## Restes à faire et points ouverts

- O1 (P3) : `GetVoiceStereoGains` répond encore après `Stop`, `StopAll` ou `StopVoicesOwnedBy`, et après `Dispose` ; correctif possible via `AudioService.IsAlive`.
- O2 (P4) : `EditorProjectAudioMuteSync` manque le premier `ProjectLoaded` (comportement juste, formulation inexacte).
- Hors périmètre : points de boucle, pitch stéréo, ADSR, 3D, interface du son coupé, persistance des volumes de bus.
