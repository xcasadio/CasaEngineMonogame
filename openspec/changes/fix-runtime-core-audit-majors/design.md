## Context

Vingt-six défauts locaux, lus sur `56f758009`. Les faits, les lignes et les trois défauts écartés sont dans `proposal.md`.

## Goals / Non-Goals

**Goals:** montrer les erreurs une fois, nommer leur cause, garder le jeu en marche quand c'est possible.

**Non-Goals:** refactor, changement de format, manette par joueur, déplacement du rechargement à chaud.

## Decisions

### Application et éditeur

- **S01-D5** : une option facultative de `GameplayExecutionPolicy`, comme `RefusesDemoWorlds`, allumée seulement dans `EditorSimulation` et `EditorFullGame`, les deux règles du Play (`EditorPlaySessionController.cs:101-103`). Allumée, `Draw` laisse sortir l'exception après son `finally`, et le `catch` déjà écrit de `GameEditor` arrête le Play. Éteinte, l'erreur est écrite une fois par type et message, dans une mémoire bornée, sans allocation quand rien n'échoue. Autre choix écarté : un événement, qui ferait deux chemins d'arrêt.
- **S01-D3** : l'asset est cherché avant `Clear`. S'il manque, le nom en attente est effacé, puis la même exception est levée. Un jeu qui ne l'attrape pas s'arrête comme aujourd'hui.
- **S02-D6** : `TryLoadAsset(..., out string error)`, comme `TextureAssetDocumentPanel`. L'appelant de `GameEditor.Remote.cs:461` suit.
- **S01-D4** : listes conservées et tri stable par insertion. À `DrawOrder` égal, l'ordre ne change pas. La copie des vues protège contre une modification pendant la boucle : elle est gardée, dans une liste réutilisée.
- **S01-D2** : documentation seule. Un appel différé casserait `SandBoxGame.cs:47`, qui donne son monde avant le premier chargement.
- **S07-D13** : le `try/catch` réservé au Release disparaît ; `GameEditor.cs:3260-3264` affiche déjà l'erreur.

### Données

