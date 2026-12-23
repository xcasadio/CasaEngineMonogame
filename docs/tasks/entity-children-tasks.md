# Plan agent IA — Hiérarchie des assets entité

Plan approuvé et lancé par l'auteur le 2026-12-16 (« Approuvé et lancé »), avec les recommandations P1 à P4. Le même jour, l'auteur autorise une petite API publique dans `EditorServices` et précise les refus de P4.

Decisions: see ADR-0363.

## Objectif

Enregistrer et recharger l'arbre d'un asset `.entity`, avec ses entités enfants, leurs composants et leurs transforms locaux. Dans l'inspecteur `.vfx`, sélectionner cet asset comme **Preview entity** et jouer un effet dont `child_path` désigne un descendant, sans construire la hiérarchie en code dans l'aperçu.

**Équivalent moderne.** Un [Prefab Unity](https://docs.unity.com/en-us/engine/6000.0/manual/working-with-gameobjects/prefabs) garde les enfants d'un GameObject ; une [scène Godot](https://docs.godotengine.org/en/stable/getting_started/step_by_step/nodes_and_scenes.html) enregistre puis instancie un arbre de nœuds. Unreal permet aussi la composition avec [`UChildActorComponent`](https://dev.epicgames.com/documentation/en-us/unreal-engine/API/Runtime/Engine/UChildActorComponent), utilisable dans un Blueprint, qui crée et détruit un acteur enfant avec le composant ; ce n'est pas le même format de données. Le point commun retenu est un asset réutilisable dont l'instanciation livre la hiérarchie, pas un format d'aperçu ni une copie du système de prefabs d'un autre moteur.

## État vérifié du dépôt (2026-12-16)

- `main` : `86c2ccc12`. Branche de chantier `chantier/entity-children`, arbre initial propre (`git rev-parse HEAD`, `git status --short --branch`).
- `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:94-133` sérialise l'entité et ses composants, pas ses entités enfants. `EditorAssetJsonSerializer.cs:47-52` lui délègue la sauvegarde `.entity`. `CasaEngine/Framework/Scene/Entities/Entity.cs:1296-1346` charge l'entité et ses composants, pas ses entités enfants. `children_component` désigne un arbre de composants, pas d'entités (`EditorEntityJsonSerializer.cs:371-394`).
- **Mondes.** `EditorEntityJsonSerializer.cs:26-47,217-235` écrit `entity_references` : soit un `asset_id`, un nom et un transform local d'instance, soit `asset_id` vide et le même objet `entity` écrit par `SaveEntity`. `CasaEngine/Framework/Scene/Entities/EntityReference.cs:17-59` réutilise `Entity.Load` pour l'entité inline et clone le `.entity` référencé ; `CasaEngine/Framework/Scene/World/World.cs:1449-1454` lit les références. Ce chemin ne sérialise pas déjà un arbre d'entités : les composants peuvent être imbriqués, mais il n'y a pas de lien parent/enfant entre les entrées de `entity_references`.
- **Reparentage dans l'éditeur de monde.** `CasaEngine.Editor/Runtime/EditorWorldOperations.cs:149-221` (`TryReparentEntity`, [ADR-0093](../decisions/0093-editor-remote-control-covers-assets-panels-and-automation.md) P8) fait sortir l'entité puis la rattache par `AddChild` (`CasaEngine.EditorServices/EditorWorldEditingService.cs:72-121`). `World.RemoveEntityImmediate` retire sa référence de racine (`World.cs:1613-1630`). La sauvegarde actuelle ne réécrit pas l'enfant. Avec P1 seul, un parent inline écrirait l'enfant inline, même s'il était auparavant une instance référencée ; un parent référencé n'écrirait toujours pas ses enfants propres au monde.
- `World.cs:385-410` charge et clone l'asset avant d'inscrire sa racine dans le monde ; les enfants ne peuvent pas être inscrits comme racines. `Entity.cs:302-330,820-836` clone déjà l'arbre et rattache chaque enfant via `AddChild`. Les transforms de scène tiennent compte de `Owner.Parent` (`CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs:35-48`). Le chemin de rendu et de cycle de vie existant est à préserver.
- **Éditeur d'entité.** `CasaEngine.Editor/Controls/EntityAssetEditorPanel.cs:243-279` lit le fichier avec `new Entity()` puis `Load` ; `:300-309` ajoute cette même instance au monde d'aperçu, sans clone ; `:139-161` la resauvegarde via `EditorAssetWriterService.SaveAsset`. `CasaEngine.Editor/Controls/EntityAssetHierarchyPanel.cs:198-214` construit déjà l'arbre à partir d'`entity.Children` ; `EntityAssetEditorPanel.cs:433` parcourt ces mêmes enfants pour la sélection.
- `CasaEngine.Editor/Controls/VisualEffectPreviewViewport.cs:74-105` appelle `World.SpawnEntity<Entity>` sur l'asset choisi, rafraîchit le monde et lie le lecteur à cette racine. `CasaEngine.Tests/EditorServices/Effects/VisualEffectPreviewPlaybackTests.cs:150-191` assemble `Rig/Lamp` en mémoire avec `AddChild` ; il vérifie l'ancre, l'opacité et le diagnostic d'un enfant absent, mais ne couvre pas le chargement du remplaçant depuis un `.entity`.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Choix de l'auteur du 2026-12-16 : plan moteur d'abord. L'asset `.entity` doit sauvegarder et recharger ses enfants ; l'aperçu `.vfx` doit utiliser un tel asset pour les chemins d'enfants. |
| D2 | Les fichiers `.entity` existants sans enfants continuent à se charger sans migration. La cible et les diagnostics `child_path` restent ceux d'[ADR-0361](../decisions/0361-visual-effects-target-child-entities.md). |
| D3 | Choix de l'auteur du 2026-12-16 (« Comparer à l'état chargé ») après la vérification indépendante : comparer chaque instance référencée à son instantané au chargement ou à l'instanciation, jamais au fichier courant. Une sauvegarde de l'asset source ne bloque ni la sauvegarde du monde, ni Play, ni le rechargement des scripts ; le monde prend la nouvelle version au rechargement. Une modification non enregistrable dans la branche est refusée par un message visible qui nomme l'entité, sans exception non gérée. Dupliquer une racine référencée crée une autre référence. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/entity-children`**, créée depuis `main` à `86c2ccc12`. Ne pas rebaser, fusionner ou pousser sans accord. Attendre l'approbation explicite du plan et le lancement avant tout code.
- Une seule tâche à la fois : passer de ⏳ à 🚧 avant de commencer, noter le résultat (✅, 🧪 ou ⚠️) et faire **un commit atomique et compilable par tâche**, avec ce plan mis à jour. Indexer fichier par fichier ; ne pas prendre les modifications de l'auteur. Aucun 🚧 en fin de session.
- L'exécuteur Copilot et le vérificateur indépendant Claude Opus sont de fournisseurs différents. Le vérificateur revoit le diff et les preuves de sa tâche avant ✅ ; pas de ✅ si build, tests ou recette requise manquent (🧪 avec raison).
- **Arrêts.** Passer la tâche en ⚠️ et remonter dans « Points ouverts » si la base ou le numéro réservé ne correspond plus, si le contrat des mondes dépasse P1/P4, si l'éditeur peut encore perdre une modification de hiérarchie sans diagnostic, ou si le parcours normal demande une deuxième représentation, une autre nouvelle API que celle autorisée pour P4 ou un changement du cycle de vie. Pas de contournement dans l'aperçu.
- Préserver la séparation runtime/éditeur, éviter toute allocation supplémentaire par frame et garder les diagnostics de chargement dans le circuit existant. Code, commits, ADR et documentation d'usage en anglais.

