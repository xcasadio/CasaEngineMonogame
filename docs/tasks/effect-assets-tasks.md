# Plan agent IA — Assets d'effet visuel animés

Plan d'exécution d'un asset d'effet visuel : un effet (`.vfx`) compose des éléments (un maillage, un système de particules, les maillages de l'entité sur laquelle il joue), chacun avec des pistes de propriétés à clés en secondes ; une cutscene le joue sur une entité, un os ou une position, et il disparaît seul à sa fin.
La forme a été arbitrée avec l'auteur les 2026-12-14 et 2026-12-15 : **un asset d'effet, comme un système Niagara (Unreal) ou un graphe VFX (Unity)**, que l'éditeur ouvre, prévisualise et modifie, et que le jeu ne fait que déclencher. **Ce plan applique cette décision, il ne la rediscute pas.** Les choix P1 à P12 ci-dessous ont été confirmés par l'auteur le 2026-12-15.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Statut : approuvé et lancé par l'auteur le 2026-12-15 (« Approuvé et continue en autonomie »), avec P1 à P12 tels que proposés (choix (a)).** ADR : **ADR-0324**.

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

## Choix confirmés par l'auteur (2026-12-15)

| Réf | Choix proposé (a) | Autre choix (b) |
|---|---|---|
| P1 | Un asset `.vfx` (JSON, catalogué) : `duration_seconds`, `seed`, `parameters` (noms des paramètres de lecture qu'il lit, avec valeur par défaut), `elements` (liste ordonnée). | Un effet comme entité-modèle (prefab) plus une cutscene de pistes. |
| P2 | Types d'élément : `mesh` (modèle statique + matériau d'effet : `blend` `alpha`/`additive`/`subtractive`, `double_sided`, couleurs de sommet, sans éclairage) ; `particles` (un `.particle`) ; `bound_meshes` (les `SkinnedMeshComponent` portés par l'entité que nomme son `target`, une entité ou un `$rôle`, sans ceux de ses enfants, avec un filtre facultatif par nom de composant ; sa piste `visible` règle la visibilité de cette entité, enfants compris). | Un type de plus pour les sprites seuls (ici couverts par une particule unique à planche animée). |
| P3 | Un élément vit de `start_seconds` inclus à `end_seconds` exclu (défaut : la durée de l'effet), et l'effet de 0 inclus à sa durée exclue : sur une horloge en pas, un élément de `a/c` à `b/c` est vivant aux pas a à b − 1, et une clé posée à `end_seconds` n'est jamais appliquée. Un `mesh` ou `particles` est créé à la lecture de l'effet, inactif et caché, activé à son début, et détruit à sa fin ou à la fin de l'effet ; la durée de l'effet couvre la vie de ses particules ; `bound_meshes` remet à sa fin les propriétés qu'il a touchées à leur valeur d'avant, sauf `keep_at_end: true`. | Rien n'est restauré. |
| P4 | Pistes : `scale` (nombre ou vecteur), `color` (multiplie la couleur, rgb), `opacity`, `tint_color` et `tint_amount` (teinte de base, ADR-0296), `blend`, `layering`, `visible`. Clés `{ "t": secondes, "v": valeur }`, interpolation par piste `step`, `linear` ou `ease` (demi-cosinus). Avant la première clé, la valeur de la première ; après la dernière, celle de la dernière. Une piste peut multiplier sa valeur par un paramètre de lecture (`scale_by`), puis la borner (`min`, `max` facultatifs, appliqués après `scale_by`). | Courbes de Bézier à tangentes. |
| P5 | Temps : sur un directeur à horloge du jeu, l'effet compte ses pas entiers depuis sa lecture ; à la lecture il applique aussitôt sa valeur au temps 0 (pas 0), puis chaque `Step()` du directeur avance d'un pas, quel que soit l'ordre des directeurs dans le pas du jeu. Un effet lancé pendant un `Step()` du même directeur (depuis une coroutine ou un gestionnaire d'évènement) n'est pas avancé par ce `Step()` : il montre le pas 0 après lui, le pas 1 après le suivant. Son temps vaut `pas / cadence` en double, et une clé ou un instant à `k / cadence` est atteint exactement au pas k (instant arrondi au pas le plus proche quand il en est à moins de 1e-6 s). Sinon, le temps du monde. Les particules d'un effet avancent au même compte de pas (P9). | Toujours le temps du monde. |
| P6 | Ancre d'un élément : la même que celle de `CameraShot` (ADR-0328 P2 et P11), même code de résolution ; un élément sans ancre prend celle de l'action. L'orientation d'un `mesh` est celle de son modèle, plus une `rotation_degrees` facultative en axes du monde. | Ancre propre aux effets. |
| P7 | Action de cutscene `PlayEffect` : `effect` (id d'asset), ancre (`entity` ou `$rôle`, `bone`, `offset`, `follow`), `wait` (défaut `true` : l'action finit à la fin de l'effet). Les paramètres de lecture de la cutscene (`Play(asset, roles, parameters)`) sont passés à l'effet ; un paramètre déclaré sans valeur prend son défaut. Le jeu peut aussi jouer un effet par une méthode publique du directeur (`PlayEffect(asset, anchor, roles, parameters)`, rendant un identifiant), quand le choix de l'asset dépend d'une option du joueur ; et l'arrêter (`StopEffect(id)`, `StopEffects()`). | Action seule, ou API seule. |
| P8 | Les effets vivants sont tenus par le directeur et mis à jour dans la même phase que les plans caméra (horloge du jeu : `Step()` après les coroutines ; directeur du monde : après la mise à jour du monde). Un effet lancé par l'action `PlayEffect` appartient à la lecture : finir ou arrêter la lecture l'arrête. Un effet lancé par la méthode publique est indépendant de la lecture : il avance à chaque `Step()` même quand le directeur ne joue rien, survit à un nouveau `Play()` et à la fin de la lecture, et ne s'arrête qu'à sa fin ou par `StopEffect`. Tout arrêt détruit les éléments et restaure `bound_meshes`, sauf les propriétés d'un élément marqué `keep_at_end`, gardées à la valeur atteinte. | Tout effet lié à la lecture. |
| P9 | Particules : (1) un champ `seed` d'asset et une graine par instance (la graine de l'effet, plus l'index de l'élément) ; (2) un module `flip` : probabilité de retourner chaque particule en X et en Y, tirée à sa naissance ; (3) un `camera_offset` du rendu, nombre en unités du monde (défaut 0), qui avance le billboard vers l'œil ; dans un effet, l'élément `particles` peut le remplacer par un paramètre de lecture (`camera_offset_parameter`) ; (4) un mode « avancé par son propriétaire » où le monde n'avance plus l'instance. Sur une horloge en pas, ce mode est exact au pas : le temps et l'âge sont des comptes de pas entiers convertis en `pas / cadence` en double ; un émetteur à débit r né au pas 0 fait naître au pas k `floor((k+1)·r/c) − floor(k·r/c)` particules tant que `k < durée·c` ; une rafale au temps t de l'émetteur part au pas `round(t·c)`, celle à t = 0 au pas 0, dès l'activation de l'élément ; une particule de vie L meurt au pas `round(L·c)` de son âge ; l'image d'une planche animée vaut `floor(âge·fps/c)` à 1e-9 près. Ajouts additifs : un `.particle` existant se lit et s'écrit à l'identique. | Les particules restent au temps du monde, sans ces ajouts. |
| P10 | Maillage d'effet : la teinte, l'opacité et le mélange par instance s'ajoutent à `StaticModelComponent`, au runtime, comme ADR-0295 pour les modèles à squelette, avec les couleurs de sommet et sans éclairage. Si le chemin des matériaux ne le permet pas sans changer son format, arrêt et question (règle « Arrêt avant T1.4 »). | Passer les maillages d'effet par le chemin des modèles à squelette. |
| P11 | Aléa : un effet est déterministe pour une graine ; le jeu peut passer la graine par le paramètre de lecture réservé `seed`. | Graine tirée à chaque lecture. |
| P12 | Pas d'allocation dans la mise à jour d'un effet vivant : éléments (entités, instances de particules) et pistes créés à la lecture de l'effet (P3), listes gardées avec `Clear()`. La lecture elle-même peut allouer. | — |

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

- **Retour arrière** : rien n'entre dans `main` sans l'auteur ; une tâche ratée s'annule par `git revert` de son commit sur la branche, ou la branche est abandonnée.

## Légende des statuts

- ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous les tests passent, dont ceux des effets.
- Un `.particle` et une cutscene existants se lisent et s'écrivent à l'identique (tests d'aller-retour).
- Démo `EffectAssetDemo` sur une horloge du jeu à 15 pas par seconde : (1) un personnage à squelette prend une teinte rouge qui change à chaque pas pendant 14 pas puis disparaît ; (2) un maillage additif à couleurs de sommet grandit de 0 à 3 fois sa taille en 14 pas en s'éteignant ; (3) un maillage texturé grandit et pâlit, une planche d'impact joue 5 images de 2 pas, et une étincelle naît à chaque pas du pas 2 au pas 15, vit 8 pas et se retourne au hasard ; deux lectures de même graine donnent les mêmes étincelles. Le journal donne les valeurs par pas. Les lois exactes au pas sont prouvées par les tests nommés de T1.3 et T1.5, pas par la démo.
- L'inspecteur d'effet ouvre les trois effets de la démo, les modifie avec annulation et les prévisualise.

---

## Phase 0 — Décision

### ✅ T0.1 — ADR-0324 et index

- Objectif : écrire l'ADR-0324 (`Proposed`) avec D1 à D5 et les choix confirmés, et inscrire ce plan au tableau de `docs/tasks/README.md`.
- Fichiers : `docs/decisions/0324-visual-effect-assets.md`, `docs/decisions/README.md`, `docs/tasks/README.md`, ce plan.
- Validation : relecture ; `bash Tools/check-docs.sh --strict`.
- Commit : `docs(decisions): propose ADR-0324, visual effect assets`
- Validation faite (2026-12-15) : ADR-0324 écrit (`Proposed`, D1 à D5 et P1 à P12, alternatives rejetées, conséquences) et inscrit à `docs/decisions/README.md` ; le plan était déjà au tableau de `docs/tasks/README.md` ; `bash Tools/check-docs.sh --strict` : 0 violation ; aucun nom de jeu ou de projet dans l'ADR.

## Phase 1 — Format et runtime

### ✅ T1.1 — Pistes de propriétés (logique pure)

- Objectif : un type de piste à clés en secondes (nombre, vecteur, couleur, booléen, énumération), avec `step`, `linear` et `ease`, et l'évaluation exacte de P5 sur une horloge en pas.
- Fichiers : `CasaEngine/Framework/Effects/EffectTrack.cs` (nouveau), `CasaEngine.Tests/Effects/EffectTrackTests.cs` (nouveau).
- Validation : tests (avant la première clé, après la dernière, clé atteinte au pas exact, marches, linéaire, cosinus, multiplicateur `scale_by`, bornes `min` et `max` appliquées après `scale_by`).
- Commit : `feat(effects): add keyed property tracks`
- Validation faite (2026-12-15) : `EffectTrack` (`Number`, `Vector3`, `Color`, `Boolean`, `Enum` ; `Step`, `Linear`, `Ease`) avec `Evaluate(secondes, multiplicateur)` et `EvaluateAtStep(pas, cadence, multiplicateur)` ; une clé à moins de 1e-6 s d'un pas est ramenée à ce pas ; `ScaleByParameter` n'est que le nom du paramètre (le lecteur résout le multiplicateur) ; `Min` et `Max` appliqués après le multiplicateur, par composante, ignorés pour `Boolean` et `Enum` ; `Boolean` et `Enum` toujours en marches. 20 tests `EffectTrackTests` (dont zéro allocation) ; `dotnet build CasaEngine.MonoGame.sln` 0 erreur ; `dotnet test` 12640 réussis sur 12640 (deux exécutions complètes ; des tests d'allocation existants, sans lien avec les pistes, échouent par intermittence sous charge : `SkinnedMeshRenderPoseTests.DrawingTheRenderPose_AllocatesNothing`, `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`, `CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate`, `GroundRegionEventTests.EvaluatingTheRegions_AllocatesNothingInSteadyState`, constaté aussi sans les tests des pistes).

### ✅ T1.2 — Asset `.vfx` : données, sérialisation, validation, catalogue

- Objectif : `VisualEffectAsset` (P1 à P4, P6), lu et écrit en JSON de façon additive (valeurs par défaut non écrites), validé avec des erreurs nommées par chemin, catalogué et chargé comme les autres assets.
- Fichiers : `CasaEngine/Framework/Effects/VisualEffectAsset.cs`, `.../Serialization/VisualEffectAssetJsonSerializer.cs`, `.../VisualEffectValidator.cs` (nouveaux), l'inscription du type d'asset (registre des chargeurs, catalogue), `CasaEngine.Tests/Effects/VisualEffectAssetSerializationTests.cs`.
- Validation : aller-retour JSON ; erreurs nommées (élément sans source, piste vide, clé hors de la durée, interpolation inconnue, paramètre non déclaré, nombre non fini).
- Commit : `feat(effects): add the visual effect asset, serializer and validator`
- Validation faite (2026-12-15) : `VisualEffectAsset` (durée, graine par défaut 1, paramètres nom → défaut, éléments `mesh`, `particles`, `bound_meshes`), `EffectAnchorData` (clés de l'ancre d'un plan de caméra sans transition : `position`, `target`, `bone`, `targets`, `offset`, `follow`, `offset_scale`, `offset_turn_degrees`, `offset_add`), sérialiseur JSON additif (une clé n'est écrite que si elle diffère de son défaut ; la lecture ne lève pas : chaque problème va dans `LoadErrors` avec le chemin de la clé), `VisualEffectValidator` (erreurs nommées par chemin), chargeur `.vfx` inscrit au registre (`AssetLoaderRegistry`, type de catalogue `vfx`, `Constants.FileNameExtensions.VisualEffect`), classifieur d'aperçu et `EditorAssetJsonSerializer` ; 31 tests `VisualEffectAssetSerializationTests` ; `dotnet build CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` 0 erreur ; `dotnet test` 12671 réussis sur 12671 (troisième exécution ; les deux premières ont eu 1 à 2 échecs des tests d'allocation intermittents déjà cités sous T1.1, un différent à chaque fois). Correctif après revue (2026-12-15) : un nombre hors plage ne lève plus, il est une erreur nommée par chemin (une valeur finie en double mais hors de la plage des flottants ; un littéral entier plus grand qu'un entier 64 bits, lu comme grand entier, pour la graine, les temps et les valeurs) ; test `Load_NumbersBeyondTheirRange_AreReportedWithTheirPathAndDoNotThrow` ; `dotnet build CasaEngine.MonoGame.sln` 0 erreur ; `dotnet test` 12672 réussis sur 12672.
- Choix locaux de T1.2 que les tâches suivantes appliquent : pistes permises par type d'élément (`mesh` : toutes sauf `layering` ; `bound_meshes` : toutes sauf `scale` ; `particles` : `scale` et `visible`) ; `bound_meshes` n'a pas d'ancre (il a `target`), `keep_at_end` ne porte que sur lui ; clés `t` en secondes depuis le début de l'effet, bornées à 0..durée incluse (une clé à la durée sert à interpoler) ; `scale` est un nombre ou un vecteur `{x,y,z}` (même forme pour toutes les clés), les couleurs `[r,g,b]` en flottants, `blend` en `alpha`/`additive`/`subtractive` et `layering` en `all_layers`/`nearest_layer` ; interpolation par défaut `linear`, toujours `step` pour `visible`, `blend` et `layering` ; le nom de paramètre `seed` est réservé ; un élément avec une ancre en a une complète (exactement une source), sinon il prend celle de l'action ; l'élément `mesh` n'a que `model`, `blend` et `double_sided` comme matériau d'effet : un champ de matériau éventuel est à décider sous T1.4.

### ✅ T1.3 — Particules : graine, retournement, décalage vers la caméra, avance par le propriétaire

- Objectif : P9, en ajouts additifs au format `.particle` et à l'inspecteur de particules.
- Fichiers : `CasaEngine/Framework/Particles/...` (définition, sérialiseur, runtime, `ParticleSystemComponent`, `ParticleRendererComponent`), `CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.cs`, tests des particules.
- Validation : un `.particle` existant relu et réécrit à l'identique ; même graine, mêmes particules ; probabilité 0 et 1 du retournement ; décalage vers la caméra mesuré sur la position dessinée ; une instance avancée par son propriétaire n'avance pas avec le monde ; à 15 pas par seconde : `StepExact_Rate15Over14Steps_OneBirthPerStep` (débit 15/s, durée 14/15 s, non bouclé : une naissance à chacun des pas 0 à 13, 14 en tout) ; `StepExact_Lifetime8Steps_DiesAfterEightSteps` (vie 8/15 s : vivante aux âges 0 à 7, morte à 8) ; `StepExact_Flipbook7_5Fps_FramesOverNineSteps` (7,5 images par seconde, vie 9/15 s : images 0, 0, 1, 1, 2, 2, 3, 3, 4) ; `StepExact_BurstAtZero_BornAtStepZero` (rafale d'une particule à t = 0, vie 9/15 s : vivante à l'âge 0 au pas d'activation, morte au pas 9).
- Commit : `feat(particles): add a seed, random flips, a camera offset and owner-driven playback`
- Validation faite (2026-12-15) : `ParticleEffectAsset.Seed` (défaut 1, clé `seed` écrite seulement si elle diffère, graine de l'instance du composant) ; module `Flip` de l'émetteur (`ParticleFlipModule`, `x_probability` et `y_probability`, tirage à la naissance seulement si la probabilité est supérieure à 0, donc la suite aléatoire d'un émetteur sans retournement ne change pas ; `FlipX` et `FlipY` de la particule et du paquet, coordonnées de texture inversées au dessin) ; `ParticleRendererModule.CameraOffset` (clé `camera_offset` écrite si non nulle, appliquée à l'extraction sur la droite œil-particule, tri par distance inchangé) et `ParticleRuntimeInstance.CameraOffsetOverride` (nombre facultatif, non sauvé, pour `camera_offset_parameter` de T1.5) ; `ParticleEmitterRuntime.Step(pasParSeconde)` et `ParticleRuntimeInstance.Step` : lois exactes au pas de P9 (naissances `floor((k+1)·r/c) − floor(k·r/c)` tant que `k < durée·c`, rafale au pas `round(t·c)`, délai de départ en pas entiers, vie `round(L·c)` au moins 1 pas, image de planche `floor(âgePas·fps/c)` à 1e-9 près, vitesse de simulation ignorée, émetteur arrêté qui vieillit encore ses particules, émetteur en pause qui n'avance pas) ; `ParticleSystemComponent.OwnerDriven` (le monde n'avance plus l'instance), `UpdateByOwner(secondes)` et `StepByOwner(pas)`, valeurs d'exécution non sauvées ni copiées ; inspecteur de particules : lignes `Seed` (valeurs jusqu'à `int.MaxValue`), `Flip X Probability`, `Flip Y Probability`, `Camera Offset`. Tests : 33 nouveaux (`ParticleStepPlaybackTests`, `ParticleEffectAdditionsTests`), dont les quatre lois nommées (`StepExact_Rate15Over14Steps_OneBirthPerStep`, `StepExact_Lifetime8Steps_DiesAfterEightSteps`, `StepExact_Flipbook7_5Fps_FramesOverNineSteps`, `StepExact_BurstAtZero_BornAtStepZero`), zéro allocation de `Step`, même graine mêmes particules, probabilités 0 et 1 du retournement, décalage mesuré sur la position du paquet, instance qui n'avance pas avec le monde, trois `.particle` de `Projects/SampleProject` relus et réécrits sans clé nouvelle ni valeur changée (l'écrivain complète le `flipbook` absent d'un fichier, comportement d'avant). `dotnet build CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` 0 erreur ; `dotnet test` 12705 réussis sur 12705 (une première exécution a eu un échec intermittent de `OpenAlCallbackDeviceLossTests`, sans lien, réussi seul et à la seconde exécution complète).
- Choix locaux de T1.3 que T1.5 applique : le mode pas ne lit pas `SimulationSpeed` ; le retournement est un module d'émetteur (`flip`) et non du rendu ; `CameraOffsetOverride` vit sur l'instance et remplace le décalage de tous ses émetteurs ; pour une horloge en pas l'élément `particles` appelle `ParticleSystemComponent.StepByOwner(cadence)` (ou `ParticleRuntimeInstance.Step`) après avoir mis `OwnerDriven = true`, sinon `UpdateByOwner(secondes)` ; la graine d'un élément se passe au constructeur `ParticleRuntimeInstance(asset, graine)` (graine de l'effet plus l'index) ; `Seed` d'un `.particle` ne sert que quand le composant joue l'asset seul ; un émetteur non bouclé s'arrête au pas `durée·c` (exclu) et une rafale à `t = durée` part encore à ce pas, celle d'un émetteur bouclé à `t = durée` ne part pas ; quand `durée·c` n'est pas entier, une rafale part au pas `round(t·c)` même s'il est après le dernier pas joué (l'émetteur non bouclé s'arrête après ce pas), et une rafale d'un émetteur bouclé avec `t < durée` dont le pas arrondi tombe sur le premier pas du cycle suivant part au dernier pas de son cycle.
- Correctif après revue (2026-12-15) : (1) rafales d'un émetteur en mode pas dont la durée n'est pas sur la grille (`ParticleEmitterRuntime.EmitStep`, `EmitBurstsStep`) : plus aucune rafale `t ≤ durée` n'est perdue ; tests `StepExact_NonLooping_DurationOffTheGrid_BurstAtTheDurationLeavesAtItsRoundedStep`, `StepExact_NonLooping_DurationOffTheGrid_BurstRoundedDownLeavesBeforeTheStop`, `StepExact_Looping_DurationOffTheGrid_BurstBeforeTheEndStillLeavesOncePerCycle` ; (2) `ParticleRenderPacketExtractor` : une particule en espace `Local` (défaut) est dessinée à sa position monde (matrice de l'instance appliquée avant la distance, le tri et le décalage vers la caméra), ce que le rendu à monde identité ne faisait pas (défaut déjà présent avant T1.3, vu par les bornes qui, elles, passaient en monde) ; sans effet pour les émetteurs en espace `World` (tous les `.particle` d'exemple) ni pour une instance à matrice identité ; tests `Extract_LocalSpace_DrawsTheWorldPosition_AndOffsetsAndSortsFromIt` et `Extract_WorldSpace_IgnoresTheWorldMatrixOfTheInstance`. `dotnet build CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` 0 erreur ; `dotnet test` 12709 réussis sur 12710 (un échec d'allocation intermittent de physique, `CharacterController*WalkMesh*DoesNotAllocate`, différent à chaque exécution complète, déjà cité sous T1.1, réussis seuls).

### ⏳ T1.4 — Maillage d'effet : teinte, opacité et mélange par instance des modèles statiques

- Objectif : P10. Avant le code, la note de la règle « Arrêt avant T1.4 ».
- Fichiers : selon la note ; `StaticModelComponent` ou ses sous-maillages, le chemin de dessin des modèles statiques, tests de rendu existants du même type.
- Validation : tests (mélange additif et soustractif choisis, couleurs de sommet gardées, opacité, état GPU restauré) ; une capture de la démo.
- Commit : `feat(rendering): let a static model take a tint, an opacity and a blend mode at run time`

### ⏳ T1.5 — Effets vivants et action `PlayEffect`

- Objectif : jouer un `.vfx` (P3, P5 à P8, P11, P12) : création des éléments, ancres, pistes appliquées à chaque pas ou à chaque mise à jour, particules avancées au temps de l'effet, destruction et restauration à la fin ; action `PlayEffect` (données, sérialisation, validation, coroutine) et son inscription minimale dans l'éditeur.
- Fichiers : `CasaEngine/Framework/Effects/VisualEffectRuntime.cs` (nouveau), `CasaEngine/Framework/Cutscenes/` (types d'action, données, sérialiseur, validateur, fabrique, directeur et sa méthode publique de lecture d'un effet), l'inscription minimale dans `CasaEngine.EditorServices/Cutscenes/`, `CasaEngine.Tests/Effects/VisualEffectRuntimeTests.cs`.
- Validation : tests sur horloge du jeu en pas exacts : valeurs des pistes par pas ; `bound_meshes` restauré, ou gardé avec `keep_at_end` ; `visible` ; éléments créés et détruits aux bons pas ; ancre sur un os suivi ou lue une fois ; `target` par rôle et filtre par nom ; valeur du pas 0 appliquée à la lecture, avant ou après le `Step()` du pas ; `PlayDuringStepFromEventHandler_StepZeroAfterThatStep_StepOneAfterNext` ; `ElementEnd_IsExclusive_KeyAtEndNotApplied` ; méthode publique : effet sur un directeur qui ne joue rien, effet qui survit à un nouveau `Play()`, effet qui survit à la fin de la lecture, `StopEffect` avec et sans `keep_at_end` ; effet de l'action arrêté avec la lecture ; particules d'un effet exactes au pas (naissances, morts, images) ; paramètres de lecture et défauts ; graine passée par la lecture ; même graine, mêmes étincelles ; arrêt de la lecture ; aucune allocation dans la mise à jour.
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
- Fichiers : `docs/engine/visual-effects.md` (nouveau), `docs/engine/README.md`, les documents des particules et des cutscenes de `docs/engine/`, `docs/decisions/0324-visual-effect-assets.md`.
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
