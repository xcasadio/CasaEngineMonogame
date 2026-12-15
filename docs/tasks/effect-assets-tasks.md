# Plan agent IA — Assets d'effet visuel animés

Plan d'exécution d'un asset d'effet visuel : un effet (`.vfx`) compose des éléments (un maillage, un système de particules, les maillages de l'entité sur laquelle il joue), chacun avec des pistes de propriétés à clés en secondes ; une cutscene le joue sur une entité, un os ou une position, et il disparaît seul à sa fin.
La forme a été arbitrée avec l'auteur les 2026-12-14 et 2026-12-15 : **un asset d'effet, comme un système Niagara (Unreal) ou un graphe VFX (Unity)**, que l'éditeur ouvre, prévisualise et modifie, et que le jeu ne fait que déclencher. **Ce plan applique cette décision, il ne la rediscute pas.** Les choix P1 à P12 ci-dessous sont proposés par l'agent : l'auteur les confirme ou les change à l'approbation.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Statut : plan soumis à l'auteur le 2026-12-15, non approuvé. Aucun code avant son approbation et le signal de lancement (un plan approuvé ne vaut pas lancement).** ADR réservée : **ADR-0324**.

## Objectif

Un jeu décrit ses effets visuels en données, et l'éditeur les ouvre et les joue :

- un asset `.vfx` liste des éléments, chacun vivant d'un instant de début à un instant de fin, en secondes ;
- un élément est un maillage (modèle statique, mélange additif, alpha ou soustractif, sans éclairage), un système de particules (`.particle`), ou les maillages à squelette de l'entité sur laquelle l'effet joue ;
- chaque élément porte des pistes de propriétés à clés en secondes, en marches, en linéaire ou en cosinus : échelle, couleur, opacité, teinte de base, mélange, couches, visibilité ;
- un élément se place par une ancre : position, entité ou rôle avec un os facultatif, décalage, suivi ou lecture unique (les ancres des plans de caméra, ADR-0328) ;
- une action de cutscene `PlayEffect` joue l'effet ; sur une horloge du jeu (ADR-0304), l'effet avance au pas du directeur, sinon au temps du monde ;
- les particules gagnent ce que des effets courants demandent : une graine réglable, un retournement aléatoire par particule, un décalage vers la caméra, l'avance par un propriétaire.

Le plan livre le format, le runtime, la validation, l'édition dans l'éditeur (inspecteur de l'effet avec aperçu, action `PlayEffect` dans l'inspecteur des cutscenes), une démo et la documentation. Ce qu'il ne livre pas est dans « Hors périmètre ».

## État vérifié du dépôt (2026-12-15)

Lu sur `main` à `2dd0bc7e5`, base de cette branche.