## Légende des statuts

⏳ Todo : pas commencé · 🚧 In progress : en cours · 🧪 Needs testing : validation incomplète · ✅ Done : validé et committé · ⚠️ Blocked : arrêt sur blocage.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : runtime et éditeur compilent.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : aller-retour, compatibilité, cycle de vie et aperçu depuis le disque passent, sans régression de la suite.
- Dans une copie de `Projects/SkinnedAnimationSample`, ouvrir d'abord le `.entity` de recette dans l'éditeur d'entité. Vérifier l'arbre, sélectionner le petit-enfant, déplacer son transform avec le gizmo, sauvegarder, fermer et rouvrir ; vérifier l'arbre et le nouveau transform local. Ouvrir ensuite la `.vfx`, choisir ce `.entity` comme **Preview entity**, jouer et arrêter : le descendant à sa nouvelle position change seul et reprend son état à l'arrêt. Choisir un remplaçant incomplet pour vérifier le diagnostic, puis revenir au bon asset. Relancer la démo **Visual effect asset demo** existante selon [demos-check-notes.md](../engine/demos-check-notes.md#visual-effect-asset-demo) pour contrôler le chemin runtime d'ADR-0361.

---

## Phase 1 — Persister l'arbre et prouver le parcours d'aperçu

### 🧪 T1.1 — Sauvegarder et relire les entités enfants

- Objectif : faire l'aller-retour d'un sous-arbre complet par le sérialiseur et le chargeur existants, y compris depuis l'éditeur d'entité, et empêcher la perte de données lors du reparentage de monde selon P1, P2 et P4.
- Rôles : exécuteur Copilot (`gpt-6.2-sol`) ; vérificateur Claude Opus (Anthropic).
- Fichiers : `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs`, `CasaEngine/Framework/Scene/Entities/Entity.cs`, `CasaEngine.Editor/Runtime/EditorWorldOperations.cs` pour le garde-fou de P4 ; tests ciblés dans `CasaEngine.Tests/EditorServices/EditorAssetWriterServiceTests.cs`, `CasaEngine.Tests/EditorServices/EditorWorldWriterTests.cs` et `CasaEngine.Tests/Editor/EditorWorldOperationsTests.cs`. `CasaEngine.Editor/Controls/EntityAssetEditorPanel.cs` et `EntityAssetHierarchyPanel.cs` ne sont pas des cibles prévues : si une adaptation est nécessaire pour charger, sélectionner ou resauvegarder l'arbre, s'arrêter et la soumettre. Dans `docs/editor/asset-documents.md`, donner un exemple JSON court qui distingue `children` de `children_component` et expliquer le refus de P4.
- Étapes :
  1. Écrire un tableau ordonné `children` seulement s'il y a des enfants. Réutiliser `SaveEntity` pour chaque enfant : mêmes noms, identifiants sérialisés, transforms locaux, composants et état sérialisable que pour une racine ; aucun `asset_id` enfant, aucun nouvel enregistrement au catalogue.
  2. Au chargement, l'absence de `children` garde le chemin historique ; un tableau vide est équivalent. Lire chaque objet avec `Entity.Load` et l'attacher via `AddChild` avant l'entrée en monde. Signaler un champ présent de forme invalide (y compris `null`, élément non objet ou erreur de chargement d'un descendant) avec le chemin du nœud ou ses indices. Ne pas ignorer un enfant invalide ni installer un arbre partiel dans le monde. Garder la distinction entre arbre d'entités et arbre de composants.
  3. Garder les IDs sérialisés quand l'asset est chargé puis resauvegardé ; chaque clone reçoit de nouveaux IDs comme aujourd'hui (`CasaEngine/Framework/Common/ObjectBase.cs:37-42`). La racine clonée n'a pas de parent ; elle seule entre dans `World.Entities` et chaque enfant est initialisé une seule fois.
  4. Traiter P4 : `EditorServices` expose une seule requête publique indiquant si une entité appartient à une branche référencée, fondée sur `EditorEntityJsonSerializer.GetEntityReferences` et `EntityReference.AssetId`, sans rendre le sérialiseur public ni déclarer l'éditeur assembly amie. `AddEntity`, `DuplicateEntity`, `DeleteEntity`, `WorldViewportPanel.DeleteEntities` et `TryReparentEntity` la consultent et refusent avant mutation toute modification d'une branche référencée ou tout déplacement qui aplatirait une référence, avec une erreur visible ; protéger aussi Undo et Redo. Supprimer la racine d'une référence reste permis si son Undo restaure la référence et son `asset_id` avec peu de code ; sinon le refuser et noter cette limite. Persister les mouvements entre branches inline. Refuser avant écriture, avec diagnostic explicite et sans réécrire le fichier, tout écart non sérialisable qui contourne ces gardes. Ne pas refuser une branche référencée seulement parce qu'elle contient les enfants de son asset.
  5. Appliquer D3 : prendre l'instantané d'instance à l'entrée de la référence et le préserver aux rejeux. Couvrir les chemins Ctrl+S, File > Save, Play et rechargement des scripts ; la duplication d'une racine conserve l'`asset_id`.
