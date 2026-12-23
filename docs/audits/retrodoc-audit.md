# Rétrodocumentation : audit initial

- Date : 2026-12-22
- Commit de référence : `a9ee85c17` (branche `xcasadio/docs-retrodocumentation-workflow-review`, à jour sur `main`)
- Objet : état de départ du chantier de rétrodocumentation du moteur et de l'éditeur. Il donne la référence de build et de tests, l'inventaire des systèmes, la couverture documentaire de départ et les écarts relevés.
- Annexes : `docs/audits/retrodoc-audit-systems.md` (fiche de chaque système) et `docs/audits/retrodoc-audit-existing-docs.md` (tri des 114 documents existants).
- Plan qui en découle : `openspec/changes/retrodocument-engine-and-editor/`.
- Statut : document d'audit. Rien n'est corrigé ici ; chaque écart est consigné pour décision de l'auteur.

## 1. Méthode et limites

L'audit a été conduit par un coordinateur et onze sous-agents. Le coordinateur a fixé les périmètres, recoupé les rapports, mesuré lui-même quelques chiffres, et écrit ce document. Les sous-agents n'ont rien modifié dans le dépôt.

| Réf | Périmètre | Agent et modèle | Ce qui a été lu |
|---|---|---|---|
| E1 | `CasaEngine` : Core, Engine, Framework hors rendu (346 fichiers) | `Explore`, haiku | En-têtes, signatures, recherches ciblées ; pas tous les corps |
| E2 | Rendu, matériaux, particules, vidéo, shaders | `Explore`, haiku | Environ 35 fichiers sur 190 pour `Rendering/`, le reste par recherche |
| E3 | Assets, animation, audio (246 fichiers) | `Explore`, haiku | Environ 20 fichiers en entier, le reste par recherche |
| E4 | IA, cutscenes, dialogue, UI (282 fichiers) | `Explore`, haiku | En-têtes, signatures, recherches ciblées |
| E5 | `CasaEngine.Editor` (258 fichiers) | `Explore`, haiku | Menus, raccourcis, routes d'assets, registres ; la plupart des panneaux par leur nom ou par recherche |
| E6 | `CasaEngine.EditorServices`, compilateurs, `Tools/`, `GizmoTool`, `CasaEngine.Launcher`, `CasaEngine.AposShapes` | `Explore`, haiku | 25 fichiers sur 144 pour `CasaEngine.EditorServices` |
| E7 | `CasaEngine.Demos`, `Projects/`, `CasaEngine.Tests` | `Explore`, haiku | Titres et descriptions des démos, README des projets ; tests par structure et noms de fichiers seulement |
| E8 | `docs/engine/` (80 documents) | `Explore`, haiku | En-têtes et titres seulement |
| E9 | `docs/editor/` (34 documents), `docs-restructure-unverified.md`, specs OpenSpec | `Explore`, haiku | Documents de l'éditeur lus en entier |
| E10 | Solutions, projets, mentions PSX dans tout le dépôt | `Explore`, haiku | Fichiers de projet et recherches par motif |
| B1 | Build des deux solutions et tests | `build-ci`, sonnet | Exécution, journaux hors dépôt |

Limites à garder en tête :

- **Aucune démo, aucun sample et aucun outil de l'éditeur n'a été lancé.** Les états d'implémentation de la section 3 viennent de la présence de tests, de démos et de marqueurs dans le code, pas d'une exécution.
- **Les inventaires ne couvrent pas tout le code.** Chaque fiche de l'annexe des systèmes dit ce que l'exploration n'a pas ouvert. L'absence d'un constat ne prouve pas l'absence d'un défaut.
- **Le classement des documents de `docs/engine/` est une estimation** tirée de leurs en-têtes et de leurs titres.
- **Les doublons et les soupçons d'imitation PSX sont des candidats.** Aucun n'a été confirmé par une lecture comparée. La revue de chaque système les traitera.
- **CodeGraph n'a pas servi aux explorations** : ce worktree n'avait pas d'index `.codegraph/` quand elles ont tourné. Elles ont utilisé `rg`, `fd` et la lecture de fichiers.

