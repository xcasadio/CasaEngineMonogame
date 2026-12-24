# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Branche `chantier/cutscene-timed-path`, à la suite de `add-cutscene-timed-path-action`.

Préalable : demandé par l'auteur le 2026-12-23 (réponse à Q11 de `add-cutscene-timed-path-action`).

## 1. Spécification

- [x] ✅ 1.1 Réécrire l'exigence « Jeu d'actions reconnues » de `cutscene-actions` : la règle seule dans le texte, la liste dans le scénario « Liste des types », `WaitSignal` ajouté, un scénario « Type inconnu ». Comparer la liste à `CutsceneActionTypes.cs`.

  Validation : `openspec validate split-cutscene-action-type-list --strict` ; la liste du scénario plus `FollowPath` (exigence ajoutée par `add-cutscene-timed-path-action`) donne les 34 constantes de `CutsceneActionTypes.cs`, sans doublon ni manque.

  Fait : validation stricte passée ; comparaison faite par script (34 constantes, 33 dans la liste, `FollowPath` par son exigence).

## Workflow follow-up

- Avant d'exécuter `add-sprite-scale-rotation-tween` : réécrire son delta de « Jeu d'actions reconnues » sur la forme découpée (voir `proposal.md`, Impact).
- Archiver après l'approbation de l'auteur.
