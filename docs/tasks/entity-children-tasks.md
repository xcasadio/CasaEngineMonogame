# Plan agent IA — Hiérarchie des assets entité

Plan proposé, à approuver par l'auteur. Aucun lancement d'implémentation n'est autorisé par ce document.

Decisions: see ADR-0336.

## Objectif

Enregistrer et recharger l'arbre d'un asset `.entity`, avec ses entités enfants, leurs composants et leurs transforms locaux. Dans l'inspecteur `.vfx`, sélectionner cet asset comme **Preview entity** et jouer un effet dont `child_path` désigne un descendant, sans construire la hiérarchie en code dans l'aperçu.

**Équivalent moderne.** Un [Prefab Unity](https://docs.unity.com/en-us/engine/6000.0/manual/working-with-gameobjects/prefabs) garde les enfants d'un GameObject ; une [scène Godot](https://docs.godotengine.org/en/stable/getting_started/step_by_step/nodes_and_scenes.html) enregistre puis instancie un arbre de nœuds. Unreal permet aussi la composition avec [`UChildActorComponent`](https://dev.epicgames.com/documentation/en-us/unreal-engine/API/Runtime/Engine/UChildActorComponent), utilisable dans un Blueprint, qui crée et détruit un acteur enfant avec le composant ; ce n'est pas le même format de données. Le point commun retenu est un asset réutilisable dont l'instanciation livre la hiérarchie, pas un format d'aperçu ni une copie du système de prefabs d'un autre moteur.

## État vérifié du dépôt (2026-12-16)

- `main` : `86c2ccc12`. Branche de chantier `chantier/entity-children`, arbre initial propre (`git rev-parse HEAD`, `git status --short --branch`).
- `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:94-133` sérialise l'entité et ses composants, pas ses entités enfants. `EditorAssetJsonSerializer.cs:47-52` lui délègue la sauvegarde `.entity`. `CasaEngine/Framework/Scene/Entities/Entity.cs:1296-1346` charge l'entité et ses composants, pas ses entités enfants. `children_component` désigne un arbre de composants, pas d'entités (`EditorEntityJsonSerializer.cs:371-394`).
- **Mondes.** `EditorEntityJsonSerializer.cs:26-47,217-235` écrit `entity_references` : soit un `asset_id`, un nom et un transform local d'instance, soit `asset_id` vide et le même objet `entity` écrit par `SaveEntity`. `CasaEngine/Framework/Scene/Entities/EntityReference.cs:17-59` réutilise `Entity.Load` pour l'entité inline et clone le `.entity` référencé ; `CasaEngine/Framework/Scene/World/World.cs:1449-1454` lit les références. Ce chemin ne sérialise pas déjà un arbre d'entités : les composants peuvent être imbriqués, mais il n'y a pas de lien parent/enfant entre les entrées de `entity_references`.
- `World.cs:385-410` charge et clone l'asset avant d'inscrire sa racine dans le monde ; les enfants ne peuvent pas être inscrits comme racines. `Entity.cs:302-330,820-836` clone déjà l'arbre et rattache chaque enfant via `AddChild`. Les transforms de scène tiennent compte de `Owner.Parent` (`CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs:35-48`). Le chemin de rendu et de cycle de vie existant est à préserver.
- `CasaEngine.Editor/Controls/VisualEffectPreviewViewport.cs:74-105` appelle `World.SpawnEntity<Entity>` sur l'asset choisi, rafraîchit le monde et lie le lecteur à cette racine. `CasaEngine.Tests/EditorServices/Effects/VisualEffectPreviewPlaybackTests.cs:150-191` assemble `Rig/Lamp` en mémoire avec `AddChild` ; il vérifie l'ancre, l'opacité et le diagnostic d'un enfant absent, mais ne couvre pas le chargement du remplaçant depuis un `.entity`.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Choix de l'auteur du 2026-12-16 : plan moteur d'abord. L'asset `.entity` doit sauvegarder et recharger ses enfants ; l'aperçu `.vfx` doit utiliser un tel asset pour les chemins d'enfants. |
| D2 | Les fichiers `.entity` existants sans enfants continuent à se charger sans migration. La cible et les diagnostics `child_path` restent ceux d'[ADR-0334](../decisions/0334-visual-effects-target-child-entities.md). |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/entity-children`**, créée depuis `main` à `86c2ccc12`. Ne pas rebaser, fusionner ou pousser sans accord. Attendre l'approbation explicite du plan et le lancement avant tout code.
- Une seule tâche à la fois : passer de ⏳ à 🚧 avant de commencer, noter le résultat (✅, 🧪 ou ⚠️) et faire **un commit atomique et compilable par tâche**, avec ce plan mis à jour. Indexer fichier par fichier ; ne pas prendre les modifications de l'auteur. Aucun 🚧 en fin de session.
- L'exécuteur Copilot et le vérificateur indépendant Claude Opus sont de fournisseurs différents. Le vérificateur revoit le diff et les preuves de sa tâche avant ✅ ; pas de ✅ si build, tests ou recette requise manquent (🧪 avec raison).
- **Arrêts.** Passer la tâche en ⚠️ et remonter dans « Points ouverts » si la base ou le numéro réservé ne correspond plus, si le contrat des mondes existants change au-delà de P1, ou si le parcours normal ne peut pas charger/afficher l'arbre sans une deuxième représentation, une nouvelle API ou un changement du cycle de vie. Pas de contournement dans l'aperçu.
- Préserver la séparation runtime/éditeur, éviter toute allocation supplémentaire par frame et garder les diagnostics de chargement dans le circuit existant. Code, commits, ADR et documentation d'usage en anglais.

## Légende des statuts

⏳ Todo : pas commencé · 🚧 In progress : en cours · 🧪 Needs testing : validation incomplète · ✅ Done : validé et committé · ⚠️ Blocked : arrêt sur blocage.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : runtime et éditeur compilent.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : aller-retour, compatibilité, cycle de vie et aperçu depuis le disque passent, sans régression de la suite.
- Dans `Projects/SkinnedAnimationSample`, ouvrir la `.vfx` de recette, choisir le `.entity` à deux niveaux comme **Preview entity**, puis jouer et arrêter. Observer que le descendant visible change seul et reprend son état à l'arrêt ; choisir un remplaçant incomplet pour vérifier le diagnostic, puis revenir au bon asset. Relancer aussi la démo **Visual effect asset demo** existante, selon [demos-check-notes.md](../engine/demos-check-notes.md#visual-effect-asset-demo), pour contrôler le chemin runtime déjà couvert par ADR-0334.

---

## Phase 1 — Persister l'arbre et prouver le parcours d'aperçu

### ⏳ T1.1 — Sauvegarder et relire les entités enfants

- Objectif : faire l'aller-retour d'un sous-arbre complet par le sérialiseur d'entité et le chargeur runtime existants, selon P1 et P2.
- Rôles : exécuteur Copilot (`gpt-6.2-sol`) ; vérificateur Claude Opus (Anthropic).
- Fichiers : `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs`, `CasaEngine/Framework/Scene/Entities/Entity.cs`, tests ciblés dans `CasaEngine.Tests/EditorServices/EditorAssetWriterServiceTests.cs` et `CasaEngine.Tests/EditorServices/EditorWorldWriterTests.cs`. Documenter le nouveau champ dans `docs/editor/asset-documents.md`.
- Étapes :
  1. Écrire un tableau ordonné `children` seulement s'il y a des enfants. Réutiliser `SaveEntity` pour chaque enfant : mêmes noms, identifiants sérialisés, transforms locaux, composants et état sérialisable que pour une racine ; aucun `asset_id` enfant, aucun nouvel enregistrement au catalogue.
  2. Au chargement, l'absence de `children` garde le chemin historique ; un tableau vide est équivalent. Lire chaque objet avec `Entity.Load` et l'attacher via `AddChild` avant l'entrée en monde. Signaler un champ présent de forme invalide (y compris `null`, élément non objet ou erreur de chargement d'un descendant) avec le chemin du nœud ou ses indices. Ne pas ignorer un enfant invalide ni installer un arbre partiel dans le monde. Garder la distinction entre arbre d'entités et arbre de composants.
  3. Conserver les identifiants propres à chaque instance quand le moteur clone. Vérifier que la racine seule entre dans `World.Entities`, que les enfants entrent par cycle de vie normal et que les références de monde par `asset_id` restent des références.
