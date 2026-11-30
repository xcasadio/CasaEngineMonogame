# Runtime Save(JObject) cleanup plan — résumé

> Plan terminé, réduit à ce résumé (ADR-0165). Version complète : `git show 8db18fc9:docs/tasks/archive/runtime-save-jobject-cleanup-plan.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-09.md).

- **Sujet** : retirer de `CasaEngine` les dernières méthodes `Save(JObject)` d'authoring, garder la sérialisation éditeur dans `CasaEngine.EditorServices` et laisser intact le chargement runtime.
- **Période** : non précisée dans le plan.
- **Branche** : non précisée dans le plan.
- **Fusion** : non précisé dans le plan.
- **ADR produites** : aucune (l'[ADR-0044](../../decisions/0044-runtime-save-games.md) cite ce plan en contexte seulement).
- **Documents** : aucun.

## Résultat

Les six tâches sont ✅ : inventaire des `Save(JObject)` restants et de leurs appels éditeur, confirmation que le contrat runtime n'exige que `Load(JObject)`, retrait des méthodes `Save(JObject)` des types de base et feuilles, déplacement de `AssetInfo.Save` (catalogue d'assets) dans `CasaEngine.EditorServices`, nouveau balayage (plus aucune méthode `Save(JObject)` dans `CasaEngine`) et build. `dotnet build CasaEngine.Editor.MonoGame.sln -c Debug` réussi ; avertissements préexistants (contextes nullables, manifestes DPI), aucune nouvelle erreur.

## Décisions

- E1 à E3 : plus de `Save(JObject)` dans `CasaEngine`, contrat runtime limité à `Load(JObject)`, `AssetInfo.Save` déplacé dans `CasaEngine.EditorServices` ; sans ADR.
- E4 : critères d'acceptation et validation par build de la solution éditeur ; sans ADR.

## Restes à faire et points ouverts

- Aucun.