## 2. Référence de build et de tests

Mesurée par B1 sur `a9ee85c17`, SDK .NET 11.0.100, chaque commande lancée une fois. `git status --porcelain` est resté vide.

| Commande | Résultat |
|---|---|
| `dotnet build CasaEngine.MonoGame.sln` | Réussi. 0 erreur, 304 avertissements (303 distincts). Durée 184 s. |
| `dotnet build CasaEngine.Editor.MonoGame.sln` | Réussi. 0 erreur, 449 avertissements. Durée 14 s, après le premier build. |
| `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` | Code de sortie 1. 12 080 tests : 12 079 réussis, 1 échec, 0 ignoré. Durée 326 s. |

Avertissements les plus fréquents : `CS8632` (197 puis 440), `CS1574` (53), `CS0419` (10), `CS0105` (9), `CS0649` (7), `CS0618` (6).

Test en échec : `CasaEngine.Tests.Physics.CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`. Message : `Assert.Equal() Failure: Values differ`, `Expected: 0`, `Actual: 240`, à `CasaEngine.Tests\Physics\CharacterControllerSolidTests.cs:line 533`. Le test attend zéro octet alloué et en mesure 240. Il est consigné, pas corrigé.

Les sous-modules `MGUI` (`fc6d7128`) et `NvgSharp` (`9c0da031`) étaient vides dans ce worktree. Ils ont été initialisés par `git submodule update --init` avant le build ; rien d'autre n'a changé.

Décompte des solutions (recompté par le coordinateur) : `CasaEngine.MonoGame.sln` contient 12 projets, `CasaEngine.Editor.MonoGame.sln` en contient 17.

## 3. Systèmes et couverture de départ

Le code se range en 34 systèmes : 27 pour le runtime, 7 pour l'éditeur et l'outillage. Ce regroupement est une **proposition du coordinateur** (proposition P1 du plan), à approuver par l'auteur. La fiche de chaque système est dans l'annexe `retrodoc-audit-systems.md`.

### 3.1 Lecture des colonnes

- **État (exploration)** : `en service` quand l'exploration a trouvé des tests ou une démo qui exercent le système ; `partiel` quand une partie de l'API du système lève `NotImplementedException` (section 6.2) ; `non vérifié` quand elle n'a trouvé ni test ni démo. La mention `marqueur` après `en service` signale un marqueur plus léger : TODO, corps vide, `[Obsolete]`.
- **Doc moteur, Doc éditeur** : nombre de documents existants rattachés, puis leur état. Aucun document n'a aujourd'hui de ligne `Verification` : aucun ne peut être dit « documenté et vérifié » au sens du chantier. L'état est donc `incomplet` quand il existe des documents, `absent` sinon, `n/a` quand le système n'a pas d'outil dans l'éditeur.
- **Archi** : nombre de documents existants de rôle « référence d'architecture ».
- **Tutoriel** : tutoriel proposé (proposition P18 du plan), ou `n/a`.
- **Spec** : capacité de `openspec/specs/` associée.
- **PSX (départ)** : la règle est celle de la décision D13, que le coordinateur lit ainsi, sous réserve de l'accord de l'auteur (proposition P6 du plan) : `établie` quand le code, un commentaire, un document ou un ADR nomme, à propos du système, la PSX, la PlayStation 1 ou la décompilation, ou encore un jeu ou un moteur d'origine sans le mot « décompilation » (c'est le cas de S05). Le signe `†` dit que l'exploration a trouvé la mention sans lire si la feature imite le matériel : seuls des documents la portent, ou elle parle d'autre chose que du matériel. `soupçonnée` quand seul un indice existe, sans source qui le dise (cadence en frames). `non relevée` sinon. Quand un système a des mentions établies et des soupçons, la colonne dit `établie` et la section 7 liste les soupçons. La revue de chaque système confirme ou écarte chaque mention.

### 3.2 Matrice