- Validation : produire un `.entity` avec deux niveaux, deux enfants au même niveau et des transforms non triviaux ; lire depuis le disque avec le chargeur normal puis resauvegarder sans instancier. Comparer ordre et casse des noms, liens `Parent`, IDs de l'asset, transforms locaux et monde, composants et document JSON. Relire une fixture historique validée au commit de base sans ajouter `children` ni changer ses valeurs ou défauts. Rejeter une forme invalide avec contexte. Tester l'entité inline dans un `.world` et la référence d'asset existante, sans changer l'enveloppe `entity_references`. Compiler et lancer les tests ciblés.
- Commit : `feat(entities): persist child entities in entity assets`

### ⏳ T1.2 — Valider l'aperçu depuis un asset et fournir la recette

- Objectif : prouver qu'un `.vfx` utilise le descendant d'un `.entity` sélectionné, pas un enfant ajouté en mémoire par l'aperçu.
- Rôles : exécuteur Copilot (`gpt-6.2-sol`) ; vérificateur Claude Opus (Anthropic).
- Fichiers : `CasaEngine.Tests/EditorServices/Effects/VisualEffectPreviewPlaybackTests.cs` ; un `.entity` et un `.vfx` de recette à ajouter dans `Projects/SkinnedAnimationSample`, avec son `AssetInfos.json` et son `README.md` ; `docs/engine/visual-effects.md`. `CasaEngine.Editor/Controls/VisualEffectPreviewViewport.cs` seulement si le test ou la recette démontre une adaptation locale nécessaire.
- Étapes :
  1. Étendre le test de lecture d'aperçu : sauvegarder la fixture sur disque, l'enregistrer dans le catalogue de test et la charger par le vrai `AssetLoader<Entity>` et `World.SpawnEntity<Entity>`, comme la vue. Ne pas appeler `AddChild` sur l'instance chargée pour faire réussir le test. Garder `VisualEffectPreviewPlayback` et la résolution `child_path` existants.
  2. Dans le sample, réutiliser `Models/Soldier.model` sur le petit-enfant et cibler son nom exact avec un `bound_meshes` sur `$actor`. Documenter l'ouverture dans l'éditeur, la sélection dans **Preview entity**, Play/Stop et le contre-essai avec un asset sans la hiérarchie. Ne pas dépendre de modèles enregistrés seulement en mémoire par une démo.
