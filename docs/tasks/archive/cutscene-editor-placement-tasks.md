# Plan agent IA — Éditeur de cutscenes : placement libre dans le temps (tranche F) — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/cutscene-editor-placement-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-02.md).

- **Sujet** : poser une action à un instant précis et la déplacer dans le temps à la souris sur la timeline, grâce à une action `At` ajoutée au format `.cutscene`.
- **Période** : plan du 2026-11-18 (« Tranche f en auto ») ; clôturé le 2026-11-19 (recette de l'auteur acceptée, « recette OK »).
- **Branche** : `chantier/cutscene-property-editing`.
- **Fusion** : non précisé dans le plan (le triage `docs/audits/docs-restructure-plan-triage.md` indique : fusionné dans `main` et poussé).
- **ADR produites** : [ADR-0141](../../decisions/0141-the-cutscene-format-gains-an-at-action-and-the-timeline-places-actions-in-time.md) (`Accepted`, amende la règle « lecture seule » d'[ADR-0137](../../decisions/0137-the-cutscene-timeline-is-a-read-only-projection-with-a-play-clock.md)).
- **Documents** : [cutscene-editor.md](../../editor/cutscene-editor.md), [timeline-generic.md](../../editor/timeline-generic.md), [cutscene_commandes_sequentielles_async_coroutine.md](../../engine/cutscene_commandes_sequentielles_async_coroutine.md).

## Résultat

- Runtime : `AtCutsceneActionData` (`seconds`, `actions`), constante `At`, sérialiseur, validateur et fabrique ; schéma inchangé ; empreintes SHA-256 des 14 fichiers `.cutscene` d'avant inchangées (`CutsceneSaveFingerprintTests`).
- Services : `CutscenePlacement` (règle de ce qui se glisse, conversion du dépôt, commandes de placement et d'ajout), début des conteneurs dans `CutsceneTimelineLayout`.
- Éditeur : `PlaceActionAt` et `AddActionAt` sur le document, glisser dans la timeline (`CutsceneTimelineEditPolicy`, bord clair, marge après la fin), menu `Add here`, `At` comme conteneur (`Wrap in`, `Ungroup`), option `keepGrabOffset` du contrôle générique (T4.1).
- Automatisation `place:` et `addat:` dans `--cutscene-edit-ops` ; sample `stagger.cutscene`.
- Validation finale : `CasaEngine.Tests` 6564 verts ; vérifications indépendantes CONFIRMED.

## Décisions

- D1, D2, D6 (arbre conservé, placement par une action du format, une action à la fois) et P1 à P17 (forme de `At`, règle de glisser, conversion, marge, `Add here`, `At` conteneur, automatisation, sample, ADR `Proposed` puis `Accepted`) : ADR-0141 ; D3 : ADR-0135.
- D4, D5 : mode autonome, validation sur captures (sans ADR).
- E1 : test d'empreintes avant modification du code (sans ADR) ; E2 à E8 : API de placement, opérations du document, politique d'édition, menu, analyse des opérations, option `keepGrabOffset` (sans ADR) ; E9, E10 : règles sur les tests et le périmètre, build hors dépôt (sans ADR).

## Restes à faire et points ouverts

- O2 (glisser réel non essayé dans l'éditeur lancé), O3 (branches d'un `Parallel` une mise à jour plus tard), O7 (glisser après le seuil à fort zoom), O8 (`place:-1` ramené à 0, `Add here` absent sous la dernière rangée, tests sans clic droit réel), O9 (test renommé en `…Eleven…`) : non résolus dans le plan.
- O10 : refaire éditeur fermé le build de `CasaEngine.Editor.MonoGame.sln` vers son dossier habituel (erreurs de copie seulement).
- Constat sous T2.5 : la ligne d'état n'écrit pas les refus de `place` et `addat`.
- Hors périmètre : étirement, changement de rangée, magnétisme, sélection multiple, conversion automatique des cutscenes existantes, courbes, aperçu du son et fondus (tranche G), changement de MGUI.