| Id | Système | État (exploration) | Doc moteur | Doc éditeur | Archi | Tutoriel | Spec | PSX (départ) |
|---|---|---|---|---|---|---|---|---|
| S01 | Application et boucle de jeu | en service | absent | n/a | 0 | n/a | — | non relevée |
| S02 | Monde, scène, entités et composants | en service, marqueurs | 6, incomplet | absent (asset d'entité) | 2 | Première scène en code | — | non relevée |
| S03 | Caméras et vues | en service, marqueur | 3, incomplet | n/a | 0 | n/a | — | non relevée |
| S04 | Entrées | en service | 1, incomplet | n/a | 0 | n/a | — | non relevée |
| S05 | Physique et collision | partiel | 4, incomplet | n/a | 1 | n/a | — | établie † |
| S06 | Déplacement du personnage | en service, 1 test en échec | 3, incomplet | n/a | 0 | Personnage sur un maillage de marche | — | établie |
| S07 | Scripts et coroutines | en service | 2, incomplet | 2, incomplet | 1 | n/a | — | soupçonnée |
| S08 | Sauvegardes de partie | en service | 1, incomplet | n/a | 0 | Sauvegarde de partie | — | non relevée |
| S09 | Assets : catalogue, chargement, sérialisation | en service | 3, incomplet | 1, incomplet | 0 | n/a | — | établie † |
| S10 | Pipeline de rendu 3D | en service, marqueur | 5, incomplet | n/a | 1 | n/a | — | établie † |
| S11 | Environnement, ciel et lens flare | en service | 2, incomplet | n/a | 0 | n/a | — | non relevée |
| S12 | Matériaux et shaders | en service | 8, incomplet | absent | 2 | Matériaux | — | établie † |
| S13 | Modèles 3D statiques et skinnés | en service, marqueur | absent | partagé (`asset-documents.md`, compté en S09) | 0 | n/a | — | établie † |
| S14 | Animation squelettique | en service | 8, incomplet | partagé (`asset-documents.md`, compté en S09) | 1 | Personnage skinné | — | établie † |
| S15 | Sprites (pilote) | en service | 3, incomplet | absent | 0 | Sprites | `sprite-rendering` | établie |
| S16 | Animation 2D | en service | 1, incomplet | 2, incomplet | 1 | Animation 2D | `animation2d` | établie † |
| S17 | Cartes de tuiles | en service | 2, incomplet | absent | 0 | Carte de tuiles | — | établie † |
| S18 | Couches de fond 2D et effets d'écran | en service | 6, incomplet | n/a | 3 | n/a | `sprite-rendering` (une exigence) | établie |
| S19 | Particules | en service | 4, incomplet | absent | 1 | Particules | — | non relevée |
| S20 | Audio | en service | 3, incomplet | 2, incomplet | 0 | Son et mixeur | — | établie |
| S21 | Vidéo MDEC | en service | 1, incomplet | n/a | 0 | n/a | — | établie |
| S22 | Cutscenes | en service | 2, incomplet | 2, incomplet | 0 | Cutscene | `cutscene-actions` | établie † |
| S23 | Dialogue et polices bitmap | en service | 3, incomplet | n/a | 1 | n/a | — | établie † |
| S24 | Écrans d'UI | partiel | 4, incomplet | 6, incomplet | 2 | Écran d'UI | `screen-editor`, `ui-screen-commands` | non relevée |
| S25 | IA : navigation et steering | en service pour la grille, non vérifié pour le steering | 2, incomplet | n/a | 0 | n/a | — | non relevée |
| S26 | IA : décision et apprentissage | non vérifié | 1, incomplet | n/a | 0 | n/a | — | non relevée |
| S27 | Utilitaires du socle | partiel | absent | n/a | 0 | n/a | — | non relevée |
| S28 | Shell de l'éditeur | en service, marqueur | n/a | 12, incomplet | 6 | n/a | — | non relevée |
| S29 | Édition du monde | en service, marqueur | n/a | 4, incomplet | 0 | Premier monde dans l'éditeur | — | non relevée |
| S30 | Play dans l'éditeur | en service | n/a | 2, incomplet | 0 | n/a | — | non relevée |
| S31 | Content Browser | en service | n/a | absent | 0 | n/a | — | non relevée |
| S32 | Pilotage à distance et automation | en service | n/a | 1, incomplet | 0 | n/a | — | non relevée |
| S33 | Démos et projets d'exemple | non lancé pendant l'audit | 2, incomplet | n/a | 0 | n/a | — | établie † (usage du SPU par `AudioDemo`) |
| S34 | Outillage du dépôt | en service (`check-docs.sh`) | absent | n/a | 0 | n/a | — | non relevée |

Compléments à la matrice :

- **Systèmes sans aucun document** : S01, S13, S27, S31, S34.
- **Outils de l'éditeur sans guide** : 28 outils ou panneaux sont inventoriés (annexe, d'après E5). N'ont aucun document dédié : l'éditeur de sprites, l'éditeur de cartes de tuiles, l'éditeur de particules, l'éditeur de matériaux, l'éditeur d'asset d'entité, le Content Browser, la hiérarchie, la Toolbox (`EditorPanelIds.Toolbox`, que `docs/editor/editor-workspace-layouts.md` cite en passant), les journaux et le lanceur de projet. Les documents de texture, de modèle statique et de clip d'animation partagent `docs/editor/asset-documents.md`. Ce constat vient des noms et des sujets des documents ; un outil peut être décrit en passant dans un document voisin.
- **Systèmes proposés sans guide** (proposition P17 du plan) : S27 et S34, revus pour les imitations PSX et les doublons seulement.

