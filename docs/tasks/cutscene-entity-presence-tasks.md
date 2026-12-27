# Plan agent IA — Présence d'une entité dans une cutscene (apparaître, disparaître, fondu)

Plan approuvé par l'auteur le 2026-12-13 (« fais toutes les taches de maniere autonome ») : les choix du plan aval sont approuvés, l'ADR est réservée sous le numéro 0319, et l'exécution est autonome, sans push ni fusion.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Deux actions de cutscene, additives, qui ciblent une entité par son nom ou par `$rôle` (ADR-0302) :

- `SetVisible { entity, visible }` : l'entité devient visible ou invisible, tout de suite.
- `FadeEntity { entity, opacity, seconds, blend, layering }` : l'opacité du modèle à squelette de l'entité va linéairement de sa valeur courante à `opacity` en `seconds` de l'horloge de lecture, avec la valeur finale exacte (ADR-0303 D4). À la fin d'un fondu qui arrive à 1, le composant retrouve le mode de mélange et la superposition qu'il avait avant le fondu.

Pourquoi : une entité qui apparaît ou disparaît dans une séquence (une créature qui entre, un objet qui s'efface) sans copie de l'asset ni de ses matériaux. Les moteurs du marché le font avec la visibilité d'un objet et un paramètre de matériau par instance animé par la séquence (ADR-0295).

Ce que le plan ne livre pas est dans « Hors périmètre ».

## État vérifié du dépôt (2026-12-13, `main` = `80c28a241`)

- **Modèle suivi** : ADR-0317 et `docs/tasks/cutscene-sound-bone-tasks.md` (même nature de changement : clés additives, validateur, éditeur, docs, démo), ADR-0302 (rôles, `$role`), ADR-0303 (gestes : D4 valeur finale exacte, règle du maillage de `PlayClip`), ADR-0295 (`Opacity`, `BlendModeOverride`, `TintAmount` du `SkinnedMeshComponent`, exécution seulement), ADR-0316 (`BlendLayering`). Dernier ADR du dépôt : 0317 ; 0319 est réservé à ce chantier (0318 à l'époque, aujourd'hui 0323, interpolation du rendu, et 0320, suivi de caméra, ne sont pas dans cette base).
- **Points de contact d'une action d'entité** (les mêmes que `MoveBy`, `rg "MoveBy"`) : classe de données et `CutsceneActionTypes` ; `CutsceneAssetJsonSerializer` (écriture, lecture) ; `CutsceneValidator` ; `CutsceneRoles.GetEntityReference` ; `CutsceneActionCoroutineFactory` ; côté éditeur `CutsceneActionCatalog`, `CutsceneActionPropertyEditor`, `CutsceneActionSummary`, `CutsceneReadOnlyDocumentBuilder`, `CutsceneActionDuration`, `CutsceneTimelineProjection` ; docs `docs/editor/cutscene-editor.md` et `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md`.
- Les sous-modules `MGUI` et `NvgSharp` de ce worktree ont été initialisés depuis les clones locaux, aux commits épinglés (`b0101ebd2`, `9c0da031d`).

### Résultats de E0 (lecture, aucun code)

Tout ce qui suit a été lu dans le code de `80c28a241`, rien n'est supposé.

1. **`Entity.IsVisible` arrête le dessin d'un modèle à squelette.** `IsVisible` écrit `_isVisible` puis `RefreshState()` (`Entity.cs:193-205`) ; `IsVisibleInHierarchy` vaut `_isVisible && (Parent == null || Parent.IsVisibleInHierarchy)` (`Entity.cs:578`, déclaré `:220`). `Entity.Draw` retourne tout de suite si `!IsActiveInWorld || (!drawHidden && !IsVisibleInHierarchy)` (`Entity.cs:1260-1263`) : ni son composant racine, ni ses composants de scène, ni ses enfants, ni son `GameplayProxy` ne sont dessinés. `World.Draw` appelle `Entity.Draw(0f, drawHiddenEntities)` pour chaque entité de la fenêtre de vue, avec `false` pour le jeu (`World.cs:1305-1339`).
2. **Ce dessin est la seule voie vers le rendu d'un modèle à squelette.** `SkinnedMeshComponent.Draw` appelle `SkinnedMeshRendererComponent.AddMesh` (`SkinnedMeshComponent.cs:403-433`) ; c'est `AddMesh` qui remplit `_meshInfos`, dont le rendu lit à la fois la couleur, la file transparente, la pré-passe de profondeur et les porteurs d'ombre (`SkinnedMeshRendererComponent.cs:309-312`, `DrawShadowCasters` `:426-471`). `_meshInfos` est vidé à chaque flush (`:411`) et les porteurs d'ombre gardés par la file transparente le sont par `ClearTransparentMeshes` (`:419`) : rien ne survit d'une image à l'autre. Une entité cachée ne projette donc **ni dessin ni ombre** (ni occultation de profondeur). Les lumières d'une entité cachée sont aussi ignorées (`WorldLightCollector.cs:38`), de même que ses reflets d'objectif (`LensFlareRendererComponent.cs:232`).
3. **La visibilité ne touche que le rendu** (ADR-0256 K5, `docs/decisions/0256-…`) : ni `Update`, ni animations, ni coroutines, ni physique, ni audio, ni bus de messages ne s'arrêtent. Une entité cachée continue donc de jouer ses clips et ses sons, et reste une cible valable pour les autres actions. Ses enfants héritent de l'état caché.
4. **Un changement de visibilité prévient les composants actifs** par `OnVisibilityChanged` (`EntityComponent.cs:130-160`) ; `SkinnedMeshComponent` ne le surcharge pas (rien à rafraîchir). Une entité cachée au départ (donnée `IsVisible` du monde, `Entity.cs:1338`) puis montrée par l'action ne demande aucun autre état.
5. **L'éditeur dessine les entités cachées** (`drawHiddenEntities`, `World.cs:1312` : « only a view that edits the world asks for it »). L'aperçu d'une cutscene dans une vue d'édition montrera donc une entité cachée par `SetVisible` ; l'aperçu en lecture (vue du jeu) la cache. Ce n'est pas un défaut de l'action : il est noté dans la doc de l'éditeur.
6. **Opacité et mode de mélange** (ADR-0295, `SkinnedMeshComponent.cs:155-177`). `Opacity` (0..1, bornée) multiplie la couverture des primitives mélangées ; il n'a **aucun effet sur une primitive opaque tant que `BlendModeOverride` est nul**. `BlendModeOverride` (`Alpha`, `Additive`, `Subtractive`, `RiggedModelMaterial.cs:19-27`) fait passer les primitives `OPAQUE` et `MASK` dans la file transparente ; une primitive déjà `BLEND` dans l'asset garde son mode et ne reçoit que l'opacité. Le composant mélangé **quitte la pré-passe de profondeur et ne projette plus d'ombre** (ADR-0295 : « A blended component … does not cast shadows »). Pour faire un fondu, l'action doit donc poser `BlendModeOverride` : le passage opaque vers mélangé se voit (l'ombre disparaît dès le début du fondu), et c'est ce que le retour à 1 défait.
7. **`BlendLayering`** (ADR-0316) : `AllLayers` (défaut) mélange toutes les couches, donc un modèle translucide est plus dense là où il se recouvre ; `NearestLayer` écrit la profondeur de ses primitives mélangées avant leur couleur et ne mélange que la couche la plus proche, donc une intensité uniforme. **C'est `NearestLayer` qui donne l'aspect uniforme d'un fondu** : il devient la valeur par défaut de `layering`. La forme de l'API de l'ADR-0316 (une énumération `SkinnedBlendLayering`, deux valeurs) convient telle quelle : `layering` est un nom de cette énumération, sans autre forme à inventer.
8. **Rendre l'état d'avant le fondu est possible sans toucher au composant.** Les trois propriétés (`Opacity`, `BlendModeOverride`, `BlendLayering`) sont de simples propriétés d'exécution, lisibles et écrivables, non sérialisées. Rien d'autre dans le moteur ne les écrit hors du composant (`rg "BlendModeOverride|BlendLayering|\.Opacity ="` ne trouve que le composant, le rendu, les démos et les tests). Il faut cependant **garder l'état d'avant le premier fondu** entre deux actions (un fondu vers 0 puis, plus tard, un fondu vers 1) : le directeur ne doit pas être touché (voir « Chevauchements »), et la fabrique d'actions n'a pas d'état par lecture. Retenu : une table faible `ConditionalWeakTable<SkinnedMeshComponent, …>` privée à la fabrique, qui garde le mode de mélange et la superposition d'avant le premier fondu, et qu'un fondu qui arrive à 1 vide. Elle est faible (aucune fuite, aucune clé gardée en vie), thread-sûre, et ne sert qu'au début et à la fin d'une action, jamais par image.
9. **Pas de blocage** : `IsVisible` arrête bien le dessin et l'ombre d'un modèle à squelette, et l'état d'avant le fondu se restaure proprement. E1 et E2 peuvent partir.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | `SetVisible { entity, visible }` écrit `Entity.IsVisible`, immédiat. `entity` : nom ou `$rôle` (ADR-0302). `entity` et `visible` sont obligatoires ; les clés ne sont écrites que si elles sont données (comme ADR-0303 et ADR-0317). Entité absente du monde : la lecture échoue avec un message qui la nomme. |
| D2 | `FadeEntity { entity, opacity, seconds, blend, layering }`. `opacity` obligatoire, de 0 à 1. `seconds` : 0 par défaut (applique tout de suite), jamais négatif. `blend` : `Alpha`, `Additive` ou `Subtractive`, `Alpha` par défaut ; `layering` : `AllLayers` ou `NearestLayer`, `NearestLayer` par défaut (E0, point 7). `blend` et `layering` ne sont écrits que s'ils sont donnés. |
| D3 | Le maillage fondu est celui que `PlayClip` utilise : le `SkinnedMeshComponent` racine, sinon le premier trouvé. Sans maillage, l'action échoue avec un message qui nomme l'entité. |
| D4 | Interpolation linéaire de `Opacity` de sa valeur à l'instant de départ vers `opacity`, sur l'horloge de lecture (`GestureProgress`, comme `MoveBy`), valeur finale exacte (ADR-0303 D4). Une lecture arrêtée laisse le composant où il en est. Aucune allocation par mise à jour. |
| D5 | Pendant le fondu, `BlendModeOverride` vaut `blend` et `BlendLayering` vaut `layering`. À la fin d'un fondu qui arrive exactement à 1, le composant retrouve le mode de mélange et la superposition d'avant le premier fondu (table faible, E0 point 8) : aucun mélange ne reste. Un fondu vers une valeur plus petite que 1 laisse le mélange en place. |
| D6 | Deux fondus sur la même entité ne sont pas arbitrés : le dernier qui écrit gagne, comme pour les gestes (ADR-0303). |
| D7 | Sérialisation additive ; un fichier qui utilise `SetVisible` ou `FadeEntity` est refusé par un moteur plus ancien (type inconnu invalide). |

