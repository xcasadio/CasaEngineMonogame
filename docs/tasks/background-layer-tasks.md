# Plan agent IA — Couche de rendu des modèles d'arrière-plan

L'auteur a demandé le 2026-12-17 d'écrire le plan moteur. **Plan à approuver ; exécution non lancée.** L'[ADR-0340](../decisions/0340-background-mesh-render-layer.md) est `Proposed`. Les choix proposés ci-dessous sont soumis ensemble à l'approbation.

Ce fichier doit être mis à jour pendant l'exécution : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Dans une scène 3D de style rétro, un sol ou un décor de fond peut se trouver plus près de la caméra qu'un fragment d'acteur ou d'effet sans devoir le cacher. Placer ces modèles en opt-in dans une couche `Background` commune aux modèles statiques et à squelette. Les dessiner avant la géométrie normale, sans écrire dans la profondeur de scène. Les effets et les ombres projetées en maillage continuent de tester la profondeur des acteurs et des accessoires normaux.

**Équivalent moderne :** une couche de couleur dédiée d'arrière-plan, comme la [file Background de Unity](https://docs.unity.com/en-us/engine/6000.0/manual/cameras/built-in-rendering-order) avec [`ZWrite Off`](https://docs.unity.com/en-us/engine/6000.0/manual/materials-and-shaders/shaders/reference/sl-reference/sl-commands/sl-zwrite). L'ordre dans cette couche et l'absence de test de profondeur sont des choix CasaEngine, pas une reprise des règles de tri de Unity.

## État vérifié du dépôt (2026-12-17)

