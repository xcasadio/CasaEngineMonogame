# Plan agent IA — Éditeur de cutscenes : un aperçu plus fidèle (tranche G) — résumé

> Plan terminé, réduit à ce résumé (ADR-0165). Version complète : `git show 8db18fc9:docs/tasks/archive/cutscene-editor-fidelity-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-02.md).

- **Sujet** : rapprocher l'aperçu d'une cutscene du jeu sur trois points : fondus d'écran dessinés, entrée du joueur simulée, son audible à la demande.
- **Période** : plan du 2026-11-18 (« Oui, tranche G »), décision « Non, tout ensemble » et exécution le 2026-11-19 ; clôturé le 2026-11-19 (recette de l'auteur acceptée, « recette OK »).
- **Branche** : `chantier/cutscene-property-editing`.
- **Fusion** : non précisé dans le plan (le triage `docs/audits/docs-restructure-plan-triage.md` indique : fusionné dans `main` et poussé).
- **ADR produites** : [ADR-0142](../../decisions/0142-the-cutscene-preview-draws-fades-simulates-an-input-and-plays-sound-on-demand.md).
- **Documents** : [cutscene-editor.md](../../editor/cutscene-editor.md) (sections « Drawn fades », « Simulated input », « Sound »).

## Résultat

- `CasaEngine.EditorServices` : `CutscenePreviewEffectHost` gagne les entrées armées, le service muet, le prêt du service de son de l'éditeur, le relevé du mélangeur et le relevé des pas.
- `CasaEngine.Editor` : `CutsceneScreenFadeOverlay` (voile dessiné par `IPostUIOverlay`, états de mélange du moteur recopiés et testés), `WorldViewportPanel.SetPostUiOverlay`, `CutscenePreviewSession.SimulateInput` et `SetSound`, boutons `Press "<nom>"` et `Sound: off` / `Sound: on` sur `CutsceneAssetInspectorPanel`.
- Options `--cutscene-preview-sound` et `--cutscene-preview-input` ; correction finale (T4.1) de la marge de la timeline qui faisait déborder la vue.
- Validation finale : `CasaEngine.Tests` 6623 verts ; 16 lancements de captures ; vérifications indépendantes CONFIRMED ; runtime, `Projects/` et MGUI non modifiés.

## Décisions

- D1 à D3 : copie isolée, signalement des effets globaux, temps en secondes et images (ADR-0135) ; D4, D5 : mode autonome, validation sur captures (sans ADR).
- P1 à P15 : voile par surcouche, entrée simulée qui arrête la lecture, bouton du son, service muet qui garde les durées, relevé et rendu du mélangeur, éléments figés, automatisation, pas de sample sonore, runtime inchangé (ADR-0142).
- E1 à E6 : API de l'hôte, de la surcouche, de la session, du document, des options d'automatisation (sans ADR) ; E7 : marge de la timeline seulement si un élément se glisse (ADR-0141, P7 précisé) ; E8, E9 : conduite du plan et règles sur les tests (sans ADR).

## Restes à faire et points ouverts

- O1 (son jamais écouté, aucun test ne construit la session), O2 (arrêt des musiques sur le lecteur partagé), O3 (ordre voile et `OpenScreen`), O7 (aperçu en arrière-plan qui coupe le son de l'aperçu au premier plan), O8 (petit tableau alloué par frame pendant un voile, ligne d'état « Stopped » contre barre « Ended », pas « normaux » comptés sans lecture), O9 (test GPU vidéo échoué une fois) : non résolus dans le plan.
- Limites du son documentées : fondu de musique actif jusqu'au point d'arrêt suivant, rendu du mélangeur qui annule un réglage fait par ailleurs, avertissement du service muet dans le journal.
- Hors périmètre : animations, physique et scripts dans l'aperçu, jouer la cutscene suivante, pause du son, mémoriser le bouton du son, sample sonore, changement du format, du runtime ou de MGUI.