- **S09-D1** : lectures par objet et clé, **internes** au moteur, à côté des anciennes, dont les signatures ne changent pas. Deux formes : obligatoire (refus qui nomme la clé, sa valeur et l'objet) et facultative (valeur par défaut et un avertissement). Une valeur d'énumération hors de la liste est une valeur fausse. `Texture.Load` sert de premier usage.
- **Règle, à écrire en ADR** : est refusé ce qui n'a pas de sens sans la valeur (identifiant, type, asset désigné). Le reste prend sa valeur par défaut, avec un avertissement par chargement.
- **S02-D5** : `script_class_name` absent vaut « pas de script ». `CasaEngine.Demos/Content/DefaultWorld.world`, qui ne l'a pas, se charge alors.
- **S03-D5, S10-D6, S11-D2** : les bornes actuelles restent ; l'avertissement part au chargement seulement, jamais dans un réglage par code ni à chaque image.
- **S09-D3** : deux entrées strictement égales, trace courante d'une fusion git, n'en font qu'une, avec un avertissement. Deux assets différents pour un même identifiant sont refusés, comme un `asset_infos` qui n'est pas une liste : continuer ferait perdre des entrées à l'enregistrement suivant.

### Rendu et vues

- **S10-D5** : l'objet est sauté et nommé par son maillage et son matériau ; `RenderItem` ne connaît pas l'entité. Un avertissement par maillage.
- **S10-D4** : la taille refusée est retenue ; une autre taille est essayée. L'avertissement donne la taille demandée. Non vérifié : que MonoGame lève bien un des trois types attrapés ; le test passe donc par une création injectée.
- **S10-D2** : petite réserve privée, une cible par taille, libérée après quelques images sans usage. `RenderTargetPool.Acquire` (`:59-63`) ne permet pas de choisir `PreserveContents`, dont cette cible a besoin ; changer cette API n'est pas nécessaire.
- **S03-D3** : suppression de `BackBufferPresenter` et de `PresentMode`, qui ne sert qu'à lui. `ScreenFeedbackWindowGpuTests.cs:406` s'en sert comme exemple de présentateur sans portée `Window` : le remplacer par un petit présentateur du test. `VirtualResolutionPresenter` fait le travail utile.
- **S03-D4** : textes refaits toutes les 0,5 s, au rythme des images par seconde. Fait foi : le temps écoulé, pas le nombre d'images.
- **S11-D1** : remise des états avec `GraphicsStateGuard`, déjà utilisé par le moteur, si son coût est nul en mémoire ; sinon les trois états à la main. Aucun effet visible trouvé : dernière de sa voie.

### Entrées et physique

- **S04-D3 et S04-D4** : `InputMapping` retient l'état de ses sources par appareil (clavier, souris, manette), image précédente comprise. `PlayerInput.GetButtonState` laisse de côté le clavier quand `InputRouter.IsKeyboardCapturedByUI` est vrai pour la vue du joueur, et la souris quand `IsMouseHandledByUI` l'est ; la manette reste toujours lue. Les axes et la molette de la souris suivent la règle du clic. Le filtre ne regarde que la prise par l'interface, pas `IsKeyboardAvailable` : un joueur sans vue attribuée garde le comportement actuel. Fin de la prise avec la touche ou le bouton encore tenu : pas de « vient d'être pressée ». Une seule recherche par lecture ; `ButtonState` reste une classe, car c'est un type public. ADR-0027 a déjà décidé la règle.
- **S05-D2** : un avertissement par composant à la création du corps, avec le nom de l'entité. Dans l'éditeur, passer à Dynamic avec une masse nulle met la masse à 1 ; une seule annulation rend les deux valeurs. Un fichier chargé n'est jamais modifié.

### Parallélisme

Sept voies sans fichier de code, de test ni de document commun.

| Voie | Tâches | Fichiers principaux |
|---|---|---|
| A | 1.1 à 1.5 | `CasaEngineGame`, `GameManager`, `GameplayExecutionPolicy`, `GameEditor`, `EntityAssetEditorPanel` |
| B | 2.1 à 2.4 | `ViewTransparentQueue`, `ShadowPass`, `RenderPipeline` |
| C | 3.1 à 3.4 | `JsonHelper`, `Texture`, `World`, `Entity`, `SceneComponent`, `AssetCatalog` |
| D | 4.1 à 4.6 | caméras, `ShadowSettings`, `ColorPipelineSettings`, `WorldEnvironmentSettings`, `PanoramaEnvironmentGenerator`, `DebugOverlay`, `SkyBackgroundViewPipeline` |
| E | 5.1, 5.2 | `PlayerInput`, `InputMapping`, `InputMappingManager`, `KeyButton` |
| F | 6.1, 6.2 | `PhysicsBaseComponent`, `PhysicsComponentEditor` |
| G | 7.1 | `EditorProjectAuthoringService` |

Une seule attente entre voies : 4.2 et 4.3 après 3.1. `tasks.md`, `docs/documentation-coverage.md` et l'index des ADR sont écrits par plusieurs voies, sur des lignes distinctes. Les tests graphiques ne tournent jamais en même temps.

### Ordre avec les autres changements

| Changement | Ordre | Fichiers communs |
|---|---|---|
| `fix-audit-leftovers` | avant celui-ci | `GameManager`, `RenderPipeline`, `AssetCatalog`, `GameEditor`, guides |
| `fix-editor-file-safety` | avant celui-ci | `docs/architecture/assets.md` |
| `fix-content-runtime-audit-majors` | 3.1 avant sa 5.4 ; `GameEditor` jamais en même temps | `JsonHelper`, `GameEditor` |
| `fix-editor-and-ui-audit-majors` | sa voie C et notre voie C l'une après l'autre ; de même sa voie D et notre voie A | `World`, `GameEditor` |
| `remove-unused-ai-code` | libre | aucun connu |
| branche du moteur non fusionnée, actions par joueur et suites de touches (`436f4d624`) | à fusionner avec soin, dans un sens ou l'autre | `PlayerInput`, `InputMapping`, `InputMappingManager` (voie E) |

L'ordre commun aux quatre changements est dans `openspec/changes/fix-editor-file-safety/ordre-execution.md`.

## Risks / Trade-offs

- Un Play qui survivait à une erreur de dessin s'arrête → c'est la décision de l'auteur ; hors Play et dans un jeu, rien ne s'arrête.
- Une exception de dessin peut laisser un `SpriteBatch` ouvert, et l'image suivante lève alors une autre erreur → mémoire de plusieurs erreurs, pas seulement de la dernière.
- Des fichiers refusés se chargent maintenant avec une valeur par défaut → un avertissement nomme chaque clé ; identifiants, types et assets restent refusés.
- Un catalogue déjà abîmé, chargé vide aujourd'hui, est refusé → message avec le fichier.
- Une action liée au clavier ne part plus quand un élément d'interface a le focus clavier (champ, bouton de menu), manette branchée → voulu ; un jeu qui lit `InputMappingManager` directement ne change pas.
- Une action liée à la souris ne part plus quand le pointeur est sur l'interface, avec ou sans manette → voulu. `UIRoot.IsPointerOverUI` compte tout élément survolé : non vérifié pour un affichage de jeu qui couvre l'écran sans être cliquable. La tâche le teste ; s'il bloque les clics, elle passe en ⚠️.
- Un code extérieur inconnu qui utiliserait `BackBufferPresenter` ne compile plus → aucun trouvé, ADR.

## Migration Plan

Aucune donnée à migrer. Chaque tâche est un commit, annulable seul.

## Open Questions

Dans « Points ouverts » de `tasks.md`.