### 3.3 Répartition par type de constat

| Constat | Ce que l'audit a trouvé |
|---|---|
| Documenté et vérifié | Aucun document. Les 114 ont un commit `Verified against`, répartis sur 25 commits distincts, mais aucun ne dit comment il a été vérifié. |
| Incomplet | Les 114 documents, rattachés à 29 systèmes : aucun n'a de ligne `Verification` ; 25 portent au moins un marqueur « Unverified » (61 marqueurs) ; 50 contiennent du français. |
| Obsolète | Non mesuré. Dire qu'un document est dépassé demande de le comparer au code ; c'est le travail de la tâche de chaque système. |
| Non documenté | 5 systèmes sans document, et les outils de l'éditeur listés plus haut. |
| Fonctionnalité partielle | 21 documents en `Partial` ; marqueurs de code de la section 6.2. |
| Seulement spécifiée | 24 documents en `Design only` décrivent ce que le code ne contient pas. Aucune exigence des 5 specs n'a été trouvée sans document associé, sauf `cutscene-actions`, qui ne cite aucun document alors que les cutscenes en ont quatre. |
| Validation impossible par un agent | Le rendu sonore (un README de sample dit lui-même que l'alignement n'a pas été vérifié à l'oreille) ; les tests qui exigent un GPU réel (58 fichiers de tests nommés `*Gpu*`), dont le résultat dépend de la machine ; toute capture que l'automatisation n'atteint pas. |

## 4. Documents existants

Le détail est dans l'annexe `retrodoc-audit-existing-docs.md`. Les faits qui cadrent le tri :

- ADR-0173 dit qu'un document de `docs/engine` ou de `docs/editor` garde son chemin, parce que des commentaires de code le citent. Le même ADR permet de remplacer, dans un audit ou un ADR, le chemin d'un document déplacé : seules les citations par le code et par les specs sont une contrainte pour ce chantier, qui ne modifie ni l'un ni les autres.
- 106 des 114 documents sont cités par au moins un ADR, un audit ou une spec ; 36 sont cités par du code ; 7 sont cités par une spec.
- Seuls 8 documents ne sont cités par aucun fichier en lecture seule : `docs/editor/editor-inspector.md`, `docs/editor/world-viewport-cameras.md`, `docs/editor/world-viewport-hidden-entities-and-up-axis.md`, `docs/engine/ground-regions.md`, `docs/engine/lens-flare-component.md`, `docs/engine/project-effect-cache.md`, `docs/engine/screen-feedback-pass.md`, `docs/engine/walk-mesh.md`.

**Proposition du coordinateur pour la décision D4** : conserver en place les 114 documents, sans déplacement, fusion ni renommage, et donner un rôle à chacun. Répartition des rôles proposés : 7 guides, 52 pages liées (dont 17 à confirmer à la lecture complète), 22 références d'architecture, 6 références, 24 notes de conception, 3 journaux ou notes.

Passages « Unverified » : l'audit du 2026-11-30 en comptait 62 dans 26 documents. Aujourd'hui les documents en portent 61 dans 25 : `docs/editor/cutscene-editor.md` n'a plus son marqueur. Chaque passage sera traité dans la tâche du système de son document.

Noms de fichier en français : 4, tous dans `docs/engine/`. Ils ne sont pas renommés (décision D10).

## 5. Ce que l'automatisation peut capturer

Trois voies existent dans le code. **Aucune n'a été exécutée pendant l'audit** ; la tâche 1.10 du plan mesure ce que chacune atteint.

| Voie | Preuve dans le code | Atteint en principe |
|---|---|---|
| Pilotage à distance de l'éditeur (`--remote`) | `capture.window` et `capture.viewport` (`CasaEngine.Editor/Remote/EditorRemoteViewCommands.cs:29`, `:37`) ; `asset.open` pour cinq types (`CasaEngine.Editor/Remote/EditorRemoteAssets.cs:18`) ; `panel.list`, `panel.activate` | La fenêtre entière et le viewport ; les éditeurs de `.material`, `.particle`, `.uiscreen`, `.sound`, `.entity` ; les panneaux activables |
| Options de démarrage de l'éditeur | `--project`, `--open-asset`, `--activate-panel`, `--screenshot-out`, `--capture-delay` (`CasaEngine.Editor/EditorAutomationOptions.cs:159-412`) | Un asset ouvert au démarrage puis une capture. Les types autres que les quatre routés par `asset.open` passent par la route propre de l'éditeur : à mesurer, notamment pour `.sprite` |
| Démos | `CASAENGINE_START_DEMO`, `CASAENGINE_CAPTURE_SCREENSHOT_PATH`, `CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS` (`CasaEngine.Demos/DemosGame.cs:273`, `:1174`, `:1185`) | Une capture de chacune des 46 démos |

Deux réserves :

- Le serveur MCP `casa-editor` ne s'est pas connecté pendant la session d'audit (« Connection closed »). Le CLI `casa-editor` n'a pas été essayé.
- L'éditeur écrit dans le dossier du projet ouvert sans qu'on sauvegarde : à sa fermeture il enregistre l'état des viewports (`viewport.editor.json`, `SavePersistedViewportViewState`, `CasaEngine.Editor/GameEditor.cs:556`). La disposition des panneaux (`layout.editor.json`), elle, n'est écrite que par sa commande de sauvegarde (commentaire de la ligne 555). D'où la décision D19 : il n'ouvre que des copies temporaires, comme le fait `Tools/automation-smokes.sh` avec `Projects/SampleProject`.

## 6. Écarts et problèmes consignés

Rien de cette section n'est corrigé par l'audit.

### 6.1 Build et tests

- Un test en échec dans la référence (section 2).
- 753 avertissements de build au total des deux solutions (304 et 449). `CS8632` est le code le plus fréquent des deux builds : 197 et 440 lignes d'avertissement distinctes.

### 6.2 Marqueurs d'implémentation incomplète relevés

| Système | Emplacement | Constat |
|---|---|---|
| S05 | `CasaEngine/Framework/Physics/Bepu/BepuPhysicsEngine.cs:417`, `:422` | `NotImplementedException` (`NearBodyWorldRayCast`, `WorldRayCast` d'après E1 ; lignes vérifiées) |
| S05 | `CasaEngine/Framework/Application/Components/Physics/PhysicsDebugDrawComponent.cs:20`, `:50` | `NotImplementedException` (`Draw3dText`, `ReportErrorWarning` d'après E1 ; lignes vérifiées) |
| S05 | `CasaEngine/Framework/Scene/Entities/Components/PhysicsBaseComponent.cs:204` | Commentaire « TODO bug : use localMatrix + Actor matrix to calculated the right position of the root component » |
| S27 | `CasaEngine/Core/Collections/PriorityQueue.cs:372` | `NotImplementedException` ; `IPriorityQueue`, `PriorityQueue` et `UniquePriorityQueue` portent `[Obsolete]`, qui renvoie à `System.Collections.Generic.PriorityQueue` |
| S02 | `CasaEngine/Framework/Scene/World/World.cs:617`, `CasaEngine/Framework/Scene/Spatial/Octree/OctreeNode.cs:292` | Deux TODO ; `[Obsolete]` sur un membre de `EntityComponent` (`EntityComponent.cs:56`) et sur `Entity.UpdatesEnabled` (`Entity.cs:284`) |
| S24 | `CasaEngine/Framework/UI/Backend/MonoGame/` | 16 `NotImplementedException` dans quatre fichiers : `CasaDrawTransaction.cs` (4 : lignes 531, 548, 586, 640), `CasaDrawStateController.cs` (2), `Primitives/CasaLegacyShapeRenderer2D.cs` (8), `CasaMonoGameRenderInterop.cs` (2). L'exploration E4 n'avait relevé que les quatre premières ; le décompte vient d'une recherche du coordinateur. |
| S20 | `CasaEngine/Framework/Assets/Loaders/SoundEffectLoader.cs:23` | `[Obsolete]` qui renvoie à `AudioClipLoader` (ADR-0055) ; absent de `AssetLoaderRegistry`, d'après E3 |
| S13 | `CasaEngine/Framework/Rendering/Models/RiggedModel.cs:11-17` | Bloc de commentaire TODO (« lots to do still and think about ») |
| S03 | `CasaEngine/Framework/Rendering/BackBufferPresenter.cs:43-46` | Branche vide dont le commentaire annonce le remplissage du letterbox |
| S10 | `CasaEngine/Framework/Rendering/ForwardRenderPipeline.cs:90-94` | `Initialize` au corps vide |
| S28 | `CasaEngine.Editor/GameEditor.cs:673` | L'entrée de menu « About CasaEngine » a un gestionnaire vide |
| S29 | `CasaEngine.Editor/Runtime/DebugTools/AxisComponent.cs:71` | TODO sur le calcul selon la taille de l'écran |
| S07 | `CasaEngine.DotNetCompiler` | Aucun appelant en production trouvé par E6 |
| S33 | `CasaEngine.Launcher` | `Main` utilise `args[0]` sans contrôle, d'après E6 |
| S33 | `CasaEngine.Demos/Content/PsxBackdropLayers/` | Cinq PNG copiés par le projet, qu'aucun code ne référence, d'après E7 |

Deux points de l'éditeur sont à vérifier plutôt qu'à consigner comme défauts : `SaveCurrentProject` n'appelle aucune sauvegarde nommée pour les documents de carte de tuiles ni pour les clips d'animation (E5 n'a pas cherché un autre chemin de sauvegarde) ; les entrées « Add », « Add here » et « Wrap in » du menu d'action des cutscenes ont un gestionnaire vide, ce qui est probablement la forme d'une entrée de sous-menu.

### 6.3 Documentation et règles

- `docs/editor/README.md` dit `editor-inspector.md` « Partial » ; l'en-tête du document dit « Implemented », et la description du README contredit le corps du document.
- `docs/editor/ui-screen-editor/` est un sous-dossier de thème, alors qu'ADR-0173 dit que les thèmes sont des sections du `README.md`. ADR-0173 ne cite pas ce dossier. Son `README.md` n'a pas d'en-tête.
- ADR-0173 est encore en statut `Proposed`.
- `CLAUDE.md` (ligne 8), `AGENTS.md` §8 et `openspec/config.yaml` (action `independent-review`) citent les rôles de Pilotfish (`scout`, `mech-executor`, `executor`, `verifier`…), qui n'est plus installé.
- `AGENTS.md` §5 dit que les documents de `docs/` sont en anglais. La plupart des 53 audits existants sont en français. L'auteur a tranché pour ce chantier : audits en français (décision D18).
- Les prompts du chantier annonçaient 20 sous-dossiers dans `Projects/` ; il y en a 23.

### 6.4 Environnement de travail

- Pas d'index CodeGraph dans ce worktree pendant les explorations. L'index a été construit après elles, le 2026-12-22, à la demande de l'auteur (3 675 fichiers, 98 663 nœuds) ; les revues par système pourront s'en servir.
- Serveur MCP `casa-editor` non connecté pendant la session.
- Un changement OpenSpec en cours, `add-sprite-scale-rotation-tween` (0 tâche faite sur 8), modifie le système pilote.

## 7. Imitations du matériel PSX : point de départ

Ce n'est pas le rapport demandé : c'est la liste de départ que les revues par système confirmeront, complèteront ou écarteront. Le détail, avec `chemin:ligne` et citations, est dans l'annexe des systèmes.

**Mentions établies par le code ou ses commentaires**

- **Sprites (S15)** : `SpriteRendererComponent.DrawPsxQuad` (ADR-0068), le shader `CasaEngine/Content/Shaders/PsxQuad.fx`, `SpritePsxSemiTransparency` (ADR-0051), les modes de `SpriteBlendMode` commentés « PSX "Average" blend mode » et « PSX GPU additive blend ».
- **Couches de fond et effets d'écran (S18)** : `CellularLayerService` (« the cellular mode of Alundra's backdrop layers », « the PSX signed-division rounding correction », renvoi à un `GraphicManager.cs:988-997` extérieur au dépôt) ; `PsxSemiTransparency` des couches défilantes et cellulaires ; `EffectQuad` (« One free PS1 textured quad »).
- **Audio (S20)** : `CasaEngine/Framework/Audio/Psx/PsxSpu.cs`, émulation du SPU écrite à partir de psx-spx (24 voix ADPCM, 512 Ko de RAM, réverbération).
- **Vidéo (S21)** : décodeur MDEC écrit à partir de psx-spx (`MdecBitstreamDecoder`, `MdecFrameDecoder`), format `.mdecvideo` (ADR-0128).
- **Déplacement du personnage (S06)** : `CharacterControllerComponent.cs:1011-1013`, commentaire « (decompiled EntityManager.SetEntityDimensions… » qui décrit la boîte de collision d'origine « in 16.16 fixed point ».
- **Physique (S05)** : `CasaEngine/Engine/Physics/SimulationSpacePolicy.cs:169`, commentaire « The original engine keeps its positions in 16.16 and truncates only at render time » : l'arrondi de la position de rendu reproduit celui du moteur d'origine. Relevé par la relecture indépendante, pas par les explorations.
- **Animation (S14, S16)** : `FootLockController` et `FootLockSettings` nomment la PSX ; `AnimatedSpriteComponent` est rattaché à ADR-0069. Le contenu de ces mentions reste à lire.

**Mentions établies à lire** (signe `†` de la matrice : elles nomment la PSX sans dire que le moteur imite le matériel) : les lecteurs glTF (« PSX-style exports », textures « pixel-art / PSX »), `EditorAssetJsonSerializer.cs`, et 19 documents de `docs/engine/` avec son `README.md`, 1 document de `docs/editor/` et 35 fichiers de `docs/decisions/` (34 ADR et le `README.md`) qui contiennent un des motifs cherchés. La recherche de E10 a des faux positifs connus : « PlayStation4 » et « PlayStation5 » dans `CasaEngine.Shaders/TargetPlatform.cs` sont des plateformes cibles.

**Soupçons, non établis**

- Compteurs de frames des couches : `AnimFrameTimer` et `AnimFrameCounter`, incrémentés une fois par tick.
- `ScreenEffectService.StartFadeFrames` : durée comptée en appels de `Update`.
- Actions de cutscene `WaitFrames` et `FadeScreenFrames`, `PlayElapsedFrames`, et l'horloge avancée par le jeu (`StepsPerSecond`, `Step`, ADR-0304).
- Coroutine `WaitForFrames`.
- `AnimatedTile._frameDurations` et `GltfRiggedModelReader.DefaultAnimatedFramesPerSecond`.

`openspec/config.yaml` porte depuis le 2026-12-22 une décision de l'auteur : tout composant et toute action avancent avec le temps écoulé, jamais avec un nombre de frames. Ces features s'en écartent ; que leur origine soit la PSX reste une hypothèse à confirmer par l'auteur. Aucun identifiant ne porte le nom d'une virgule fixe (`FixedPoint`), mais quatre commentaires la nomment : les deux cités plus haut (S05, S06), `CasaEngine/Framework/Rendering/ScreenEffects/ScreenEffectService.cs:14` (« the PSX fidelity rules (16.16 fixed… ») et `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerSettings.cs:121` (« a script-driven body stepping by one fixed-point unit », S06). Cette recherche est celle du coordinateur et de la relecture, sur les motifs `16\.16` et `fixed-point` ; elle n'est pas exhaustive. Le décalage `>> 12` n'apparaît que dans `PsxSpu.cs`.

Rien n'a été trouvé dans `Projects/`, `Tools/`, `GizmoTool`, `CasaEngine.Launcher`, `CasaEngine.Compiler`, `CasaEngine.DotNetCompiler` ni `CasaEngine.AposShapes`.

## 8. Doublons : point de départ

Même statut : des candidats relevés par les explorations, aucun confirmé. L'annexe des systèmes les liste par système. Les plus nets :

- **Implémentations parallèles d'un même besoin** : les comportements de steering en deux séries (`*SteeringBehaviorRuntime` et `SteeringsBehaviors/*`) ; `GridPathfinder2D` et `AStarSearch` ; `WorldMessageBus` et `MessageManagerHandler` ; `FzSet` et `FuzzySet` ; `ScreenStack` et `GameScreenManager` ; `AudioMixer` et `SoftwareMixer` ; `PsxSpuReverb` et `ReverbEffect` ; `WavDecoder` et `WavStreamReader` ; `AudioClipLoader` et `SoundEffectLoader`.
- **Deux bibliothèques pour une tâche** : `System.Text.Json` et Newtonsoft pour la sérialisation.
- **Variantes en temps et en frames d'une même action** : `Wait` et `WaitFrames`, `FadeScreen` et `FadeScreenFrames`.
- **Rendu** : `SkyPass` et `SkyBackgroundViewPipeline` ; `LegacySkyCube.fx` et `SkyCubemap.fx` ; `ProceduralSkyEnvironmentGenerator` et `ProceduralSkyCubeFactory` ; `ScreenFeedbackService` et `FrozenFrameService`, qui conservent tous deux l'image précédente.
- **Socle** : files de priorité, empaqueteurs de rectangles, mappings de boutons, `AssemblyManager` et `ScriptAssemblyHost`, `CharacterController` et `CharacterMotionSystem`.
- **Éditeur** : cinq panneaux de hiérarchie, trois timelines, les couples vue et panneau d'inspecteur (Animation2D, cutscene), `AssetPreviewPanel` et `TextureAssetDocumentPanel`, `EditorScriptBuildService` et `DotNetDynamicScriptController`.
- **Démos et samples** : dix paires proches, dont quatre samples vidéo qui partagent le même clip.

Le code dit lui-même de `CellularLayerService` et `ScrollingLayerService` qu'ils forment « a parallel pair, not an extension » : c'est un parallélisme assumé, à faire juger par l'auteur.

## 9. Suite

Les décisions de l'auteur (D1 à D21), les propositions du coordinateur (P1 à P21), les tâches et les questions ouvertes sont dans `openspec/changes/retrodocument-engine-and-editor/` (`proposal.md`, `design.md`, `tasks.md`). Aucune tâche de ce plan ne commence avant l'approbation de l'auteur.
