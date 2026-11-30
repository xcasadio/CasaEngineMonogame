# Plan agent IA — Isoler et fusionner les correctifs des iris et des sphères

Plan clos le 2026-11-26. L'avance rapide de `main` sur le commit de clôture livre `9603ca1d` et termine la fusion autorisée. Le chantier PBR reste suspendu sur `feature/skinned-pbr`.

Ce plan applique la demande de séparation du 2026-11-26 et le périmètre confirmé par l'auteur : fusionner les deux correctifs, conserver le chantier PBR pour une reprise ultérieure.

## Objectif

Conserver tout le travail PBR sur `feature/skinned-pbr`, puis fusionner dans `main` les corrections des iris, de la transparence associée et du raccord IBL des sphères. Ne pas poursuivre le développement PBR.

## État vérifié du dépôt (2026-11-26)

- `main` est à `fbf4a233` et ne contient pas `c37d6536` (`git log main`, `git merge-base --is-ancestor`).
- `fix/skinned-model-eyes` est à `5f441017`, avec T3.2 non commitée (`git status`).
- Les correctifs existants sont séparables par leurs commits : import nécessaire `57c33878`, données `c359e052`, alpha `d96a6554`, tri `5868d1bc`, conversion `03efad02`, raccord IBL `c37d6536` (`git show --stat`).
- Les fichiers non suivis `.vscode\settings.json` et `Projects\SampleProject\.casaeditor\viewport.editor.json`, ainsi que les stashes préexistants, doivent être préservés.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Fusionner les correctifs des iris et des sphères dans `main`, sans push. |
| D2 | Conserver le socle d'import et la transparence validés ; exclure les évolutions UV, morphs et le nouveau rendu PBR de cette fusion. |
| D3 | Conserver le chantier complet, ses modifications locales et son plan sur `feature/skinned-pbr`. |

## Règles d'exécution pour l'agent

- Sauvegarder le chantier avant toute séparation ; ne réécrire ni supprimer aucune branche ou stash existant.
- Une seule tâche à la fois, un commit par tâche ; indexer uniquement les fichiers du chantier, individuellement.
- Travailler sur une branche corrective créée depuis `main`. La fusion sur `main` est explicitement autorisée ; aucun push.
- Aucun développement supplémentaire, aucune modification des sous-modules ou des fichiers préexistants de l'auteur.
- Ne pas laisser de tâche en 🚧 en fin de session ; arrêter et signaler toute validation bloquante.

## Légende des statuts

⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked.

## Validation globale

- Builds Release des solutions moteur et éditeur, sans restauration sauf dépendances manquantes.
- Tests ciblés d'import, alpha, tri, profondeur, ombres et IBL sur GPU réel ; aucune régression dans les tests exécutés.
- Lancer les démos du personnage et « PBR material demo ». Comparer les sphères avec le correctif IBL seul et avec les deux corrections réunies.
- Vérifier les branches, les commits fusionnés, les fichiers hors périmètre et la conservation du chantier PBR.

## Phase 0 — Conservation

### ✅ T0.1 — Conserver le chantier PBR suspendu

- Objectif : rendre le travail complet reprenable sans dépendre de modifications locales.
- Fichiers : changements T3.2 existants, plan PBR, index et ce plan.
- Étapes : créer `feature/skinned-pbr` depuis le chantier actuel ; marquer T3.2 en 🧪 avec les validations manquantes ; builder et committer les changements existants sans les poursuivre.
- Validation : build moteur ; branche contenant les fichiers T3.2 et le plan ; fichiers préexistants et stashes inchangés.
- Résultat : `feature/skinned-pbr` créée depuis `5f441017`, T3.2 marquée 🧪 ; build Release moteur réussi, 164 avertissements et aucune erreur. Les trois stashes préexistants sont conservés. Aucun développement PBR supplémentaire effectué.
- Commit : `chore(render): preserve paused skinned pbr work`