- Validation : après chargement, le test sur `Rig/Lamp` constate la position de l'ancre (incluant le transform du parent) et l'opacité du seul maillage enfant, rétablie à l'arrêt. Un remplaçant sans `Lamp` produit le diagnostic `child_path` et aucun élément partiel ; remplacer/retirer le remplaçant ne laisse aucun descendant actif. Deux spawns de la même définition n'ont pas d'objets enfants partagés. Mener la recette manuelle du sample avec le vrai inspecteur et la démo de la validation globale ; exécuter les builds et la suite.
- Commit : `test(vfx): exercise child targets from a saved preview entity`

---

## Points ouverts

Ces choix sont proposés à l'approbation du plan, pas présentés comme des décisions de l'auteur.

| Réf | Sujet et recommandation | Tâche |
|---|---|---|
| P1 | Même contrat d'entité pour `.entity` et `entity` inline dans `.world` ? **Oui** : réutiliser le lecteur et le sérialiseur communs. Les références par `asset_id` gardent leur enveloppe et héritent seulement des enfants de l'asset instancié. Alternative : isoler le champ aux fichiers `.entity`, au prix de deux comportements pour le même objet. | T1.1 |
| P2 | Enfants inclus ou sous-assets et surcharges ? **Inclus uniquement**, avec tableau facultatif de nœuds d'entité existants. Pas de résolution de références ni de contrainte de noms imposée par la sérialisation ; les noms ambigus restent refusés là où ADR-0334 résout le chemin. | T1.1 |
| P3 | Faut-il recadrer sur l'arbre ou recharger à chaud le même asset dans l'aperçu ? **Non pour cette tranche** : valider Play/Stop et le remplacement par le parcours existant. Si la recette échoue à montrer la cible avec les contrôles actuels, remonter la nécessité d'un changement d'aperçu. | T1.2 |

## Hors périmètre

- Pas de nouveau type d'asset, de prefabs imbriqués par référence, de variantes ou surcharges d'instance.
- Pas de nouvel éditeur de hiérarchie, de renommage automatique des chemins, de changement de syntaxe `.vfx`, de règle de rendu ou de cycle de vie.
- Pas de migration automatique des fichiers historiques ni de nouvelle dépendance.

## Retour arrière

Avant fusion, conserver le chantier sur sa branche. Si le changement doit être retiré après fusion, annuler les commits d'exécution en ordre inverse (aperçu/sample, puis persistance) et restaurer depuis une sauvegarde ou Git les assets modifiés avec `children`. Un ancien moteur peut ignorer ce champ et perdre les descendants à la resauvegarde : ne pas y ouvrir pour réenregistrer une version d'asset à conserver. Les assets historiques sans `children` ne demandent aucune conversion.