- Validation :
  - Produire un `.entity` avec deux niveaux, deux enfants au même niveau et des transforms non triviaux. Vérifier l'aller-retour via le chargeur normal : ordre et casse des noms, liens `Parent`, IDs, transforms locaux et monde, composants et JSON. Tester les IDs neufs et distincts sur deux clones, la racine sans parent et l'initialisation unique dans le monde. Relire une fixture historique sans ajouter `children` ni changer ses valeurs ou défauts ; rejeter une forme invalide avec contexte.
  - Exercer le parcours de `EntityAssetEditorPanel` : charger le `.entity` par `TryLoadAsset` ou par le même `new Entity()` + `Load`, ajouter l'instance chargée au monde et faire un `Update`. Resauvegarder par `EditorAssetWriterService.SaveAsset` avec `EditorAssetSaveSource.EntityAssetEditorPanel` : comparer ordre, noms, IDs et transforms locaux à l'original, puis refaire après modification du transform du petit-enfant et vérifier que seul ce changement attendu persiste après relecture.
  - Dans `EditorWorldOperationsTests`, passer par `TryReparentEntity`, sauvegarder le `.world` et le recharger. Un enfant inline sous parent inline doit revenir à la bonne place ; vérifier aussi Undo et Redo de ce mouvement. Tester un refus pour chacune des commandes d'ajout, de duplication, de suppression et de reparentage, ainsi que leurs rejeux Undo/Redo ; aucune mutation ni entrée d'historique lors d'un refus initial. Tester le chemin de suppression de la vue du monde, et la suppression d'une racine référencée avec Undo, Redo et sauvegarde conservant son `asset_id`, ou le refus documenté si cette préservation n'est pas simple. Refuser un mouvement vers une branche référencée, depuis l'intérieur d'une telle branche, ou d'une racine référencée vers une branche inline : diagnostic visible et sauvegarde suivante gardant les références par `asset_id` et leur arbre d'asset intact. Tester aussi le refus avant écriture d'une modification contournant ces gardes, sans modifier les octets du fichier existant. Compiler et lancer les tests ciblés.