## Phase 1 — Correctifs

### ✅ T1.1 — Isoler et valider les corrections

- Objectif : réunir uniquement les corrections et leurs dépendances validées.
- Fichiers : fichiers des six commits cités ci-dessus, documentation directement liée, décisions de transparence/conversion et ce plan.
- Étapes : créer `fix/iris-and-ibl-integration` depuis `main` ; appliquer les changements correctifs en excluant le suivi du plan PBR ; valider les builds, tests et démos ; consigner les résultats.
- Validation : critères de « Validation globale » ; absence des évolutions UV/morphs/PBR ; sphères non régressées.
- Résultat du 2026-11-26 :
  - Les changements de production correspondent exactement à l'état correctif `03efad02`, plus le correctif IBL `c37d6536`. Les trois fichiers de production du correctif IBL sont identiques à `c37d6536`. Aucun changement de `Pbr.fxh`, des animations/morphs, des sommets/UV ou de l'activation PBR du composant n'est inclus.
  - 201 tests ciblés réussis, aucun ignoré. La suite complète a révélé deux assertions textuelles devenues obsolètes (appel du helper de couverture et signature du pipeline) : seules ces assertions ont été adaptées. Puis 41 tests ciblés et les **8 879 tests complets** réussissent, aucun ignoré.
  - Builds finaux Release moteur et éditeur réussis : respectivement 150 et 0 avertissements, aucune erreur. Aucune dépendance supplémentaire à celles du socle déjà validé n'a été ajoutée.
  - Comparaison RGB des captures PBR à 1024×768, caméra de validation, personnage désactivé : **0 pixel différent sur 786 432**, écart maximal par canal 0, entre le correctif IBL seul et les corrections réunies (`iris-ibl-baseline.png`, `iris-ibl-combined.png` dans les fichiers de session). Les tests GPU des faces, coins et lectures d'irradiance confirment également le raccord.
  - Les cinq démos ont été lancées et les iris contrôlés. Loading et IK ont encore produit des captures de démarrage vides, symptôme déjà signalé avant cette intégration ; leur cadrage a été réappliqué provisoirement pour contrôler les iris. Le personnage PBR a été cadré de près provisoirement. **Toute cette instrumentation a été retirée avant les builds finaux** ; aucun correctif de caméra n'est livré.
  - Revue indépendante : aucun défaut significatif d'intégration trouvé. Les erreurs glTF préexistantes des trois GLB restent conservées selon la décision antérieure de l'auteur ; aucune réparation de géométrie n'est ajoutée.
- Commit : `fix(render): restore skinned alpha and preserve seamless ibl`

## Phase 2 — Fusion

### ✅ T2.1 — Fusionner et laisser le PBR reprenable

- Objectif : livrer les corrections dans `main` sans perdre le chantier suspendu.
- Fichiers : ce plan et l'index.
- Étapes : consigner la validation et archiver ce plan ; fusionner la branche corrective dans `main` ; vérifier l'ascendance et la conservation de `feature/skinned-pbr`.
- Validation : `main` contient seulement le périmètre confirmé ; branche PBR et fichiers hors chantier conservés ; aucun push.
- Résultat : branche corrective issue de `main` sans évolution concurrente de celui-ci ; `9603ca1d` contient les corrections validées. Le commit de clôture est destiné à une fusion par avance rapide, sans commit de code sur `main`. `feature/skinned-pbr` conserve `62417869`, `fix/skinned-model-eyes` conserve `5f441017` et les trois stashes préexistants sont inchangés. Les validations et réserves sont consignées en T1.1.
- Commit : `docs(plan): close iris and ibl integration`

## Points ouverts

Aucun arbitrage supplémentaire identifié. Tout échec de séparation ou de validation bloque la fusion.

## Hors périmètre

- Reprise du PBR importé, des UV, des morphs, des sondes ou du clear coat.
- Push, suppression de branches/stashes, modifications de l'auteur.