- `git status --short --branch` et `git log -4 --oneline --decorate` : arbre propre au départ ; `chantier/background-layer` créée au `main` local `0a5d659dc`. Le projet intégrateur épingle encore `f3f5a777e` ; confirmation de la base par l'auteur à l'approbation (A-15, O1).
- `CasaEngine/Framework/Materials/Runtime/MaterialBase.cs:12-18` : `RenderQueue` a `Opaque`, `AlphaTest`, `Transparent` et `Overlay` ; `RenderItem.Queue` vient du matériau compilé ou runtime (`CasaEngine/Framework/Rendering/Draw/RenderItem.cs:98-99`). Cet ordre ne suffit pas entre deux renderers : `CasaEngine/Framework/Rendering/DefaultViewPipeline.cs:110-180` vide les renderers séparément, puis exécute le crochet après les opaques et avant la transparence commune ([ADR-0339](../decisions/0339-composite-the-editor-ground-grid-before-mesh-transparency.md)).
- Le statique instancie et classe des `RenderItem`, avec certains lots dessinés avant `ForwardRenderPipeline.Render` (`CasaEngine/Framework/Application/Components/StaticMeshRendererComponent.cs:453-551`). `CasaEngine/Framework/Rendering/ForwardRenderPipeline.cs:26-33` ordonne les passes statiques `Shadow`, `SceneDepth`, `Sky`, `Opaque`, `Transparent`. `CasaEngine/Framework/Rendering/SkyBackgroundViewPipeline.cs:27-54` présente aussi un ciel avant le pipeline qu'il enveloppe. Une nouvelle couche ne doit ni tomber après les lots opaques ni être recouverte par un ciel exécuté tard.
- `CasaEngine/Framework/Application/Components/SkinnedMeshRendererComponent.cs:334-382,654-736,859-863` : les masques et opaques écrivent la profondeur dans la passe couleur standard, les mélanges lisent la profondeur (`DepthRead`) ; `NearestLayer` et le fondu implicite peuvent écrire une profondeur avant la couleur. La profondeur de scène séparée exclut déjà les mélanges (`:512-576`). `CasaEngine/Framework/Materials/Runtime/StaticEffectMaterial.cs:30-38` : l'effet statique utilise la file transparente et `DepthRead`.
- `CasaEngine/Framework/Scene/Entities/Components/StaticModelSubMeshComponent.cs:78-100` : un sous-maillage généré retrouve le modèle statique propriétaire à la soumission. `CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs:458-490,541-549` soumet le modèle et lit la configuration. `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:936,988` écrit les deux types ; la vue statique ajoute une section de propriétés générique (`CasaEngine.Editor/Controls/ComponentEditors/StaticModelComponentEditor.cs:32-37`), et `CasaEngine.Editor/Controls/ComponentEditors/ComponentEditorRegistry.cs:12-18` fournit le repli `SceneComponent` pour le modèle à squelette.
- `CasaEngine/Framework/Scene/Entities/Components/PerspectiveCameraComponent.cs:126` : la projection utilise la plage de profondeur de la caméra ; changer l'état du tampon ne change pas le clipping.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Écrire un plan et une ADR génériques ; ne pas lancer le chantier. |
| D2 | Couche opt-in commune aux modèles statiques et à squelette ; le fond est dessiné avant les modèles normaux et ne les occlut pas. Les effets conservent le test de profondeur existant contre les acteurs. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/background-layer`**, créée depuis `main`. Ne jamais committer sur `main`. Ne rien lancer sans résolution de O1, approbation des choix et ordre de lancement explicite.
- **Une seule tâche à la fois**, dans l'ordre ci-dessous. Passer de `⏳` à `🚧` au départ, puis à `✅`, `🧪` ou `⚠️` après validation, avec une courte note ; intégrer cette mise à jour au commit de la tâche. Ne jamais laisser de tâche en `🚧` en fin de session.
- **Un commit par tâche**, atomique et compilable, en anglais au format `type(area): summary`. Indexer fichier par fichier, jamais `git add -A` ni `git add .` ; ne pas indexer les modifications préexistantes de l'auteur. Vérifier le diff et le message avant chaque commit. Ne pousser ni fusionner.
- **Ne rien inventer.** Si un comportement nécessaire ou une décision manque, passer la tâche en `⚠️`, poser la question dans « Points ouverts » et s'arrêter. Si le build, le GPU réel ou la recette requise manque, laisser `🧪` et noter ce qui manque.
- **Build obligatoire** (`dotnet build CasaEngine.MonoGame.sln` ou `dotnet build CasaEngine.Editor.MonoGame.sln` selon le périmètre) et tests `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` selon le périmètre. Lancer le sample avant clôture. Ce plan en français ; code, messages de commit, documentation technique et ADR en anglais.
- Rappel moteur : pas d'allocation en régime établi, de LINQ ni de closure dans les chemins chauds ; restaurer les états GPU temporaires ; séparation runtime/éditeur et sérialisation additive.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : validé et committé.
- ⚠️ Blocked : erreur non résolue ou décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln`, `dotnet build CasaEngine.Editor.MonoGame.sln` et `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : succès ; les cas GPU de T1.1 doivent avoir tourné sur un vrai périphérique, pas simplement être sautés.
- Ouvrir la démo **Background Layer** via `CASAENGINE_START_DEMO` (voir [workflow des démos et compteurs](../engine/render-stats-demo-workflow.md)). Comparer `Default` et `Background` à caméra fixe, puis changer de vue. Vérifier dans l'éditeur le champ, l'annulation, la sauvegarde, la réouverture et le Play.
- Avant/après sur la même machine, mêmes scène, réglages et résolution : en Release, 120 images d'échauffement puis 600 mesurées par cas, sans synchronisation verticale. Relever les octets alloués sur le fil de rendu, le CPU du flush (médiane/p95), `DrawCalls` et `StateChanges`, pour une vue sans fond et pour la démo avec fond. Exigences : aucun octet supplémentaire en régime établi, compteurs inchangés sans fond, aucune cible ni passe de profondeur supplémentaire avec fond, chaque primitive de fond dessinée une seule fois en couleur (hors passes propres au matériau). Documenter le coût du tri et des changements d'état ; isoler toute régression CPU reproductible de la vue sans fond avant clôture.

---

## Phase 0 — Données des composants

### ⏳ T0.1 — Persister le choix sans modifier le modèle partagé

- Rôle : Executor. Modèle : Copilot `gpt-6.1-terra`.
- Objectif : fournir la donnée de couche, sans changer l'ordre de rendu dans cette tâche.
- Fichiers : `CasaEngine/Framework/Scene/Entities/Components/StaticModelComponent.cs`, `CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs`, nouveau type de couche dans `CasaEngine/Framework/Rendering/Models/`, `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs`, tests ciblés dans `CasaEngine.Tests/Scene/` et `CasaEngine.Tests/EditorServices/`.
- Étapes :
  1. Ajouter le choix proposé `RenderLayer` (`Default`, `Background`) sur les deux composants. Le recopier au clonage et l'enregistrer comme `"render_layer": "background"` dans les données du composant `.world`/`.entity`. Absence = `Default` ; omettre la clé pour `Default`. Ne pas modifier le `.model`, le `.staticModel`, le glTF ni le matériau partagé.
  2. Reconnaître explicitement les valeurs prévues (`default`, `background`), refuser ou signaler une valeur non reconnue selon la convention de chargement applicable, avec contexte de l'asset/composant ; ne pas la convertir silencieusement en `Default`.
- Validation : essais de lecture ancienne sans clé, de lecture et réécriture `Background` → `Default`, d'aller-retour et de clonage sur les deux types, et d'entrée invalide. Deux instances du même modèle peuvent conserver des couches différentes. Build éditeur et tests ciblés.
- Commit : `feat(rendering): persist mesh render layers`

## Phase 1 — Composition par vue

### ⏳ T1.1 — Dessiner le fond avant les opaques sans alimenter la profondeur

- Rôle : Advanced Executor. Modèle : Copilot `gpt-6.2-sol`.
- Objectif : garantir l'ordre entre modèles des deux familles, avec état GPU local et sans changer le rendu par défaut.
- Fichiers : `CasaEngine/Framework/Scene/Entities/Components/StaticModelSubMeshComponent.cs`, `CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs`, `CasaEngine/Framework/Application/Components/StaticMeshRendererComponent.cs`, `CasaEngine/Framework/Application/Components/SkinnedMeshRendererComponent.cs`, `CasaEngine/Framework/Rendering/DefaultViewPipeline.cs`, `CasaEngine/Framework/Rendering/ForwardRenderPipeline.cs`, `CasaEngine/Framework/Rendering/Draw/`, `CasaEngine.Tests/Rendering/`, `CasaEngine.Tests/Editor/GridCompositingGpuTests.cs` si extension nécessaire.
- Étapes :
  1. Propager la couche à la soumission des deux familles ; les sous-maillages générés lisent la couche du propriétaire, sans copie périmée après édition. Conserver les surcharges existantes et leur comportement par défaut. Ne pas surcharger `MaterialBase.Queue` : les deux files couleur ont une autre responsabilité (matériaux et mélange).
  2. Collecter les soumissions de fond des deux familles pour la vue avant le moindre draw couleur de maillage normal, y compris les instances statiques. Conserver les fonds d'image/vidéo et le ciel sous la couche de fond en maillage ; sur cette voie, exécuter le `SkyPass` existant s'il est applicable avant cette couche, une seule fois. L'ordre couleur devient : fond de vue/ciel → maillages `Background` → opaques/masques normaux → crochet ADR-0339 → transparence/overlay des maillages normaux ; autres renderers, phases HDR et UI gardent leur placement prévu. Aucun changement de l'ordre hérité quand la couche est vide. Un flush direct d'une seule famille honore la même règle localement ; ne pas promettre l'ordre global à un pipeline personnalisé qui court-circuite la coordination par vue.
  3. Proposer `DepthStencilState.None` **sur le fond seulement** : lire un Z vide ne donne pas d'auto-occlusion, et lire le Z ou le stencil hérité d'une autre passe n'est pas souhaité. Conserver projection, frustum, rasterizer, matériaux, couverture alpha et opérations de mélange. Trier les soumissions de fond de l'arrière vers l'avant à la profondeur du centre de la primitive dans la vue, avec départage stable par ordre de soumission/primitive ; réutiliser le calcul et les conventions de la file de transparence lorsque possible. C'est un tri par primitive soumise, pas par triangle ni par pixel : deux surfaces de fond qui s'interpénètrent peuvent se superposer différemment du rendu normal.
  4. Ne pas soumettre le fond à la transparence normale, à la prépasse `SceneDepth` (sinon occlusion indirecte pour ses lecteurs), ni au chemin `NearestLayer`, explicite ou issu d'un fondu. Le proposé ne projette ni ne reçoit d'ombres dynamiques d'atlas ; éclairage ordinaire et ombres déjà incluses dans les matériaux restent possibles. Distinguer les ombres projetées par des disques soustractifs normaux : elles assombrissent la couleur déjà dessinée et gardent leur `DepthRead`, sans ordre spécial ni changement de biais. Vérifier qu'un atlas de la vue précédente n'est jamais lu pour le fond et que les chemins d'ombres normaux, y compris les casters à squelette retenus, restent inchangés.
  5. Réutiliser les buffers par vue et les caches d'état ; aucune mutation d'un matériau partagé ni effacement du Z de scène. Exclure les soumissions de fond des lots normaux (ne pas les regrouper si cela casse le tri). Restaurer l'état GPU et nettoyer les files même sur erreur. Ne pas modifier le plan proche/lointain ni le biais pour faire passer un fragment.
- Validation : écrire les cas GPU d'abord et conserver le rouge obtenu en exécutant le rendu sans traitement de la couche, avec le même montage et la même caméra :
  1. Deux configurations croisées (fond statique/acteur à squelette et inverse), avec permutation des deux renderers. Échantillon derrière le fond mais hors acteur : l'effet additif doit s'ajouter et le disque soustractif doit assombrir le fond ; ils sont rejetés dans le témoin `Default`. Échantillon derrière l'acteur : l'effet et le disque restent bloqués ; échantillon devant l'acteur : l'effet est visible. Un morceau d'acteur plus éloigné que le fond reste visible. Ajouter un témoin d'une texture masquée et de deux fonds superposés, dont un mélangé, pour vérifier la couverture, l'ordre et sa stabilité.
  2. Une primitive de fond à squelette avec `NearestLayer` (et le cas du fondu implicite) ne laisse pas de profondeur derrière elle ; le même premier plan conserve les résultats des cas existants avec et sans `NearestLayer`. Vérifier l'absence dans la cible `SceneDepth`, la conservation de la contribution des modèles normaux à l'atlas d'ombres, le crochet de grille derrière/devant une transparence, et une vue avec ciel sous le fond. Vérifier un rendu direct, une vue tamponnée et deux vues successives, l'état restauré après le fond et l'absence de fuite de soumissions entre vues.
  3. En éloignant ou rapprochant la géométrie au-delà des plans de la caméra, le fond reste clippé comme un modèle normal. Vérifier les couleurs de référence en `Legacy` et l'ordre dans `LinearHdr`. Exécuter les tests ciblés, puis les builds et la suite de la validation globale ; consigner les pixels attendus et observés.
- Commit : `feat(rendering): composite depthless background meshes before scene geometry`

## Phase 2 — Édition et validation

### ⏳ T2.1 — Rendre la couche éditable

- Rôle : Executor. Modèle : Copilot `gpt-6.1-terra`.
- Objectif : exposer `Render Layer` (`Default` / `Background`) dans l'inspecteur des deux modèles, avec effet immédiat.
- Fichiers : `CasaEngine.Editor/Controls/ComponentEditors/`, `CasaEngine.Tests/Editor/Inspector/` si le chemin testé existe, `docs/engine/materials-workflow.md`.
- Étapes : réutiliser l'éditeur d'enum et l'historique de l'inspecteur ; ne pas exposer un second champ sur les sous-maillages générés. Documenter en anglais le JSON, les effets sur le Z, le tri, les ombres et la portée du réglage par instance.
- Validation : édition sur les deux modèles, annulation/rétablissement et retour à `Default`, sauvegarde/réouverture et Play. Le viewport change sans réimporter le modèle. Build éditeur et tests ciblés.
- Commit : `feat(editor): expose mesh render layer in the inspector`

### ⏳ T2.2 — Ajouter la démo comparative

- Rôle : Executor. Modèle : Copilot `gpt-6.1-terra`.
- Objectif : montrer l'effet de la couche à caméra fixe, avec des objets génériques et sans assets externes.
- Fichiers : nouveau sample dans `CasaEngine.Demos/Demos/`, `CasaEngine.Demos/DemosGame.cs`.
- Étapes : ajouter une dalle de fond et un acteur, deux effets maillés placés de part et d'autre de l'acteur dont un disque soustractif, et un basculement `Default` / `Background` limité à la dalle. Rendre visible à la fois le fragment qui traverse le fond et le fragment qui reste masqué par l'acteur.
- Validation : construire et lancer la démo ; noter les résultats des deux modes, et relever les mesures de la validation globale. Laisser `🧪` si la recette visuelle attend l'auteur.
- Commit : `test(demos): add a background layer comparison scene`

### ⏳ T2.3 — Vérifier indépendamment le rendu et la compatibilité

- Rôle : Verifier. Modèle : Claude Opus.
- Objectif : comparer à la base et contrôler que la feature ne dépend pas de l'ordre des renderers ni d'un réglage particulier de caméra.
- Sources : diff du chantier, cas rouges/verts, démo et [ADR-0340](../decisions/0340-background-mesh-render-layer.md).
- Étapes : relire les chemins de profondeur et d'ombres, rejouer les témoins GPU et la démo, vérifier les mesures et la compatibilité des assets sans clé ; consigner les constats et toute recette encore manquante. Ne pas accepter l'ADR ni intégrer la branche au nom de l'auteur.
- Validation : preuves de la validation globale, y compris ancien comportement sans opt-in et comparaison graphique avec l'éditeur.
- Commit : `docs(tasks): record background layer verification`

---

## Points ouverts

| Réf | Sujet et recommandation à approuver | Tâches concernées |
|---|---|---|
| O1 | Confirmer la base réelle vu l'écart de pointeur. Recommandé : approuver explicitement le `main` local `0a5d659dc` (contient ADR-0339), puis traiter l'intégration séparément. Ne pas partir du pointeur `f3f5a777e` ni changer de base sans arbitrage. | Toutes |
| O2 | Mettre le choix sur le matériau, le modèle importé ou le composant ? Recommandé : un champ `render_layer` par composant, persisté avec l'asset d'entité/monde ; deux instances du même modèle peuvent avoir des couches différentes. Pas de valeur héritée ni de second champ. | T0.1, T2.1 |
| O3 | Comment composer plusieurs fonds ? Recommandé : ni test ni écriture Z (`None`), tri déterministe par primitive de l'arrière vers l'avant, couverture et mélange conservés ; accepter la limite de l'interpénétration et désactiver toutes les variantes `NearestLayer` pour le fond. Une exigence d'auto-occlusion par pixel demanderait un autre plan. | T1.1, T2.2 |
| O4 | Que faire des ombres d'atlas et de la profondeur de scène séparée ? Recommandé : exclure la couche des deux, sans réception d'ombre d'atlas ; conserver les disques soustractifs et autres VFX en couche normale avec leurs états actuels. | T1.1, T2.3 |

## Hors périmètre

- Changer le format des modèles ou des VFX, introduire une priorité entière éditable, reproduire un tri par triangle, créer un second tampon Z, modifier les plans caméra ou changer les règles d'ombres/teintes des modèles normaux.
- Migrer des mondes existants, adapter un pipeline de vue personnalisé, fusionner ou publier le chantier.