- **Particules** (ADR-0228) : `ParticleEffectAsset` (`.particle`, JSON) liste des `ParticleEmitterDefinition` avec émission (débit, rafales à un temps normalisé), forme (point, cercle, boîte, sphère, cône), valeurs initiales en plages uniformes, simulation (espace local ou monde, gravité, courbes sur la vie : taille, alpha, vitesse, gradient de couleur), rendu (texture, planche animée `Flipbook` avec images par seconde ou courbe, mélange `Alpha`, `Additive` ou `Multiply`, tri, profondeur) (`CasaEngine/Framework/Particles/Authoring/ParticleEmitterDefinition.cs`). `FloatCurve` est linéaire, clés en temps normalisé `[0,1]` (`Authoring/FloatCurve.cs`).
- **Aléa des particules** : `ParticleRandom` (xorshift32) ; `ParticleRuntimeInstance(asset, uint randomSeed = 1u)` ; `ParticleSystemComponent` construit toujours l'instance avec la graine par défaut (`ParticleSystemComponent.cs:280`), l'asset n'a pas de champ de graine. Aucun retournement aléatoire par particule (seule la planche animée existe).
- **Temps des particules** : `ParticleSystemComponent.Update(float elapsedTime)` avance l'instance au temps du monde (`ParticleSystemComponent.cs:213`) ; `ParticleRuntimeInstance.AdvancePlayback(float)` existe (`ParticleRuntimeInstance.cs:190`). Rien ne relie une instance au pas d'un directeur.
- **Rendu des particules** : billboards face caméra (`ParticleRendererComponent`), sans décalage vers la caméra.
- **Modèles à squelette** : `SkinnedMeshComponent` a, au runtime seulement et non sérialisés, `TintColor`, `BaseTintColor`, `BaseTintAmount`, `BlendModeOverride` (`Alpha`, `Additive`, `Subtractive`), `Opacity`, `BlendLayering` (`SkinnedMeshComponent.cs:107-179`, ADR-0295, ADR-0296, ADR-0316). `FadeEntity` anime `Opacity` et restaure le mélange à la fin d'un fondu à 1 (ADR-0319).
- **Modèles statiques** : `StaticModelComponent` garde les couleurs de sommet du glTF (ADR-0299) ; il a des surcharges de matériau par emplacement et un `MaterialPropertyBlock` par sous-maillage (`StaticModelSubMeshComponent.cs:32-57`) ; aucune teinte, opacité ou mélange par instance. Le lecteur glTF statique ne lit pas de mode `blend_mode` (lu seulement par `GltfRiggedMaterialReader`). Non vérifié : qu'un `MaterialAsset` additif garde les couleurs de sommet et l'absence d'éclairage.
- **Courbes** : aucun asset de courbe ni piste de propriété générique (les « property curves » sont reportées par ADR-0141 et ADR-0314). Les clés existantes sont celles des squelettes, des morphs, des animations 2D (marches seules), des pistes caméra (ADR-0321) et des courbes de particules.
- **Cutscenes** : aucune action ne fait apparaître ou disparaître une entité, ni ne joue des particules (`CutsceneActionTypes.cs`). Les ancres de `CameraShot` (position, cible ou rôle avec os, centre de plusieurs cibles, décalage en axes du monde, suivi ou lecture unique, paramètres de lecture `offset_scale`, `offset_turn_degrees`, `offset_add`) et la lecture d'un os par l'aide commune existent (ADR-0328). Un directeur à horloge du jeu pose les plans et pistes caméra dans `Step()` après les coroutines (ADR-0325, ADR-0328).
- **Entités** : `World.SpawnEntity<T>(Guid)` clone un asset d'entité et l'ajoute (`World.cs:385`), `Entity.Destroy()` le retire.
- **Éditeur** : inspecteurs dans `CasaEngine.Editor/Controls/` (particules avec aperçu, ADR-0307 ; cutscenes ; matériaux ; sprites…), aucun pour un effet composé ni pour les `.fx`.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Un asset d'effet visuel éditable et prévisualisable, joué par le jeu sans constantes dans son code (réponse de l'auteur, 2026-12-14 : « Asset d'effet »). |
| D2 | Premiers usages : un fondu coloré image par image d'une entité à squelette jusqu'à sa disparition ; un maillage qui grandit et s'éteint en mélange additif ; un maillage texturé, une planche d'impact et des étincelles aléatoires, sur une horloge du jeu (réponse de l'auteur, 2026-12-15). |
| D3 | L'inspecteur et l'aperçu des `.fx` ne font pas partie de ce plan : tâche à part (réponse de l'auteur, 2026-12-15). |
| D4 | Acceptation des usages aléatoires par des lois chiffrées (valeurs par pas, instants, nombres, bornes), plus une revue visuelle de l'auteur, sans seuil de pixels (réponse de l'auteur, 2026-12-15). |
| D5 | Branche `chantier/effect-assets` depuis `main` à `2dd0bc7e5` ; ADR-0324 (numéro réservé). |

## Choix proposés (à confirmer par l'auteur)

| Réf | Choix proposé (a) | Autre choix (b) |
|---|---|---|
| P1 | Un asset `.vfx` (JSON, catalogué) : `duration_seconds`, `seed`, `parameters` (noms des paramètres de lecture qu'il lit, avec valeur par défaut), `elements` (liste ordonnée). | Un effet comme entité-modèle (prefab) plus une cutscene de pistes. |
| P2 | Types d'élément : `mesh` (modèle statique + matériau d'effet : `blend` `alpha`/`additive`/`subtractive`, `double_sided`, couleurs de sommet, sans éclairage) ; `particles` (un `.particle`) ; `bound_meshes` (les `SkinnedMeshComponent` de l'entité liée, ou d'une de ses entités enfants nommée par `child`, avec un filtre facultatif par nom de composant). | Un type de plus pour les sprites seuls (ici couverts par une particule unique à planche animée). |
| P3 | Un élément vit de `start_seconds` à `end_seconds` (défaut : la durée de l'effet). Un `mesh` ou `particles` est créé à son début et détruit à sa fin ; `bound_meshes` remet à sa fin les propriétés qu'il a touchées à leur valeur d'avant, sauf `keep_at_end: true`. | Rien n'est restauré. |
| P4 | Pistes : `scale` (nombre ou vecteur), `color` (multiplie la couleur, rgb), `opacity`, `tint_color` et `tint_amount` (teinte de base, ADR-0296), `blend`, `layering`, `visible`. Clés `{ "t": secondes, "v": valeur }`, interpolation par piste `step`, `linear` ou `ease` (demi-cosinus). Avant la première clé, la valeur de la première ; après la dernière, celle de la dernière. Une piste peut multiplier sa valeur par un paramètre de lecture (`scale_by`). | Courbes de Bézier à tangentes. |
| P5 | Temps : sur un directeur à horloge du jeu, le temps d'un effet vaut `pas / cadence` en double, et une clé à `k / cadence` est atteinte exactement au pas k ; sinon, le temps du monde. Les particules d'un effet avancent au même temps (P9). | Toujours le temps du monde. |
| P6 | Ancre d'un élément : la même que celle de `CameraShot` (ADR-0328 P2 et P11), même code de résolution ; un élément sans ancre prend celle de l'action. L'orientation d'un `mesh` est celle de son modèle, plus une `rotation_degrees` facultative en axes du monde. | Ancre propre aux effets. |
| P7 | Action de cutscene `PlayEffect` : `effect` (id d'asset), ancre (`entity` ou `$rôle`, `bone`, `offset`, `follow`), `wait` (défaut `true` : l'action finit à la fin de l'effet). Les paramètres de lecture de la cutscene (`Play(asset, roles, parameters)`) sont passés à l'effet ; un paramètre déclaré sans valeur prend son défaut. Le jeu peut aussi jouer un effet par une méthode publique du directeur (même ancre, mêmes paramètres), quand le choix de l'asset dépend d'une option du joueur. | Action seule, ou API seule. |
| P8 | Les effets vivants sont tenus par le directeur qui les a lancés et mis à jour dans la même phase que les plans caméra (horloge du jeu : `Step()` après les coroutines ; directeur du monde : après la mise à jour du monde). Arrêter ou finir la lecture arrête ses effets, détruit leurs éléments et restaure `bound_meshes`. | Effets indépendants de la lecture. |
| P9 | Particules : (1) un champ `seed` d'asset et une graine par instance (la graine de l'effet, plus l'index de l'élément) ; (2) un module `flip` : probabilité de retourner chaque particule en X et en Y, tirée à sa naissance ; (3) un `camera_offset` du rendu, en unités du monde, nombre ou paramètre de lecture, qui avance le billboard vers l'œil ; (4) un mode « avancé par son propriétaire » où le monde n'avance plus l'instance. Ajouts additifs : un `.particle` existant se lit et s'écrit à l'identique. | Les particules restent au temps du monde, sans ces ajouts. |
| P10 | Maillage d'effet : la teinte, l'opacité et le mélange par instance s'ajoutent à `StaticModelComponent`, au runtime, comme ADR-0295 pour les modèles à squelette, avec les couleurs de sommet et sans éclairage. Si le chemin des matériaux ne le permet pas sans changer son format, arrêt et question (règle « Arrêt avant T1.4 »). | Passer les maillages d'effet par le chemin des modèles à squelette. |
| P11 | Aléa : un effet est déterministe pour une graine ; le jeu peut passer la graine par le paramètre de lecture réservé `seed`. | Graine tirée à chaque lecture. |
| P12 | Pas d'allocation dans la mise à jour d'un effet vivant : éléments et pistes préparés à la lecture, listes gardées avec `Clear()`. | — |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/effect-assets`**, depuis `main` à `2dd0bc7e5`. Si `main` diffère de ce commit au lancement, s'arrêter et demander la base à l'auteur. Ne jamais committer sur `main`.
- **Arrêt avant T1.4.** Lire de bout en bout le chemin des matériaux des modèles statiques (compilateur de matériaux, effet de rendu, `MaterialPropertyBlock`) et écrire sous T1.4 comment P10 s'y fait. S'il faut changer un format sérialisé ou le shader commun des modèles statiques au-delà d'un ajout, ⚠️ et question à l'auteur.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt ou vient d'une réponse de l'auteur. Sinon : ⚠️ Blocked, question dans « Points ouverts », arrêt.
- **Build** `dotnet build CasaEngine.MonoGame.sln` (et `CasaEngine.Editor.MonoGame.sln` pour l'éditeur) avant tout ✅ ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : la suite entière passe à chaque commit. Une tâche qui ajoute un type d'action ou d'asset l'inscrit aussitôt là où les tests de garde de l'éditeur l'exigent (catalogue, résumé, propriétés), comme T1.2 du plan des plans de caméra.
- **Ne jamais indexer** les modifications préexistantes : `git add` fichier par fichier.
- **Langue** : ce plan en français ; code, commits, docs de `docs/` et ADR en anglais.
- Chemins chauds : mise à jour des effets, des pistes et des particules sans allocation, LINQ ni closure ; état GPU restauré.

## Légende des statuts

- ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous les tests passent, dont ceux des effets.
- Un `.particle` et une cutscene existants se lisent et s'écrivent à l'identique (tests d'aller-retour).
- Démo `EffectAssetDemo` sur une horloge du jeu à 15 pas par seconde : (1) un personnage à squelette prend une teinte rouge qui change à chaque pas pendant 14 pas puis disparaît ; (2) un maillage additif à couleurs de sommet grandit de 0 à 3 fois sa taille en 14 pas en s'éteignant ; (3) un maillage texturé grandit et pâlit, une planche d'impact joue 5 images de 2 pas, et une étincelle naît à chaque pas du pas 2 au pas 15, vit 8 pas et se retourne au hasard ; deux lectures de même graine donnent les mêmes étincelles. Le journal donne les valeurs par pas.
- L'inspecteur d'effet ouvre les trois effets de la démo, les modifie avec annulation et les prévisualise.

---

## Phase 0 — Décision

### ⏳ T0.1 — ADR-0324 et index

- Objectif : écrire l'ADR-0324 (`Proposed`) avec D1 à D5 et les choix confirmés, et inscrire ce plan au tableau de `docs/tasks/README.md`.
- Fichiers : `docs/decisions/0324-visual-effect-assets.md`, `docs/decisions/README.md`, `docs/tasks/README.md`, ce plan.
- Validation : relecture ; `bash Tools/check-docs.sh --strict`.
- Commit : `docs(decisions): propose ADR-0324, visual effect assets`

## Phase 1 — Format et runtime

### ⏳ T1.1 — Pistes de propriétés (logique pure)

- Objectif : un type de piste à clés en secondes (nombre, vecteur, couleur, booléen, énumération), avec `step`, `linear` et `ease`, et l'évaluation exacte de P5 sur une horloge en pas.
- Fichiers : `CasaEngine/Framework/Effects/EffectTrack.cs` (nouveau), `CasaEngine.Tests/Effects/EffectTrackTests.cs` (nouveau).
- Validation : tests (avant la première clé, après la dernière, clé atteinte au pas exact, marches, linéaire, cosinus, multiplicateur `scale_by`).
- Commit : `feat(effects): add keyed property tracks`

### ⏳ T1.2 — Asset `.vfx` : données, sérialisation, validation, catalogue

- Objectif : `VisualEffectAsset` (P1 à P4, P6), lu et écrit en JSON de façon additive (valeurs par défaut non écrites), validé avec des erreurs nommées par chemin, catalogué et chargé comme les autres assets.
- Fichiers : `CasaEngine/Framework/Effects/VisualEffectAsset.cs`, `.../Serialization/VisualEffectAssetJsonSerializer.cs`, `.../VisualEffectValidator.cs` (nouveaux), l'inscription du type d'asset (registre des chargeurs, catalogue), `CasaEngine.Tests/Effects/VisualEffectAssetSerializationTests.cs`.
- Validation : aller-retour JSON ; erreurs nommées (élément sans source, piste vide, clé hors de la durée, interpolation inconnue, paramètre non déclaré, nombre non fini).
- Commit : `feat(effects): add the visual effect asset, serializer and validator`

### ⏳ T1.3 — Particules : graine, retournement, décalage vers la caméra, avance par le propriétaire

- Objectif : P9, en ajouts additifs au format `.particle` et à l'inspecteur de particules.
- Fichiers : `CasaEngine/Framework/Particles/...` (définition, sérialiseur, runtime, `ParticleSystemComponent`, `ParticleRendererComponent`), `CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.cs`, tests des particules.
- Validation : un `.particle` existant relu et réécrit à l'identique ; même graine, mêmes particules ; probabilité 0 et 1 du retournement ; décalage vers la caméra mesuré sur la position dessinée ; une instance avancée par son propriétaire n'avance pas avec le monde.
- Commit : `feat(particles): add a seed, random flips, a camera offset and owner-driven playback`

### ⏳ T1.4 — Maillage d'effet : teinte, opacité et mélange par instance des modèles statiques

- Objectif : P10. Avant le code, la note de la règle « Arrêt avant T1.4 ».
- Fichiers : selon la note ; `StaticModelComponent` ou ses sous-maillages, le chemin de dessin des modèles statiques, tests de rendu existants du même type.
- Validation : tests (mélange additif et soustractif choisis, couleurs de sommet gardées, opacité, état GPU restauré) ; une capture de la démo.
- Commit : `feat(rendering): let a static model take a tint, an opacity and a blend mode at run time`

### ⏳ T1.5 — Effets vivants et action `PlayEffect`

- Objectif : jouer un `.vfx` (P3, P5 à P8, P11, P12) : création des éléments, ancres, pistes appliquées à chaque pas ou à chaque mise à jour, particules avancées au temps de l'effet, destruction et restauration à la fin ; action `PlayEffect` (données, sérialisation, validation, coroutine) et son inscription minimale dans l'éditeur.
- Fichiers : `CasaEngine/Framework/Effects/VisualEffectRuntime.cs` (nouveau), `CasaEngine/Framework/Cutscenes/` (types d'action, données, sérialiseur, validateur, fabrique, directeur et sa méthode publique de lecture d'un effet), l'inscription minimale dans `CasaEngine.EditorServices/Cutscenes/`, `CasaEngine.Tests/Effects/VisualEffectRuntimeTests.cs`.
- Validation : tests sur horloge du jeu en pas exacts : valeurs des pistes par pas ; `bound_meshes` restauré, ou gardé avec `keep_at_end` ; `visible` ; éléments créés et détruits aux bons pas ; ancre sur un os suivi ou lue une fois ; `child` et filtre par nom ; lecture par la méthode publique du directeur ; paramètres de lecture et défauts ; graine passée par la lecture ; même graine, mêmes étincelles ; arrêt de la lecture ; aucune allocation dans la mise à jour.
- Commit : `feat(effects): play visual effects from cutscenes`

## Phase 2 — Édition, démo, documentation

### ⏳ T2.1 — Inspecteur d'effet et aperçu

- Objectif : ouvrir un `.vfx`, éditer ses éléments, ses pistes et ses clés avec l'historique de l'éditeur, le prévisualiser dans une vue avec lecture, pause, pas à pas et choix de la cadence ; lignes de `PlayEffect` dans l'inspecteur des cutscenes.
- Fichiers : `CasaEngine.Editor/Controls/VisualEffectAssetInspectorPanel.cs` (nouveau) et son inscription, `CasaEngine.EditorServices/Cutscenes/` (lignes de `PlayEffect`), tests d'édition existants du même type.
- Validation : build de l'éditeur ; tests ; ouverture des effets de la démo.
- Commit : `feat(editor): edit and preview visual effect assets`

### ⏳ T2.2 — Démo

- Objectif : `EffectAssetDemo` (scénario de la validation globale), avec des assets construits par le code de la démo et écrits en `.vfx`.
- Fichiers : `CasaEngine.Demos/Demos/EffectAssetDemo.cs` (nouveau) et son inscription, `docs/engine/demos-check-notes.md`.
- Validation : lancement avec capture ; 🧪 jusqu'à la vue de l'auteur.
- Commit : `feat(demos): add the visual effect asset demo`

### ⏳ T2.3 — Documentation

- Objectif : document des effets dans `docs/engine/` (format, exemples, limites), mise à jour de la documentation des particules et des cutscenes, ADR-0324.
- Validation : `bash Tools/check-docs.sh --strict`.
- Commit : `docs(effects): document visual effect assets`

### ⏳ T2.4 — Vérification indépendante et recette

- Objectif : un vérificateur indépendant rejoue la validation globale (CONFIRMED attendu), puis recette de l'auteur sur la démo et l'inspecteur.
- Validation : verdict écrit sous la tâche ; 🧪 jusqu'à la recette.
- Commit : `docs(plan): record the visual effect verification`

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Inspecteur et aperçu des `.fx` : hors de ce plan (D3). | tâche à part |
| O2 | Mélange soustractif des particules (aujourd'hui `Alpha`, `Additive`, `Multiply`) : à ajouter seulement si un usage le demande. | — |
| O3 | Pistes à tangentes (Bézier) : non prévues (P4). | — |

## Hors périmètre

- L'inspecteur et l'aperçu des `.fx` (D3).
- Des particules sur le GPU, des collisions de particules, des sous-émetteurs.
- Un graphe de nœuds : l'effet est une liste d'éléments et de pistes.
- Le son dans l'effet : il reste joué par `PlaySound` ou par le jeu.
- Changer le rendu des particules hors des ajouts de P9.