## Chevauchements (contraintes du coordinateur, 2026-12-13)

- **E3 n'est pas dans ce plan.** Le suivi de caméra est un changement séparé, plus tard, après une autre branche, sous l'ADR-0347.
- Dans `CutsceneActionCoroutineFactory.cs`, **seuls des `case` sont ajoutés** (`SetVisible` et `FadeEntity`, avec leurs aides privées). Aucun `case` existant, aucune façon de traiter les entités posées, aucun `ClipDrive` n'est changé : une autre branche réécrit ce chemin.
- **`CutsceneDirector.cs` n'est pas touché.** Si E1 ou E2 en avait besoin, la tâche passerait en ⚠️ Blocked et le chantier s'arrêterait avec un rapport.
- Ni push ni fusion ; le travail reste sur `chantier/cutscene-entity-presence`.

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/cutscene-entity-presence`**, créée depuis `main` (`80c28a241`). Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : sinon ⚠️ Blocked, question dans « Points ouverts », arrêt.
- **Build obligatoire** avant ✅ (`dotnet build CasaEngine.MonoGame.sln`, `dotnet build CasaEngine.Editor.MonoGame.sln`) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.
- **Ne jamais laisser une tâche en 🚧.** `git add` fichier par fichier.
- **Langue** : ce plan en français ; code, commits, docs et ADR en anglais.
- **Dépôt public** : rien de ce qui est écrit (code, commentaires, docs, ADR, messages de commit, assets de démo) ne nomme un jeu porté, sa décompilation ni un projet aval ; les fonctionnalités se décrivent de façon générique (« une entité », « un personnage »). Avant chaque commit, `git diff --cached` est passé au crible des noms interdits par le coordinateur.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds (la boucle du fondu tourne à chaque mise à jour) ; sérialisation additive.

## Légende des statuts

- ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur, aucun nouvel avertissement dans les fichiers touchés.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : suite complète verte (un test de minutage OpenAL connu pour être instable se relance seul).
- `python -I Tools/check_docs.py --strict` sur les fichiers touchés.
- Démo : une entité qui apparaît (`SetVisible`), s'efface puis revient (`FadeEntity`) ; construite, vue plus tard par l'auteur (🧪).

---

## Phase 0 — Lecture

### ✅ E0 — Lecture : visibilité, opacité, mélange

- Objectif : les effets exacts de `Entity.IsVisible` sur un modèle à squelette, son ombre, la physique et les enfants ; l'accord de `Opacity`, `BlendModeOverride` et `BlendLayering` ; comment rendre l'état d'avant un fondu. Arrêt et rapport si `IsVisible` n'arrête pas le dessin ou l'ombre, ou si l'état ne se restaure pas.
- Fichiers : ce plan, `docs/tasks/README.md`.
- Validation : les neuf points de « Résultats de E0 » ci-dessus, chacun avec le fichier lu ; aucun code.
- Commit : `docs(cutscene): plan the presence of an entity in a cutscene`
- Fait (2026-12-13) : aucun blocage. `IsVisible` arrête le dessin, l'ombre et les lumières d'un modèle à squelette et de ses enfants, sans toucher aux mises à jour ni à la physique ; l'état d'avant le fondu se garde dans une table faible de la fabrique.

## Phase 1 — Visibilité

### ✅ E1 — Action `SetVisible`

- Objectif : D1. Données, type, JSON, validateur, rôle, coroutine, éditeur, tests.
- Fichiers : `CasaEngine/Framework/Cutscenes/SetVisibleCutsceneActionData.cs` (nouveau), `CutsceneActionTypes.cs`, `Serialization/CutsceneAssetJsonSerializer.cs`, `CutsceneValidator.cs`, `CutsceneRoles.cs`, `CutsceneActionCoroutineFactory.cs` (un `case` ajouté) ; `CasaEngine.EditorServices/Cutscenes/` : `CutsceneActionCatalog.cs`, `CutsceneActionPropertyEditor.cs`, `CutsceneActionSummary.cs`, `CutsceneReadOnlyDocumentBuilder.cs`, `CutsceneTimelineProjection.cs` (instantané comme les autres actions sans durée) ; tests dans `CasaEngine.Tests`.
- Validation : aller-retour JSON (clés non données absentes à la réécriture, valeurs mal formées refusées par leur nom) ; validateur (`entity` ou `visible` absent refusé avec un message qui nomme la clé, `$rôle` non déclaré refusé) ; la coroutine change `IsVisible` (nom et `$rôle`, entité absente fait échouer la lecture avec son nom) ; build des deux solutions ; tests.
- Commit : `feat(cutscene): add a SetVisible action`
- Fait (2026-12-13) : `SetVisibleCutsceneActionData` (`Visible` nullable : une clé absente est refusée par le validateur, `SetVisible.visible is required.`), clés écrites seulement quand elles sont données, `case` ajouté à la fabrique (seul ajout ; entité absente ou `$rôle` sorti du monde : échec qui la nomme), éditeur : catégorie `Entity` du catalogue, deux lignes de propriétés (`visible` est une case nullable, `NullableFlag`), résumé `SetVisible  Actor → hidden`, document en lecture seule, marqueur sur la ligne de l'entité de la timeline, `CutsceneRoles.GetEntityReference` (renommage de rôle suivi). 12 méthodes de test dans `SetVisibleCutsceneActionTests` plus 4 tests existants complétés (métadonnées, erreurs de format, résumés, renommage de rôle) ; `dotnet test --filter Cutscene` : 2174 réussis, 0 échec ; builds des deux solutions : 0 erreur. `CutsceneDirector.cs` n'est pas touché.

## Phase 2 — Fondu

### ✅ E2 — Action `FadeEntity`

- Objectif : D2 à D6. Mêmes points de contact que E1, plus la durée déclarée de l'action (`CutsceneActionDuration`, comme `MoveBy`) et la table de l'état d'avant le fondu.
- Fichiers : `FadeEntityCutsceneActionData.cs` (nouveau) et les fichiers de E1 ; `CutsceneActionDuration.cs`.
- Validation : tests de la valeur à mi-parcours et à la fin (exacte), `seconds = 0` à l'instant, mode et superposition posés pendant le fondu, retour à l'état d'avant à 1 (y compris un fondu vers 0 puis un second vers 1), aucun retour sous 1, entité sans maillage, `blend` et `layering` mal formés ; build des deux solutions ; tests.
- Commit : `feat(cutscene): add a FadeEntity action`
- Fait (2026-12-13) : `FadeEntityCutsceneActionData` (`Opacity` nullable, donc refusée si absente ; `Blend` et `Layering` nullables, écrits seulement s'ils sont donnés ; `seconds` toujours écrit comme pour `MoveBy`) ; `case` ajouté à la fabrique avec ses aides privées `TryStartFadeEntity` et `EndFadeEntity` et la table faible `FadeRestoreStates` (état d'avant le premier fondu, vidée par un fondu qui arrive à 1) ; validateur (`opacity` hors de 0 à 1, `seconds` négatif, `blend` et `layering` inconnus, tous nommés par leur clé) ; éditeur : catalogue (catégorie `Entity`), lignes de propriétés (`blend` et `layering` sont des choix nullables), résumé, document en lecture seule, durée déclarée (`seconds` redimensionnable, treizième type), barre de la timeline. 20 méthodes de test dans `FadeEntityCutsceneActionTests` (valeurs à mi-parcours et valeur finale exacte, `seconds = 0`, mode et superposition par défaut et donnés, retour à l'état d'avant à 1 sur deux lectures, aucun retour sous 1, un fondu jamais commencé qui arrive à 1, maillage racine puis premier trouvé, entité sans maillage, rôle, lecture arrêtée, aucune allocation par mise à jour) et les tests d'éditeur existants complétés. `dotnet test --filter Cutscene` : 2217 réussis, 0 échec ; builds des deux solutions : 0 erreur, mêmes nombres d'avertissements qu'avant (182 et 4) ; suite complète : 12123 réussis, 1 échec (`CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate`, un test d'allocation sans rapport avec ce chantier, qui réussit seul). `CutsceneDirector.cs` n'est pas touché.

## Phase 3 — Démo et docs

### 🧪 E4 — Démo, docs et ADR-0346

- Objectif : une démo `CasaEngine.Demos` où une entité apparaît (`SetVisible`), s'efface puis revient (`FadeEntity`) ; docs `docs/editor/cutscene-editor.md` et `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md` ; l'ADR-0346 `Proposed` et sa ligne d'index.
- Fichiers : `CasaEngine.Demos/…`, les deux docs, `docs/decisions/0346-….md`, `docs/decisions/README.md`, ce plan, `docs/tasks/README.md`.
- Validation : build des démos ; `python -I Tools/check_docs.py --strict` ; la démo n'est pas lancée (fenêtre interactive) : recette de l'auteur, 🧪.
- Commit : `feat(demos): show an entity appearing and fading in a cutscene`
- Fait (2026-12-13) : `CutsceneEntityPresenceDemo` (thème Cutscenes, enregistrée en dernier) : deux entités à squelette, cachées au départ, qui apparaissent par `SetVisible`, s'effacent par `FadeEntity` sur 2 s (la gauche avec les défauts `Alpha` et `NearestLayer`, la droite en `Additive` et `AllLayers`) puis reviennent, par un `Parallel` ; événements `appeared`, `faded out`, `faded in` en trace ; elle repart seule 1,5 s après la fin ; Espace ou R redémarre, S arrête. ADR-0346 `Proposed` et sa ligne d'index ; docs `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md` (tableau des actions, section « Presence of an entity », 34 actions) et `docs/editor/cutscene-editor.md` (catégorie `Entity`, champs, résumés, durée, timeline), notes de recette dans `docs/engine/demos-check-notes.md`. Build de `CasaEngine.MonoGame.sln` : 0 erreur. 🧪 : la démo n'a pas été lancée (fenêtre interactive) ; ce qu'il faut voir est écrit dans `demos-check-notes.md` : l'auteur la regarde.

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | La suite « suivi de caméra » (E3) est un changement séparé, ADR-0347, après une autre branche. | hors de ce plan |

## Hors périmètre

- E3 : le suivi de caméra.
- Un fondu de plusieurs maillages d'une même entité, ou d'un maillage choisi par son nom.
- Un fondu des maillages statiques, des sprites (`TintSprite` couvre les sprites) ou de l'interface.
- Une ombre qui s'estompe pendant le fondu : un composant mélangé ne projette pas d'ombre (ADR-0295).
- Écrire `IsVisible` ou `Opacity` dans le format du monde.