- Commit : `feat(entities): persist child entities in entity assets`
- Exécution du 2026-12-16 : deux builds Debug réussis ; 37 tests ciblés et 12 941 tests complets réussis. Une première suite a échoué sur un test d'allocation de rendu, réussi isolément puis dans deux suites complètes. Vérification indépendante encore attendue.
- Revue indépendante du 2026-12-16 : T1.1 réfutée (comparaison avec le fichier courant, diagnostic non capté, duplication de racine refusée et tests manquants). Correction selon D3 ; ajouter la preuve par tests du changement d'asset source, du refus après édition directe, du Redo refusé, du flux réel de suppression dans la vue et de la fixture historique.
- Correction D3 du 2026-12-16 : l'instantané est pris à l'entrée de l'instance et reste attaché à la référence pour Undo/Redo. `GetReferencedBranchAssetId` est l'unique requête publique ajoutée à `EditorServices` dans ce chantier ; elle sert aux gardes et à la duplication. Les quatre chemins d'éditeur signalent le refus sans perdre le monde ni son historique. Deux builds Debug, 70 tests ciblés et le smoke Play/Pause/Resume/Stop sur une copie avec une référence réelle ont réussi. L'éditeur piloté par le CLI a sauvegardé après modification de la source, joué la nouvelle version, puis refusé Save et Play après modification du descendant, en nommant ce dernier et sans réécriture du monde. Suite finale : 12 950 réussis sur 12 952 ; les deux tests d'allocations intermittents (`WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`, `DrawingTheRenderPose_AllocatesNothing`) ont réussi chacun à sa relance isolée. Vérification indépendante et recette auteur encore attendues.

### 🧪 T1.2 — Valider l'aperçu depuis un asset et fournir la recette

- Objectif : prouver qu'un `.vfx` utilise le descendant d'un `.entity` sélectionné, pas un enfant ajouté en mémoire par l'aperçu.
- Rôles : exécuteur Copilot (`gpt-6.2-sol`) ; vérificateur Claude Opus (Anthropic).
- Fichiers : `CasaEngine.Tests/EditorServices/Effects/VisualEffectPreviewPlaybackTests.cs` ; un `.entity` et un `.vfx` de recette à ajouter dans `Projects/SkinnedAnimationSample`, avec son `AssetInfos.json` et son `README.md` ; `docs/engine/visual-effects.md`. `CasaEngine.Editor/Controls/VisualEffectPreviewViewport.cs` seulement si le test ou la recette démontre une adaptation locale nécessaire.
- Étapes :
  1. Étendre le test de lecture d'aperçu : sauvegarder la fixture sur disque, l'enregistrer dans le catalogue de test et la charger par le vrai `AssetLoader<Entity>` et `World.SpawnEntity<Entity>`, comme la vue. Ne pas appeler `AddChild` sur l'instance chargée pour faire réussir le test. Garder `VisualEffectPreviewPlayback` et la résolution `child_path` existants.
  2. Dans le sample, réutiliser `Models/Soldier.model` sur le petit-enfant et cibler son nom exact avec un `bound_meshes` sur `$actor`. Documenter l'ouverture dans l'éditeur, la sélection dans **Preview entity**, Play/Stop et le contre-essai avec un asset sans la hiérarchie. Ne pas dépendre de modèles enregistrés seulement en mémoire par une démo.
