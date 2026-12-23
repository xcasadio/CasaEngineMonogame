# Tasks

## Règle moteur moderne

Toute décision suit cette règle : le jeu et les features s'implémentent comme dans un moteur de jeu moderne (Unity, Unreal, Godot). On ne recrée pas le fonctionnement de la PSX ; on n'ajoute au moteur aucune exception de feature qui ne soit pas « moderne » ; on ne contourne pas les features du moteur dans la DLL gameplay (décision de l'auteur du 2026-12-22).

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Branche `xcasadio/ui-animation-document-writer` de CasaEngine, créée depuis `origin/main` ; branche `xcasadio/animation-element-names` de MGUI, créée depuis `origin/develop`.

## 1. MGUI

- [x] ✅ 1.1 Ajouter `UIAnimationSerializer.Serialize(UIAnimation, IReadOnlyDictionary<UIAnimation, string>)` (design, décision 1) : un parcours privé commun aux deux surcharges, les refus du nom vide, du nœud qui porte un `Owner`, et de la clé hors de l'arbre. Tests dans `MGUI.Tests/Animation/AnimationSerializerTests.cs` : un arbre nommé (séquence, propriété `RenderTransform.Translation`, séquence imbriquée avec `repeatCount`) s'écrit, se relit par `Deserialize` sur une fenêtre de test et se réécrit à l'identique par la surcharge existante ; chaque refus donne le chemin du nœud ; la surcharge existante garde ses tests. Contrôle négatif : sans le refus de la clé hors de l'arbre, son test échoue. Validation : `dotnet test` de `MGUI.Tests` passe.
  - Fait : 5402 tests de `MGUI.Tests` sur 5402 ; contrôle négatif : sans le refus de la clé hors de l'arbre, 1 échec sur 29, son test.
  - Écart : un nœud qui porte un `Owner` sans nom est refusé aussi (design, décision 1).
  - Après correction : 5408 tests de `MGUI.Tests` et 15059 de `CasaEngine.Tests`, sans échec ; second verdict de la revue : CONFIRMED.
  - Revue indépendante du 2026-12-23 : une valeur du mauvais type et une piste invalide s'écrivaient sans erreur, contre la spec. Corrigé dans la nouvelle surcharge : relecture de chaque feuille, comparaison par référence garantie, tests ajoutés (35 sur 35 dans la classe) ; sans la relecture 2 échecs, avec le comparateur de l'appelant 1 échec.
  - Compatibilité de source : un appel avec un `null` littéral en second argument devient ambigu ; le seul appel concerné, dans les tests de MGUI, porte maintenant un cast.
- [x] ✅ 1.2 Documenter : la section du sérialiseur de `MGUI/Docs/animation-architecture.md` (quand utiliser chaque surcharge, extrait d'usage) et un ADR dans `MGUI/Docs/decisions/` avec sa ligne d'index (design, décision 4). Validation : l'ADR est dans l'index, et l'extrait de la doc compile tel quel dans un test.
  - Fait : MGUI ADR-0048 ; extrait repris tel quel par `Serialize_WithElementNames_TheDocumentedSnippet`, qui passe (30 tests sur 30 dans la classe).
- [x] ✅ 1.3 Fusionner la branche MGUI dans `develop` (`--no-ff`), puis monter le pointeur du sous-module MGUI de CasaEngine sur ce commit. Validation : `git submodule status` montre le commit ; les deux solutions de CasaEngine buildent sans erreur.
  - Fait : fusions `90087511` puis `15a00ef0` (correction après revue) sur la branche MGUI `xcasadio/develop-animation-element-names`, partie de `origin/develop` (le `develop` local est extrait dans le checkout principal de l'auteur, laissé intact) ; `origin/develop` avance dessus au push. Les deux solutions buildent avec 0 erreur.

## 2. CasaEngine

- [x] ✅ 2.1 Test de bout en bout dans `CasaEngine.Tests` : un écran de test dont l'entrée de `ui_animations` est écrite par la nouvelle surcharge (puis `JObject.Parse`) se charge par `DataDrivenScreen`, et `play_animation` déplace l'élément nommé à la position attendue après la durée donnée. Contrôle négatif : un nom d'élément que le XAML ne déclare pas fait échouer le chargement. Validation : le test passe, la suite complète de `CasaEngine.Tests` aussi.
  - Fait : les deux tests passent, dont le nom non déclaré refusé au chargement. Suite complète de `CasaEngine.Tests` en trois lots complémentaires par espace de noms, sans échec : 15059 tests réussis (2163 + 4117 + 8779), aucun ignoré.
- [x] ✅ 2.2 Documenter dans `docs/engine/data-driven-screens.md` l'écriture d'une entrée de `ui_animations` depuis un outil (extrait de quelques lignes, renvoi à l'ADR MGUI), et synchroniser l'index de la doc s'il le faut. Validation : `Tools/check-docs.sh --strict` sur les fichiers changés, ou à défaut le contrôle ciblé des mêmes règles, noté sous la tâche.
  - Fait : section « Writing an animation from a tool ». `Tools/check-docs.sh --strict --only` a atteint sa limite de temps (1 h) sans résultat ; contrôle ciblé des mêmes règles sur le fichier (en-tête, index, liens et ancres) : aucune violation, et un lien cassé exprès est bien signalé. Aucun fichier de doc ajouté, index inchangé.

## Workflow follow-up

- Revue de l'auteur, push de MGUI `develop` et de CasaEngine `main` sur sa demande.
- `openspec archive add-ui-animation-document-writer` après la fusion ; la tâche 4.3 de dbz-legends-decomp (`add-casaengine-project-converter`) se débloque alors.