- Validation : après chargement, le test sur `Rig/Lamp` constate la position de l'ancre (incluant le transform du parent) et l'opacité du seul maillage enfant, rétablie à l'arrêt. Un remplaçant sans `Lamp` produit le diagnostic `child_path` et aucun élément partiel ; remplacer/retirer le remplaçant ne laisse aucun descendant actif. Deux spawns de la même définition n'ont pas d'objets enfants partagés. Mener la recette manuelle du sample avec le vrai inspecteur et la démo de la validation globale ; exécuter les builds et la suite.
- Commit : `test(vfx): exercise child targets from a saved preview entity`
- Exécution du 2026-12-16 : 11 tests ciblés, deux builds Debug et 12 943 tests complets réussis. L'entité et l'effet ont été ouverts dans le vrai éditeur sur une copie ; la démo existante a été lancée. La manipulation du gizmo et le parcours Play/Stop du remplaçant dans l'inspecteur restent à la recette de l'auteur ; vérification indépendante encore attendue.

---

## Points ouverts

L'auteur a retenu les quatre recommandations le 2026-12-16.

**Blocage T1.1 levé par l'auteur le 2026-12-16.** Le sérialiseur reste interne ; l'unique requête publique et les gardes des quatre commandes sont autorisés comme précisé à l'étape 4. Le refus à la sauvegarde reste le dernier recours.

**Vue du monde (2026-12-16).** L'auteur étend la même règle à `WorldViewportPanel.DeleteEntities`, y compris ses rejeux ; la suppression d'une racine référencée reste permise si l'Undo en restaure simplement la référence et l'`asset_id`, sinon elle est refusée et la limite documentée.

| Réf | Sujet et recommandation | Tâche |
|---|---|---|
| P1 | Même contrat d'entité pour `.entity` et `entity` inline dans `.world` ? **Oui** : réutiliser le lecteur et le sérialiseur communs. Les références par `asset_id` gardent leur enveloppe et héritent seulement des enfants de l'asset instancié. Alternative : isoler le champ aux fichiers `.entity`, au prix de deux comportements pour le même objet. | T1.1 |
| P2 | Enfants inclus ou sous-assets et surcharges ? **Inclus uniquement**, avec tableau facultatif de nœuds d'entité existants. Pas de résolution de références ni de contrainte de noms imposée par la sérialisation ; les noms ambigus restent refusés là où ADR-0361 résout le chemin. | T1.1 |
| P3 | Faut-il recadrer sur l'arbre ou recharger à chaud le même asset dans l'aperçu ? **Non pour cette tranche** : valider Play/Stop et le remplacement par le parcours existant. Si la recette échoue à montrer la cible avec les contrôles actuels, remonter la nécessité d'un changement d'aperçu. | T1.2 |
| P4 | **Persister inline sous parent inline si le déplacement ne touche que du contenu inline ; refuser avant mutation les opérations d'ajout, duplication, suppression ou reparentage qui modifient une branche référencée, et les déplacements qui aplatiraient une référence.** La suppression de racine référencée est permise si l'Undo restaure simplement son `asset_id`, sinon refusée. Une seule requête publique d'`EditorServices` identifie ces branches ; la vue du monde et les rejeux sont protégés. Indiquer comment corriger (modifier le `.entity` source ou garder la référence à la racine selon le cas). Ne pas aplatir ni inventer de surcharges ; refuser la sauvegarde avant écriture en dernier recours. | T1.1 |

## Hors périmètre

- Pas de nouveau type d'asset, de prefabs imbriqués par référence, de variantes ou surcharges d'instance.
- Pas de nouvel éditeur de hiérarchie, de renommage automatique des chemins, de changement de syntaxe `.vfx`, de règle de rendu ou de cycle de vie.
- Pas de migration automatique des fichiers historiques ni de nouvelle dépendance.

## Retour arrière

Avant fusion, conserver le chantier sur sa branche. Si le changement doit être retiré après fusion, annuler les commits d'exécution en ordre inverse (aperçu/sample, puis persistance) et restaurer depuis une sauvegarde ou Git les assets modifiés avec `children`. Un ancien moteur peut ignorer ce champ et perdre les descendants à la resauvegarde : ne pas y ouvrir pour réenregistrer une version d'asset à conserver. Les assets historiques sans `children` ne demandent aucune conversion.
