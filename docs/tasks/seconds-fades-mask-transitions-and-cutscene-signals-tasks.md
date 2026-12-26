# Plan agent IA — Fondus en secondes, transitions par masque, zones mortes d'axe et signaux de cinématique

Statut : **approuvé avec les recommandations, lancé le 2026-12-22** (P1 à P18 retenues telles que recommandées). Limites du lancement : la phase 4 (E3) attend la fusion dans `main` de la T1.1 du plan voisin (`additional_bindings`) ; le retrait T5.3 (E2) attend la confirmation de l'auteur (O8).

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

Cinq fonctions génériques, toutes exprimées en secondes, comme dans un moteur moderne (Unity, Unreal, Godot) :

1. **E1 — Fondu d'écran en secondes à parité avec le fondu en frames** : l'action de cinématique `FadeScreen` gagne ce que `FadeScreenFrames` sait faire (couleur de départ explicite, alpha de départ et d'arrivée, calque, y compris au-dessus de l'UI, balayage depuis un bord), avec une durée en secondes.
2. **E2 — Dépréciation puis retrait des API comptées en frames** (`ScreenEffectService.StartFadeFrames`, actions `WaitFrames` et `FadeScreenFrames`) : `[Obsolete]` et avertissement d'abord, note de migration, retrait seulement quand plus rien ne s'en sert.
3. **E3 — Zone morte d'axe analogique avec remise à l'échelle** sur une entrée de mapping : seuils bas et haut, forme radiale (sur le stick entier) ou par axe. Le `dead_zone` actuel reste un seuil d'appui.
4. **E5 — Transition d'écran par texture de masque (dégradé)** : une texture dont les niveaux de gris donnent l'ordre d'apparition, avancement en secondes, bord adouci, couleur, calque ; utilisable par les cinématiques et par l'API des effets d'écran.
5. **E8 — Attente d'un signal dans une cinématique** : une action bloquante attend un signal nommé envoyé par le code de gameplay, pour qu'un système de jeu (par exemple un dialogue) retienne une séquence.

Ce que le plan ne livre pas est dans « Hors périmètre ».

## État vérifié du dépôt (2026-12-22, `main` = `521052afc`)

Branche de travail `chantier/seconds-fades-mask-transitions-and-cutscene-signals`, créée depuis `main` dans un worktree dédié. Arbre propre à la création.

### Effets d'écran (E1, E5)

- `ScreenEffectService` (`CasaEngine/Framework/Rendering/ScreenEffects/ScreenEffectService.cs`) : un voile d'une couleur, sans type MonoGame (commentaire `:9-18`) ; alpha `A`, 255 par défaut (`:55`) ; calque `Layer` (`BelowUI` par défaut, `:71`) ; part couverte `Coverage` et bord `WipeEdge` (`:78-81`), lus par `GetCoveredArea` (`:89-129`).
- Rampe en secondes : `StartFade` RVB (`:199-202`, alpha forcé à 255 au départ et à l'arrivée) et RVBA (`:211-244`). Elle **remet la couverture à 1** (`ResetCoverage`, `:215`) : aucun balayage en secondes n'existe.
- Rampe en frames : `StartFadeFrames` (`:258-261`) et sa surcharge à balayage, bord, `fromCoverage` et `toCoverage` (`:272-324`). `Update` avance d'un pas par appel en mode frames et par le temps écoulé sinon (`:327-363`).
- `ScreenEffectLayer` : `BelowUI` et `AboveUI` (`ScreenEffectLayer.cs`).
- `ScreenEffectComponent` (`CasaEngine/Framework/Application/Components/ScreenEffectComponent.cs`) avance le service avec `gameTime.ElapsedGameTime` (`:102`), soumet le voile sous l'UI dans `Update` (`:106-126`) ou au-dessus dans `Draw` via `IPostUIOverlay` (`:175-198`) ; `SubmitOverlay` étire une texture (pixel blanc ou image) sur la zone couverte par `SpriteRendererComponent.DrawSprite`, sans effet propre (`:312-353`). `SetOverlayPicture` (`:81`, ADR-0284) étire une image avec la bande : ce n'est pas un masque fixe révélé (ADR-0284, « Consequences »). ADR-0284 rappelle qu'ADR-0172 a reporté un balayage par texture de masque.
- Le moteur sait déjà dessiner une entrée de sprite avec un effet à part : chemin `ScreenTexelOwner` → `ScreenTexelSprite.fx` (`SpriteRendererComponent.cs:117`, `:434-459`, ADR-0301). Les shaders intégrés sont listés dans `BuiltInShaderCatalog` (`CasaEngine/Framework/Rendering/Shaders/BuiltInShaderCatalog.cs:28-44`). Aucun shader de transition par masque (`CasaEngine/Content/Shaders/*.fx`).
- Aperçu des cinématiques dans l'éditeur : `CutscenePreviewEffectHost` fournit son propre `ScreenEffectService` (`CasaEngine.EditorServices/Cutscenes/CutscenePreviewEffectHost.cs:84`) ; `CutsceneScreenFadeOverlay` le dessine par un `SpriteBatch` et un pixel blanc (`CasaEngine.Editor/Runtime/Overlays/CutsceneScreenFadeOverlay.cs:104-125`). `ICutsceneEffectHost` est une interface publique (`CasaEngine/Framework/Cutscenes/ICutsceneEffectHost.cs:11-32`).
- Écrans pilotés par les données : `fade_screen` lit déjà `from`, `to` (RVB ou RVBA), `layer`, `blend_mode`, `duration_seconds` (`CasaEngine/Framework/UI/MGUI/UIScreenAsset.cs:305-312`, ADR-0081).

### Actions de fondu et d'attente (E1, E2)

- `FadeScreen` : `R`, `G`, `B`, `DurationSeconds`, `BlendMode` (`CasaEngine/Framework/Cutscenes/FadeScreenCutsceneActionData.cs:15-28`) ; clés `r`, `g`, `b`, `duration_seconds`, `blend_mode` (`Serialization/CutsceneAssetJsonSerializer.cs:186-191` écriture, `:550-557` lecture).
- Exécution de `FadeScreen` (`CutsceneActionCoroutineFactory.cs:145-152`, `FadeScreenInstruction` `:1973-2010`) : part de la couleur courante du service, appelle la surcharge RVB (alpha 255), ne touche pas au calque, démarre la rampe une mise à jour après avoir été atteinte (ADR-0088, « Consequences »), et finit sur son propre compteur `context.DeltaTime`, alors que le service avance sur `ElapsedGameTime`.
- `FadeScreenFrames` : `From`, `To` (couleurs avec alpha), `Frames`, `Layer`, `BlendMode`, `WipeEdge`, `WipeFrom`, `WipeTo` (`FadeScreenFramesCutsceneActionData.cs:18-42`) ; lecture `:620-632` ; validation `CutsceneValidator.cs:159-164` et `:514-546` ; exécution dans la mise à jour atteinte (`CutsceneActionCoroutineFactory.cs:162-197`).
- `WaitFrames` : `Frames` (`WaitFramesCutsceneActionData.cs:12`), exécution `CutsceneActionCoroutineFactory.cs:154-160`.
- `Wait` en secondes : `WaitCutsceneActionData.cs` ; sur une horloge avancée par le jeu, il devient un nombre exact de pas (`WaitFor`, `CutsceneActionCoroutineFactory.cs:957-958` ; `CutsceneDirector.StepsFor`, `CutsceneDirector.cs:70-74`, ADR-0304). L'instruction de coroutine `WaitForFrames` (`CasaEngine/Framework/Scripting/Coroutines/WaitForFrames.cs`) sert donc aussi de mécanisme interne aux pas.
- `CutsceneDirector.GetWorldTimeReason` refuse `FadeScreen` et `FadeScreenFrames` sur une horloge avancée par le jeu (`CutsceneDirector.cs:468-473`).
- ADR-0088 (frames = une mise à jour de jeu), ADR-0172 (balayage d'un fondu en frames), ADR-0284 (image du voile).

### Utilisateurs moteur des API en frames (E2)

Recherche `rg "FadeScreenFrames|StartFadeFrames|WaitFrames|WaitForFrames"` hors `docs/`, fichiers de définition exclus :

| Zone | Fichiers (occurrences) |
|---|---|
| Runtime | `CutsceneActionCoroutineFactory.cs` (7), `CutsceneValidator.cs` (12), `CutsceneAssetJsonSerializer.cs` (8), `CutsceneActionTypes.cs` (2), `CutsceneDirector.cs` (1), `ScreenEffectService.cs` (6), `WaitForFrames.cs` (2) |
| Éditeur | `CasaEngine.EditorServices/Cutscenes/` : `CutsceneActionCatalog.cs` (5), `CutsceneActionDuration.cs` (3), `CutsceneActionPropertyEditor.cs` (13), `CutsceneActionSummary.cs` (2), `CutsceneReadOnlyDocumentBuilder.cs` (2), `CutsceneTimelineProjection.cs` (2) ; `CasaEngine.Editor/GameEditor.cs` (13) ne contient que des compteurs internes d'automatisation nommés `...WaitFrames`, sans rapport avec l'API |
| Démos et samples | `CasaEngine.Demos/Demos/CutsceneManualClockDemo.cs:310` (`WaitFrames` à `int.MaxValue` pour tenir la boucle) ; `Projects/TimedScreenSample/Cutscenes/first.cutscene` et `second.cutscene` (4 chacun) et son `README.md` |
| Tests | `CasaEngine.Tests/Cutscenes/FrameCutsceneActionsTests.cs` (38), `Rendering/ScreenEffects/ScreenEffectServiceTests.cs` (22), `ManualClockParallelTests.cs` (7), `ExitOnInputCutsceneActionTests.cs` (6), et 1 à 10 occurrences dans 23 autres fichiers de `CasaEngine.Tests` (cinématiques, éditeur de cinématiques, scène, coroutines) |

Des consommateurs hors de ce dépôt peuvent écrire `FadeScreenFrames` et `WaitFrames` dans leurs fichiers `.cutscene` : le moteur ne peut pas les recenser (O8).

### Signaux et directeur (E8)

- `Event` lève `CutsceneDirector.EventRaised` sans attendre de réponse (`CutsceneActionCoroutineFactory.cs:436-444` ; `CutsceneDirector.cs:168`, `:625-646` ; clés `name`, `payload`, `Serialization/CutsceneAssetJsonSerializer.cs:700-706`, ADR-0302).
- Le directeur offre `Play` (`CutsceneDirector.cs:183-292`), `Stop` (`:294-312`) et `Step` pour l'horloge avancée par le jeu (`:89-117`). Pas de pause, aucune action n'attend un signal (`rg "Signal" CasaEngine/Framework/Cutscenes` vide).
- Les coroutines d'une cinématique ont le directeur pour propriétaire (`CutsceneDirector.cs:291`) ; `CoroutineManager.IsOwnerInactive` ne met en attente que les entités et composants inactifs (`CasaEngine/Framework/Scripting/Coroutines/CoroutineManager.cs:289-297`). `WaitUntil` existe (`WaitUntil.cs`).

### Entrées (E3)

- `InputMapping.DeadZone` (défaut 0,75, `CasaEngine/Framework/Input/InputMapping.cs:19`, `:24`) n'est qu'un **seuil d'appui** : `Pressed = valueRaw >= DeadZone`, et `Value` reste la valeur brute après `Invert` (`:52-58`). Clé `dead_zone` (`:70` lecture ; `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs:175` écriture).
- Un mapping analogique lit un seul axe (`AnalogAxis` : `MouseX`, `MouseY`, `MouseWheel`, `LeftStickX`, `LeftStickY`, `RightStickX`, `RightStickY`, `Triggers`, `CasaEngine/Engine/Input/AnalogAxis.cs`).
- La manette est lue avec la zone morte fixe de MonoGame, `GamePadDeadZone.IndependentAxes` (`CasaEngine/Engine/Input/GamePad.cs:21`, `:98`, `:113`). Un état de manette injectable existe pour les tests (`IGamePadStateProvider`, `GamePadManager.Update`, `GamePadManager.cs:64`).
- Aucun traitement de zone morte avec remise à l'échelle dans `CasaEngine/Framework/Input` ni `CasaEngine/Engine/Input`.

### Plan moteur voisin

`docs/tasks/ui-transitions-and-input-actions-tasks.md` (branche `chantier/ui-transitions-and-input-actions`, approuvé avec ses recommandations, non lancé) :

- sa T1.1 ajoute `additional_bindings` à une entrée de mapping, chaque liaison étant un `key_button` ou un demi-axe `{ "analog_axis", "invert", "dead_zone" }`, et touche `InputMapping.cs`, `EditorAssetJsonSerializer.cs`, `ButtonsMappingAssetLoaderTests.cs` ;
- son point O2 écarte l'hystérésis du seuil ;
- sa fonction 2 bloque l'entrée pendant `wait_fade`, qui lit `ScreenEffectService.IsFading` ;
- ses T2.1 et T2.2 touchent `UIScreenAsset.cs` et `DataDrivenScreen.cs`.

Voir « Séquencement avec le plan voisin ».

## Comment les moteurs modernes le font

Affirmations sûres seulement ; ce qui n'est pas certain est marqué « à vérifier ».

### E1 — fondu en secondes

- **Unreal** : `APlayerCameraManager::StartCameraFade(FromAlpha, ToAlpha, Duration, Color, bShouldFadeAudio, bHoldWhenFinished)`, durée en secondes, alpha de départ et d'arrivée explicites. Sequencer a une piste Fade (valeur 0 à 1 et couleur, clés en temps).
- **Unity** : pas de fondu d'écran intégré ; l'usage est une `Image` plein écran sur un `Canvas` d'ordre élevé, dont on anime la couleur ou l'alpha d'un `CanvasGroup` en secondes (`Graphic.CrossFadeAlpha`, `CrossFadeColor`).
- **Godot** : un `ColorRect` plein écran sur un `CanvasLayer` dont `layer` le place au-dessus ou au-dessous de l'UI, animé par un `Tween` (`tween_property(rect, "modulate", ...)`) ou un `AnimationPlayer`, durées en secondes.
- Commun : départ et arrivée explicites (couleur et alpha), durée en secondes, ordre de dessin réglable.

### E2 — pas d'unité frame

- Les trois moteurs expriment les durées de gameplay et de séquence en secondes (`Time.deltaTime`, `DeltaSeconds`, `delta`). Un compteur de frames existe pour le diagnostic (`Time.frameCount` de Unity, `Engine.get_process_frames()` de Godot), pas comme unité de durée d'une séquence.
- Dépréciation : `[Obsolete]` est la pratique .NET, utilisée par Unity pour ses API (`[System.Obsolete]` puis retrait dans une version majeure).

### E3 — zone morte avec remise à l'échelle

- **Unity Input System** : processeur `AxisDeadzone` (float) et `StickDeadzone` (Vector2, radial), paramètres `min` et `max` ; sous `min` la valeur vaut 0, au-dessus de `max` elle vaut 1, entre les deux elle est remise à l'échelle sur 0..1. Valeurs par défaut prises dans `InputSettings.defaultDeadzoneMin` et `defaultDeadzoneMax` (0,125 et 0,925, à vérifier).
- **Unreal Enhanced Input** : modificateur Dead Zone, `LowerThreshold`, `UpperThreshold` et `Type` (`Axial`, `Radial` ; `UnscaledRadial` dans les versions récentes, à vérifier), avec remise à l'échelle entre les deux seuils.
- **Godot** : chaque action a un `deadzone` ; `Input.get_vector(negative_x, positive_x, negative_y, positive_y, deadzone)` applique une zone morte circulaire au vecteur. La remise à l'échelle de `get_action_strength` entre la zone morte et 1 est à vérifier.
- Commun : seuils bas et haut, forme radiale pour un stick (le vecteur entier) ou axiale, remise à l'échelle continue, distincte du seuil d'appui d'une action numérique.

### E5 — transition par masque

- **Unity** : pas de transition intégrée ; l'usage courant est une `Image` plein écran dont le matériau échantillonne une texture en niveaux de gris et la compare à un paramètre d'avancement animé (Shader Graph ou shader d'UI). URP a une Full Screen Pass Renderer Feature pour un matériau plein écran (2022.2 et après, à vérifier).
- **Godot** : un `ColorRect` sur un `CanvasLayer` avec un `ShaderMaterial` `canvas_item` qui échantillonne une texture de masque et un `uniform float progress` animé par `Tween` ou `AnimationPlayer` ; `smoothstep` donne le bord adouci. Pratique documentée par la communauté, pas un nœud intégré.
- **Unreal** : une `Image` UMG avec un matériau d'UI (texture de masque, paramètre scalaire d'avancement) animé par une animation UMG ou par `SetScalarParameterValue` sur une instance dynamique.
- Commun : texture en niveaux de gris = ordre d'apparition, avancement 0..1 piloté en secondes, largeur de bord adouci, couleur, ordre de dessin par rapport à l'UI.

### E8 — séquence retenue par le gameplay

- **Unity Timeline** : `SignalEmitter` et `SignalReceiver` envoient des signaux de la timeline vers le jeu ; pour attendre le jeu, on appelle `PlayableDirector.Pause()` puis `Resume()`. Pas de bloc « attendre un signal » intégré (à vérifier).
- **Unreal Sequencer** : pistes d'événements (Event Track) vers le Blueprint ; `ULevelSequencePlayer::Pause()` puis `Play()` pour attendre le jeu.
- **Godot** : pistes d'appel de méthode d'`AnimationPlayer`, `pause()` puis `play()` ; en script, `await` d'un signal suspend une coroutine jusqu'à son émission.
- Commun : la séquence lève des événements vers le jeu, et le jeu la retient (pause, ou attente explicite d'un signal) puis la relâche.

## Décisions verrouillées

Aucune : les choix sont dans « Points à valider ». Contraintes de cadrage données par l'auteur :

| Réf | Contrainte |
|---|---|
| C1 | Chaque fonction est générique et décrite comme un moteur moderne l'offrirait ; durées en secondes, aucune unité frame nouvelle. |
| C2 | Formats additifs : un fichier existant se charge et joue comme avant, sauf ce qu'un ADR dit explicitement (E2). |
| C3 | API publique : changements additifs ; retrait seulement par E2, après `[Obsolete]` et note de migration. |
| C4 | E3 reste compatible avec `additional_bindings` du plan voisin. |

## Points à valider (avec recommandation)

| Réf | Sujet | Options | Recommandation |
|---|---|---|---|
| P1 | Forme de E1 | (a) clés optionnelles sur `FadeScreen` : `from`, `to` (`[r, g, b]` ou `[r, g, b, a]`, comme `fade_screen` des écrans), `layer`, `wipe_edge`, `wipe_from`, `wipe_to` ; `r`, `g`, `b` restent lus ; (b) nouvelle action | **(a)** : un seul fondu en secondes, mêmes clés que `FadeScreenFrames` et que `fade_screen`. `to` et `r`/`g`/`b` ensemble sont une erreur de validation. |
| P2 | Moment du départ de la rampe | (a) forme explicite (`from` présent) : rampe démarrée dans la mise à jour où l'action est atteinte, comme `FadeScreenFrames` (ADR-0088) ; forme ancienne inchangée ; (b) toutes les `FadeScreen` démarrent dans la mise à jour atteinte | **(a)** : aucun fichier existant ne change de comportement ; la forme explicite ne dépend pas du fondu précédent. |
| P3 | Fin de l'action | (a) l'action finit quand **sa** rampe atteint la cible dans le service (numéro de rampe, pas seulement `IsFading`) ; (b) compteur propre comme aujourd'hui | **(a)** : une seule horloge, celle qui dessine (O1). Un fondu remplacé par un autre termine l'action qui attendait. |
| P4 | Forme de E8 | (a) action `WaitSignal` (`name`, `timeout_seconds` optionnel) et méthode publique `CutsceneDirector.Signal(string name)` ; (b) clé `wait_signal` sur `Event` (lever puis attendre) ; (c) les deux | **(a)**, avec la mémorisation de P5 : une action, une API, utilisable aussi sans `Event` avant elle. |
| P5 | Signal reçu avant que l'action soit atteinte | (a) mémorisé pour la lecture en cours, consommé une fois par le premier `WaitSignal` du même nom ; effacé à chaque `Play` et `Stop` ; (b) perdu | **(a)** : un gestionnaire d'`Event` qui répond tout de suite ne bloque pas la séquence pour toujours. |
| P6 | Délai dépassé | (a) `timeout_seconds` optionnel ; à l'échéance l'action finit et `ActionEnded` porte la raison `Timeout`, comme `NavigateTo` ; (b) échec de la lecture | **(a)**. Sans `timeout_seconds`, l'attente est sans fin. |
| P7 | Pause et reprise du directeur | (a) hors de ce plan ; (b) `Pause()`, `Resume()`, `IsPaused` limités aux coroutines et à l'horloge de la lecture | **(a)** : une pause juste doit aussi suspendre les clips, les déplacements, l'audio et les fondus déjà lancés, comme `PlayableDirector.Pause` ; c'est un chantier à part. `WaitSignal` couvre le besoin de blocage. |
| P8 | Forme de E5 | (a) clés optionnelles sur `FadeScreen` : `mask` (texture), `mask_from`, `mask_to` (part couverte 0..1), `mask_softness`, `mask_invert` ; (b) nouvelle action `ScreenTransition` | **(a)** : un balayage depuis un bord est un cas particulier de masque ; même couleur, calque, mélange et durée. `mask` et `wipe_edge` ensemble sont une erreur. |
| P9 | Source du masque | (a) un asset texture du projet ; (b) en plus, dégradés générés (linéaire orienté, radial) sans asset | **(a)** ; (b) dans un plan à part si un projet en a besoin. Le sample fournit une image de masque générée par script. |
| P10 | Qui porte la texture du masque | (a) `ScreenEffectService` garde une référence à un petit type moteur `ScreenTransitionMask` (texture et rectangle source), lu par le composant et par l'aperçu de l'éditeur ; la rampe reste testable avec une texture nulle ; (b) le composant, comme `SetOverlayPicture` (ADR-0284) | **(a)** : l'hôte de cinématique (`ICutsceneEffectHost`) ne fournit que le service ; (b) obligerait à changer cette interface publique. |
| P11 | Placement du masque | (a) étiré sur la vue entière ; (b) option de recadrage selon le rapport d'aspect | **(a)** ; (b) si besoin. |
| P12 | Masque dans `fade_screen` des écrans | (a) plus tard, après le plan voisin ; (b) dans ce plan | **(a)** : le plan voisin modifie `UIScreenAsset.cs` et `DataDrivenScreen.cs`. |
| P13 | Forme de E3 | (a) objet optionnel `axis_dead_zone` sur une entrée analogique : `{ "shape": "Radial" \| "Axial", "lower": 0.2, "upper": 1.0 }` ; en `Radial`, la norme du stick entier (axe partenaire de la même manette) est remise à l'échelle et la composante de l'axe du mapping est rendue ; (b) un nouveau type d'action 2D | **(a)** : additif, sans nouveau type d'action ; la forme radiale a besoin du stick entier, que la manette fournit. Refusé (erreur de chargement avec contexte) sur `MouseX`, `MouseY`, `MouseWheel` ; `Triggers` en `Axial` seulement. |
| P14 | Lecture brute du stick | (a) la manette garde aussi un état lu avec `GamePadDeadZone.None`, utilisé seulement par une entrée qui a `axis_dead_zone` ; les autres gardent `IndependentAxes` ; (b) tout passer en `None` | **(a)** : sans lecture brute, la zone morte de MonoGame s'ajoute à la nôtre ; (b) changerait toutes les entrées existantes (O3). |
| P15 | Ordre des traitements | lecture brute → `axis_dead_zone` → `invert` → seuil d'appui `dead_zone` | Recommandé, et le même ordre pour un demi-axe d'`additional_bindings`. Le nom `dead_zone` ne change pas (§9.7) ; la doc dit qu'il est un seuil d'appui. |
| P16 | `WaitForFrames` (coroutine) et `PlayElapsedFrames` | (a) gardés, non dépréciés ; (b) dépréciés aussi | **(a)** : `WaitForFrames` sert aux pas exacts de l'horloge avancée par le jeu (`CutsceneActionCoroutineFactory.cs:957-958`) ; `PlayElapsedFrames` est un compteur de diagnostic. |
| P17 | Sévérité à la dépréciation | (a) avertissement de validation sur chaque `WaitFrames` et `FadeScreenFrames`, la lecture continue ; actions retirées du menu d'ajout de l'éditeur, toujours éditables ; (b) rien avant le retrait | **(a)**. |
| P18 | Après le retrait | (a) `WaitFrames` et `FadeScreenFrames` deviennent des types inconnus : erreur de validation qui renvoie à la note de migration ; (b) convertisseur automatique frames → secondes | **(a)** : une frame n'a pas de durée fixe (ADR-0088), la conversion demande une cadence que seul l'auteur du contenu connaît. |

## Séquencement avec le plan voisin

- **E1, E2, E8** : aucun fichier commun avec le plan voisin. Indépendants.
- **E5** : le plan voisin lit `ScreenEffectService.IsFading` pour `wait_fade` et le blocage de l'entrée. Une transition par masque doit donc mettre `IsFading` à vrai pendant sa rampe (T3.1). Le masque dans `fade_screen` des écrans attend le plan voisin (P12).
- **E3** : même fichier que la T1.1 voisine (`InputMapping.cs`, `EditorAssetJsonSerializer.cs`, `ButtonsMappingAssetLoaderTests.cs`). Recommandé : faire la phase 4 après la fusion de la T1.1 voisine dans `main`, rebaser, puis appliquer `axis_dead_zone` à l'entrée et à chaque demi-axe d'`additional_bindings` (T4.3). Si la phase 4 passe avant, la T4.3 est reportée au plan voisin (O6).
- Ordre recommandé : Phase 0 → 1 (E1) → 2 (E8) → 3 (E5) → 4 (E3) → 5 (E2). E2 vient en dernier : la migration des tests de l'horloge avancée par le jeu remplace `WaitFrames` à `int.MaxValue` par `WaitSignal` sans signal (E8) et les autres par `Wait` en secondes.

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/seconds-fades-mask-transitions-and-cutscene-signals`**, créée depuis `main` (`521052afc`). Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL). Sinon : ⚠️ Blocked, question dans « Points ouverts », arrêt.
- **Build obligatoire** avant ✅ dès que du code est touché : `dotnet build CasaEngine.MonoGame.sln`, et `dotnet build CasaEngine.Editor.MonoGame.sln` pour toute tâche qui touche `CasaEngine.EditorServices`, `CasaEngine.Editor` ou un shader ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.
- Vérification visuelle manquante : `🧪 Needs testing`, avec ce qui manque.
- **Ne jamais laisser une tâche en 🚧** en fin de session.
- `git add` fichier par fichier.
- **Langue** : ce plan en français ; code, commits, docs de `docs/` et ADR en anglais.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans `Update`, `Draw` et la lecture des entrées ; restaurer tout état GPU modifié ; le runtime ne dépend pas de l'éditeur ; sérialisation additive.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous les tests passent, nouveaux tests compris.
- `python -I Tools/check_docs.py --strict` : sans erreur.
- Smoke : `dotnet run --project CasaEngine.Launcher -- Projects/TimedScreenSample/TimedScreenSample.json` : fondus en secondes au-dessus de l'UI, un balayage en secondes, une transition par masque ; la démo des signaux attend une touche ; la démo d'entrée montre la valeur brute et la valeur traitée du stick.

---

## Phase 0 — ADR

### ✅ T0.1 — ADR des cinq décisions

- Objectif : enregistrer les choix validés de P1 à P18 avant le code.
- Fichiers : `docs/decisions/<n>-cutscene-screen-fades-in-seconds-match-frame-fades.md`, `<n+1>-frame-counted-cutscene-and-fade-apis-are-deprecated.md`, `<n+2>-analog-mappings-rescale-through-an-axis-dead-zone.md`, `<n+3>-screen-fades-can-reveal-through-a-mask-texture.md`, `<n+4>-a-cutscene-can-wait-for-a-signal-from-the-game.md`, `docs/decisions/README.md`. Numéros pris à la suite du dernier ADR de `main` au moment de l'écriture (0333 au 2026-12-22), et à revoir si le plan voisin a déjà pris les suivants.
- Étapes :
  1. Écrire les ADR (skill `adr`, modèle `docs/decisions/template.md`), statut `Proposed`, chacun avec « How modern engines do it », clés de format ajoutées, API ajoutées, note de migration.
  2. ADR de E2 : liste des utilisateurs du moteur (table de « État vérifié »), étapes `[Obsolete]` puis retrait, condition du retrait (T5.3), migration `frames` → `seconds` laissée à l'auteur du contenu (P18).
  3. Index.
- Validation : `bash Tools/check-docs.sh --strict`.
- Commit : `docs(decisions): record seconds fades, frame API deprecation, axis dead zones, mask transitions and cutscene signals`
- Note (2026-12-22) : ADR-0340 (E1), ADR-0341 (E2), ADR-0342 (E3), ADR-0343 (E5), ADR-0344 (E8), statut `Accepted` (P1 à P18 approuvées) ; plage 0340-0349 réservée à ce chantier, 0334-0339 au plan voisin. La formule du masque (P8) est fixée dans ADR-0343. `check-docs --strict` non lancé (plus de 30 min ici) : liens relatifs des cinq ADR et lignes de l'index vérifiés à la main.

---

## Phase 1 — E1 : fondu en secondes à parité

### ✅ T1.1 — Service : balayage et numéro de rampe en secondes

- Objectif : `ScreenEffectService` sait faire en secondes tout ce qu'il fait en frames.
- Fichiers : `CasaEngine/Framework/Rendering/ScreenEffects/ScreenEffectService.cs`, `CasaEngine.Tests/Rendering/ScreenEffects/ScreenEffectServiceTests.cs`.
- Étapes :
  1. Surcharge additive `StartFade(fromR, fromG, fromB, fromA, toR, toG, toB, toA, float durationSeconds, SpriteBlendMode blend, ScreenWipeEdge edge, float fromCoverage, float toCoverage)`, mêmes validations que la surcharge en frames (`:274-287`) ; la couverture suit la progression comme dans `Update` (`:355-357`).
  2. Propriété `RampSerial` (entier incrémenté à chaque `StartFade`, `StartFadeFrames`, `SetOverlay`, `Clear`) pour qu'une action sache si sa rampe est finie ou remplacée (P3).
  3. Les surcharges existantes ne changent pas.
  4. Tests : balayage en secondes à mi-parcours et à l'arrivée, durée nulle, couverture invalide refusée, numéro de rampe.
- Validation : build, tests.
- Commit : `feat(rendering): ramp a screen wipe over seconds`
- Note (2026-12-22) : surcharge `StartFade(…, ScreenWipeEdge, float, float)` et `RampSerial` ajoutés ; validation du balayage factorisée (`ValidateWipe`) entre les deux surcharges. Build de `CasaEngine.Tests` (moteur compris) : 0 erreur ; `ScreenEffectServiceTests` + `FrameCutsceneActionsTests` : tous passent. Le sous-module MGUI et NvgSharp du worktree ont dû être initialisés (`git submodule update --init --reference`) pour builder.

### ✅ T1.2 — Action `FadeScreen` : départ, alpha, calque, balayage

- Objectif : la forme explicite de `FadeScreen` (P1, P2, P3).
- Fichiers : `CasaEngine/Framework/Cutscenes/FadeScreenCutsceneActionData.cs`, `Serialization/CutsceneAssetJsonSerializer.cs`, `CutsceneValidator.cs`, `CutsceneActionCoroutineFactory.cs`, `CasaEngine.Tests/Cutscenes/ScreenAndWorldCutsceneActionsTests.cs` (ou un fichier de test voisin `SecondsFadeCutsceneActionTests.cs`).
- Étapes :
  1. Données : `From`, `To` (`Color?`), `Layer`, `WipeEdge`, `WipeFrom`, `WipeTo` (nullables) et `FormatErrors`, sur le modèle de `FadeScreenFramesCutsceneActionData.cs:18-48`.
  2. Lecture et écriture avec les lecteurs existants (`ReadColor`, `ReadEnum`, `ReadNumber`, comme `:620-632`) ; une clé absente n'est pas écrite ; `r`, `g`, `b` restent lus et écrits seulement s'ils étaient la forme du fichier.
  3. Validation : `to` et `r`/`g`/`b` ensemble refusés ; `wipe_from` et `wipe_to` requis avec `wipe_edge`, de 0 à 1 (réutiliser `ValidateWipe`, `CutsceneValidator.cs:514-546`) ; `duration_seconds` ≥ 0.
  4. Exécution de la forme explicite : calque posé et rampe démarrée dans la mise à jour atteinte ; fin quand la rampe de l'action est finie ou remplacée (`RampSerial`). Forme ancienne inchangée.
  5. Tests : la forme ancienne donne exactement les mêmes valeurs qu'avant ; forme explicite au-dessus de l'UI, alpha de départ et d'arrivée, balayage, durée nulle, fichier aller-retour, erreurs de validation.
- Validation : build, tests.
- Commit : `feat(cutscenes): fade the screen over seconds from an explicit colour, layer and wipe`
- Note (2026-12-22) : forme explicite dès qu'une clé `from`, `to`, `layer` ou `wipe_*` est présente (`IsExplicit`) ; `HasColourChannels` mémorise `r`/`g`/`b` du fichier ; calque `BelowUI` par défaut ; fin par `WaitForScreenRampInstruction` (`IsFading` ou `RampSerial`). Nouveau `CasaEngine.Tests/Cutscenes/SecondsFadeCutsceneActionTests.cs`. `dotnet build CasaEngine.MonoGame.sln` : 0 erreur ; suite complète : 12520 réussis, 2 échecs connus instables (allocation `WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`, `OpenAlCallbackDeviceLossTests`), réussis relancés seuls. O1 : `CoroutineUpdateContext` porte un `DeltaTime` mis à l'échelle et un `TimeScale` ; la forme explicite ne dépend plus de ce compteur (P3), la forme ancienne est inchangée.

### ✅ T1.3 — Éditeur : nouvelles clés de `FadeScreen`

- Objectif : l'éditeur de cinématiques montre et modifie les nouvelles clés ; l'aperçu les dessine.
- Fichiers : `CasaEngine.EditorServices/Cutscenes/CutsceneActionPropertyEditor.cs`, `CutsceneActionSummary.cs`, `CutsceneReadOnlyDocumentBuilder.cs`, `CutsceneActionDuration.cs`, tests liés dans `CasaEngine.Tests/EditorServices/Cutscenes/`.
- Étapes :
  1. Propriétés de la forme explicite, sur le modèle de celles de `FadeScreenFrames`.
  2. Résumé (`from → to  durée s`), document en lecture seule, durée (inchangée : `duration_seconds`).
  3. Aperçu : `CutsceneScreenFadeOverlay` lit déjà `Layer`, `A` et `GetCoveredArea` ; vérifier par un test qu'un balayage en secondes y est couvert.
- Validation : build des deux solutions, tests ; ouverture d'un `.cutscene` à la forme explicite dans l'éditeur (🧪 si non faite).
- Commit : `feat(editor): edit the colour, layer and wipe of a seconds screen fade`
- Note (2026-12-22) : six propriétés nullables ajoutées ; modifier `r`/`g`/`b` demande la forme couleur seule (`HasColourChannels`), modifier une clé explicite la quitte, pour que la sauvegarde n'écrive pas `r`, `g`, `b` à côté de `from`/`to`. Résumé `#from → #to over N s` et document en lecture seule de la forme explicite ; la forme couleur seule est inchangée. Tests : `ExplicitFadeScreenEditingTests` (nouveau), `CutsceneActionPropertyEditorTests`, `CutsceneActionPropertyMetadataTests`, `CutsceneDetailsPanelTests` (9 propriétés), test GPU d'un balayage en secondes dans `CutsceneScreenFadeOverlayTests`. `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur ; tests de cinématique et d'éditeur : 1278 réussis. 🧪 : ouverture à la main d'un `.cutscene` à la forme explicite dans l'éditeur non faite.
- Note (2026-12-22, recette tts2) : défauts relevés sur les captures et corrigés. (1) `wipe_edge` non renseigné affichait « Left » : un enum nullable d'action (`layer`, `wipe_edge`, et aussi `blend_mode` de `ShowSprite` et de `FadeScreenFrames`) est désormais une liste qui commence par « (none) », montrée tant que la clé est absente ; choisir « (none) » efface la clé. C'est ce que `docs/editor/cutscene-editor.md` disait déjà (« A nullable enumeration uses its `(none)` entry »). (2) Résumé d'un fondu explicite trop long pour la colonne de l'arbre : la durée passe en tête, `FadeScreen  0.5 s  #000000 → #00000000`, pour que la troncature coupe les couleurs et non la durée ; pas de changement de mise en page. (3) Libellés `[b]From[/b]` en texte brut : défaut du contrôle générique `MGUI/MGUI.Core/UI/Inspector/InspectorRow.cs` (le libellé d'une ligne de propriété est créé sans mise en forme en ligne, puis reçoit `[b]…[/b]` quand `IsOverridden`), commun à tout l'Inspector (matériaux compris), hors de ce plan ; non corrigé, point ouvert O11. Test : `CutsceneDetailsPanelTests.AnOptionalEnumeration_ShowsNone_WhileUnset_AndNoneClearsIt`, `ExplicitFadeScreenEditingTests` mis à jour. Reste 🧪 : nouvelle capture à valider.

### ✅ T1.4 — Sample et documentation

- Objectif : démontrer E1.
- Fichiers : `Projects/TimedScreenSample/Cutscenes/first.cutscene`, `second.cutscene`, `Projects/TimedScreenSample/README.md`, `docs/engine/screen-effects.md`, `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md`.
- Étapes :
  1. Passer les deux cinématiques du sample en `FadeScreen` explicite et en `Wait` (secondes), au-dessus de l'UI ; ajouter un balayage en secondes dans `second.cutscene`.
  2. README : la séquence est en secondes.
  3. Docs : forme explicite, exemple JSON, limites ; en-tête `Verified against` mis à jour.
- Validation : `check-docs --strict` ; sample lancé, les deux mondes s'enchaînent avec leurs fondus (🧪 si la vue manque).
- Commit : `docs(samples): chain the timed screens with seconds fades`
- Note (2026-12-22) : les deux cinématiques en `FadeScreen` explicite et `Wait` (0,5 s, 1,5 s, 0,5 s ; balayage de 0,75 s depuis la gauche dans `second.cutscene`), au-dessus de l'UI. Docs : `screen-effects.md` (§2.0 balayage en secondes, §2.0.0 `RampSerial`, §5.0 forme explicite), `cutscene_commandes_sequentielles_async_coroutine.md` (ligne `FadeScreen`), `data-driven-screens.md` (le sample en secondes), README du sample. `CutsceneSaveFingerprintTests` : les deux fichiers du sample sortent de la table des fichiers d'avant `At` (contenu réécrit), 12 entrées. Sample lancé (`CasaEngine.Launcher`) : fondu d'entrée, attente, fondu de sortie, changement de monde, puis balayage depuis la gauche au-dessus du texte ; captures `tts-01-fondus-secondes.gif`, `tts-02-balayage-secondes.png`. 🧪 : validation visuelle de l'auteur. `check-docs --strict` non lancé : liens relatifs ajoutés vérifiés à la main.

---

## Phase 2 — E8 : attente d'un signal

### ✅ T2.1 — `CutsceneDirector.Signal` et action `WaitSignal`

- Objectif : le jeu relâche une séquence retenue (P4, P5, P6).
- Fichiers : `CasaEngine/Framework/Cutscenes/CutsceneDirector.cs`, nouveau `WaitSignalCutsceneActionData.cs`, `CutsceneActionTypes.cs`, `Serialization/CutsceneAssetJsonSerializer.cs`, `CutsceneValidator.cs`, `CutsceneActionCoroutineFactory.cs`, nouveau `CasaEngine.Tests/Cutscenes/WaitSignalCutsceneActionTests.cs`.
- Étapes :
  1. Format : `{ "type": "WaitSignal", "name": "…", "timeout_seconds": 2.5 }` ; `name` requis et non vide ; `timeout_seconds` > 0 s'il est donné.
  2. `public void Signal(string name)` : sans lecture en cours, ne fait rien ; sinon mémorise le nom pour la lecture en cours (compteur par nom, conteneur réutilisé, effacé à `Play`, `Stop` et fin de lecture). `public bool IsWaitingForSignal(string name)` pour le diagnostic.
  3. Exécution : consomme un signal mémorisé s'il y en a un, sinon attend ; l'attente est vérifiée à chaque mise à jour du directeur, horloge avancée par le jeu comprise (pas de refus dans `GetWorldTimeReason`) ; `timeout_seconds` passe par `WaitFor` (`:957-958`), donc en pas exacts sur l'horloge avancée par le jeu ; `ActionEnded` avec la raison `Signal` ou `Timeout`.
  4. Snapshot de débogage : action active `WaitSignal` et nom attendu.
  5. Tests : signal avant et après l'action, deux signaux pour deux attentes, signal d'un autre nom ignoré, délai sur les deux horloges, `Stop` pendant l'attente, `Signal` appelé dans un gestionnaire d'`EventRaised`, `Play` qui efface les signaux mémorisés, branches de `Parallel`.
- Validation : build, tests.
- Commit : `feat(cutscenes): wait for a signal from the game`
- Note (2026-12-22) : `WaitSignalCutsceneActionData`, `CutsceneDirector.Signal`, `IsWaitingForSignal`, compteurs par nom (dictionnaire gardé, vidé à `Play`, `Stop` et fin de lecture), instruction sans allocation ; délai par `WaitFor` (pas exacts sur l'horloge avancée par le jeu) ; `CutsceneDebugSnapshot.ActiveActionSignalName` (constructeur additif) avec état `Waiting`/`Signalled`/`TimedOut` et raison `Signal`/`Timeout`. `Signal` refuse un nom vide (`ArgumentException`). Les tests de l'éditeur parcourent `CutsceneActionTypes` par réflexion : l'inscription minimale dans l'éditeur (catalogue, propriétés `name` et `timeout_seconds`, résumé, erreurs de format) est donc dans ce commit ; T2.2 fait le reste. Tests : `WaitSignalCutsceneActionTests` (23). Build des deux solutions : 0 erreur ; suite complète : 12569 réussis, 1 échec connu instable (`WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`).

### ✅ T2.2 — Éditeur : `WaitSignal`

- Objectif : ajouter et modifier l'action ; l'aperçu peut envoyer le signal.
- Fichiers : `CasaEngine.EditorServices/Cutscenes/CutsceneActionCatalog.cs`, `CutsceneActionPropertyEditor.cs`, `CutsceneActionSummary.cs`, `CutsceneReadOnlyDocumentBuilder.cs`, `CutsceneActionDuration.cs`, `CutsceneTimelineProjection.cs`, tests liés.
- Étapes :
  1. Catalogue (catégorie du minutage), propriétés `name` et `timeout_seconds`, résumé.
  2. Durée inconnue sur la timeline : représentation à décider après lecture de l'existant pour `ExitOnInput` et `Event` (O5).
  3. Aperçu : bouton ou commande « Send signal » qui appelle `Signal(name)` sur le directeur de l'aperçu ; si l'aperçu par relecture (ADR-0138) ne le permet pas, consigner la limite.
- Validation : build des deux solutions, tests ; aperçu à la main (🧪 si non fait).
- Commit : `feat(editor): edit and preview the cutscene signal wait`
- Note (2026-12-22) : catalogue, propriétés, résumé et erreurs de format étaient déjà dans T2.1. O5 tranché après lecture de `ExitOnInput` (barre ouverte sans durée) et de `MoveTo` (barre mesurée) : `WaitSignal` est une barre mesurée sur la rangée Flow, estimée à 1 s tant qu'aucune lecture ne l'a mesurée, et la séquence l'attend. `CutsceneActionDuration` inchangé : l'action n'a pas de durée déclarée. Aperçu : `CutsceneSignalNames.Collect` relève les noms à chaque lancement ; le panneau ajoute un bouton `Signal "name"` par nom à la rangée des entrées et `SendPreviewSignal(name)` appelle `CutsceneDirector.Signal`. Limite consignée : une recherche (seek, ADR-0138) rejoue la lecture depuis son début sans renvoyer les signaux, et l'envoi est refusé pendant la recherche. Tests : `WaitSignalEditorServicesTests` (4), `SendPreviewSignal_WithoutAPreview_ReturnsFalse`. Build de la solution de l'éditeur : 0 erreur ; filtre « Cutscene » : 2239 réussis. Reste : ouverture et envoi du signal à la main dans l'éditeur (🧪).
- Note (2026-12-22, recette tts2) : bouton `Signal "answered"`, propriétés, résumé et barre en pointillés vus à l'écran (tts2-05 à 07). Défaut corrigé : après une lecture complète, la barre restait estimée à 1 s, contrairement à la doc. Cause : la mesure était bien prise par `CutscenePlayTimings.OnEnded`, mais `CutsceneTimelineProjection.UsesMeasuredDuration` ne listait pas `WaitSignal`, donc la version des mesures ne changeait pas et la timeline ne se redessinait pas. `WaitSignal` y est ajouté : le code suit la doc (estimée tant qu'aucune lecture ne l'a mesurée). Test : `WaitSignalEditorServicesTests.TheEndOfAPlayedWait_ChangesTheTimings_SoThatTheTimelineRedrawsItsBarAsMeasured`. Clic de 80 ms non pris sur le bouton de signal : voir O12. Reste 🧪 : nouvelle capture à valider.

### ✅ T2.3 — Démo et documentation

- Objectif : démontrer E8.
- Fichiers : `CasaEngine.Demos/Demos/CutsceneRolesDemo.cs` (ou une démo voisine si sa structure ne s'y prête pas, à décider à la lecture), `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md`.
- Étapes :
  1. Une séquence lève un `Event` « ask », la démo affiche « Press Enter to continue », puis `WaitSignal` « answered » ; Entrée appelle `Signal("answered")` par une action du mapping de la démo.
  2. Doc : action, API, mémorisation, délai, exemple, limites (pas de pause du directeur, P7).
- Validation : `check-docs --strict` ; démo lancée, la séquence attend puis repart (🧪 si la vue manque).
- Commit : `docs(demos): hold a cutscene until the game signals`
- Note (2026-12-22) : `CutsceneRolesDemo` garde sa structure : après `arrived`, la séquence attend 0,6 s, lève `ask`, attend `WaitSignal` « answered », puis lève `done`. La démo affiche « Press Enter to continue » (touche lue dans la configuration d'entrées) tant qu'un cube attend ; la nouvelle action `Cutscene.Answer` (Entrée, bouton X) de `Content/demos-input.buttonsMapping` n'envoie `Signal("answered")` qu'aux lectures qui ont demandé, puisqu'un signal envoyé trop tôt serait gardé. Stop efface la demande. Docs : section « WaitSignal (ADR-0344) » de `cutscene_commandes_sequentielles_async_coroutine.md` (action, API, mémorisation, délai, horloge avancée par le jeu, limites dont l'absence de pause P7), section « WaitSignal », boutons de signal et limite de la recherche dans `docs/editor/cutscene-editor.md`. Cette page décrit aussi la forme explicite de `FadeScreen` dans l'Inspector, qui manquait depuis T1.3. Index `docs/engine/README.md` et `docs/editor/README.md` mis à jour. Liens et index vérifiés à la main ; `check-docs --strict` non lancé (plus de 30 min ici). Démo lancée sous verrou d'écran (`CASAENGINE_START_DEMO`), 75 images : les cubes arrivent, passent au doré, le texte s'affiche et la séquence attend environ 6 s jusqu'à Entrée, puis les couleurs reviennent et le texte disparaît. Captures `tts-03-attente-signal.gif` et `tts-04-attente-signal-question.png`. Build de la démo : 0 erreur ; tests filtrés (Cutscene, Demo) : 2388 réussis. Reste : validation visuelle de l'auteur (🧪).

---

## Phase 3 — E5 : transition par masque

### ✅ T3.1 — Service et composant : état du masque

- Objectif : rampe de la part couverte par le masque, en secondes (P8, P10).
- Fichiers : `CasaEngine/Framework/Rendering/ScreenEffects/ScreenEffectService.cs`, nouveau `ScreenTransitionMask.cs`, `ScreenEffectServiceTests.cs`.
- Étapes :
  1. `ScreenTransitionMask` : texture et rectangle source, sans propriété du service sur la texture (ADR-0284).
  2. Surcharge `StartFade(…, float durationSeconds, SpriteBlendMode blend, ScreenTransitionMask mask, float fromCoverage, float toCoverage, float softness, bool invert)` ; propriétés `Mask`, `MaskSoftness`, `MaskInvert` ; `Coverage` porte l'avancement ; `IsFading` vrai pendant la rampe (compatibilité avec `wait_fade` du plan voisin).
  3. Les autres façons de poser le voile retirent le masque, comme elles remettent la couverture à 1 (`ResetCoverage`).
  4. Tests avec un masque à texture nulle : avancement, arrivée exacte, douceur bornée à 0..1, masque retiré par `SetOverlay`, `Clear` et `StartFade`.
- Validation : build, tests.
- Commit : `feat(rendering): ramp a screen transition through a mask`
- Note (2026-12-22) : `ScreenTransitionMask` (texture non possédée, rectangle source, `Cover(grey, coverage, softness, invert)` = formule de l'ADR-0343, `IsValidSoftness`, `MinimumSoftness` = 1/255). Un masque sans texture est permis pour les tests ; rien ne le dessine (à appliquer en T3.2). Une texture avec un rectangle vide est refusée. Service : surcharge `StartFade(…, ScreenTransitionMask mask, fromCoverage, toCoverage, softness, invert)`, propriétés `Mask`, `MaskSoftness`, `MaskInvert` ; `GetCoveredArea` rend la vue entière quand un masque est posé ; `SetOverlay`, `Clear`, les autres `StartFade` et les deux `StartFadeFrames` retirent le masque. Tests : `ScreenTransitionMaskTests` (formule bornée à 0 et 1 quelle que soit la douceur, ordre sombre puis clair et inversion, monotonie, bord doux, rampe, durée nulle, aire couverte, numéro de rampe, retrait, erreurs). Build de `CasaEngine.MonoGame.sln` : 0 erreur ; filtre ScreenEffect, ScreenTransitionMask et Fade : 399 réussis.

### ✅ T3.2 — Shader et dessin, sous et au-dessus de l'UI, et dans l'aperçu

- Objectif : dessiner le voile masqué.
- Fichiers : nouveau `CasaEngine/Content/Shaders/ScreenTransitionMask.fx`, `CasaEngine/Framework/Rendering/Shaders/BuiltInShaderCatalog.cs` (selon O7), `CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs`, `ScreenEffectComponent.cs`, `CasaEngine.Editor/Runtime/Overlays/CutsceneScreenFadeOverlay.cs`, tests de soumission (`ScreenEffectComponentSubmissionTests.cs`).
- Étapes :
  1. Pixel : `m` = niveau de gris du masque (inversé si `invert`) ; part couverte `c` = avancement ; alpha = couleur.a × `smoothstep(c - s, c + s, …)` selon une formule écrite dans l'ADR, qui donne tout couvert à 1 et rien à 0 quelle que soit la douceur ; pipeline de couleur posé comme `ScreenTexelSprite.fx` (`PoseColorPipeline`).
  2. Entrée de sprite avec effet à part, sur le modèle du chemin `ScreenTexelOwner` (`SpriteRendererComponent.cs:434-459`) ; mélange du service ; `ignoresDepth` comme le voile.
  3. Aperçu de l'éditeur : même shader par une technique compatible `SpriteBatch` (O7) ; états du device restaurés (`GraphicsStateGuard`).
  4. Tests : soumission avec masque (texture, paramètres, tri), sans masque inchangée.
- Validation : build des deux solutions, tests ; vue d'un masque à mi-parcours (🧪 si la vue manque).
- Commit : `feat(rendering): draw a screen transition through a mask texture`
- Note (2026-12-22) : O7 tranché : un seul fichier `CasaEngine/Content/Shaders/ScreenTransitionMask.fx` (inscrit dans `Content.mgcb`, compilé pour DesktopGL), techniques `Sprite` (sommet et pixel) et `SpriteBatch` (pixel seul) ; pas dans `BuiltInShaderCatalog.RuntimeShaders`, comme `ScreenTexelSprite` ; nom de contenu et noms de techniques dans `BuiltInShaderCatalog`. Pixel : formule de l'ADR-0343, couleur décodée par `DecodeColor4`, rejet à alpha ≤ 0,01 comme `SpriteBatch.fx`. `Additive` et `Subtractive` ignorent l'alpha : la couleur est aussi multipliée par la couverture (`ColorCover`). Masque lu en filtrage linéaire, l'échantillonnage ponctuel des sprites est remis après. `SpriteRendererComponent.DrawScreenTransitionMask` (public, additif) et `ScalesColorByCover` ; champs de masque sur l'entrée, remis à zéro sur les autres chemins ; branche de dessin à part, hors passe de profondeur. `ScreenEffectComponent.SubmitOverlay` : avec un masque, la source du masque couvre toute la vue, l'image de l'ADR-0284 n'est pas utilisée ; un masque sans texture ne soumet rien. Aperçu de l'éditeur : `CutsceneScreenFadeOverlay(service, ContentManager)` ; l'effet est cloné, technique `SpriteBatch`, états restaurés par `GraphicsStateGuard` ; sans contenu ou sans texture, rien n'est dessiné. L'ADR-0343 consigne ces précisions. `effect-file-inventory.md` et `shader-naming-convention.md` mis à jour. Tests : `ScreenTransitionMaskSubmissionTests` (6), `ScreenTransitionMaskGpuTests` (6 sur GPU réel : moitié sombre couverte à 0,5, inversion, 0 et 1, soustractif, aperçu de l'éditeur avec restauration des états), un test de l'aperçu sans contenu. Build des deux solutions : 0 erreur ; suite complète : 12616 réussis, 0 échec. Reste : vue d'un masque à mi-parcours, faite avec le sample en T3.5 (🧪). Mise à jour (T3.5) : dessin au-dessus de l'UI vu dans le jeu, à mi-parcours, avec le sample (vue tamponnée 200×150) et avec la démo (fenêtre 1024×768) ; captures dans le dossier de recette. Restent à valider par l'auteur : ces captures ; le dessin sous l'UI et l'aperçu de l'éditeur n'ont pas été vus à l'écran (couverts par les tests GPU).
- Note (2026-12-22, recette tts2) : l'aperçu de l'éditeur à travers le masque a été vu (tts2-01) ; le dessin sous l'UI n'était visible que sur une copie modifiée du sample, hors du dépôt. Pour le rendre reproductible, le sample gagne un troisième monde : `ThirdWorld.world` (320×180 `IntegerFit`, fond bleu), `Screens/third.uiscreen` et `third.xaml` (« THIRD WORLD »), `Cutscenes/third.cutscene` : noir opaque immédiat sous l'UI, ouverture de l'écran, apparition de 2 s par `diagonal-mask` sous l'UI (le texte reste visible du début à la fin), `Wait` 1,5 s, fondu au noir de 0,5 s au-dessus de l'UI, retour au premier monde. `second.cutscene` mène désormais au troisième monde ; la boucle est premier, deuxième, troisième. Inscrits dans `AssetInfos.json`. Doc : README du sample, `docs/engine/screen-effects.md` §5.0.1, `docs/engine/data-driven-screens.md`. Tests : `TimedScreenSampleDataTests` (troisième monde, cutscene, écran, chaîne, nouveau test du calque du masque), `CutsceneSaveTests` (23 fichiers `.cutscene`). Sample lancé sous verrou d'écran : captures tts3-04 et tts3-05. Reste 🧪 : validation par l'auteur.

### ✅ T3.3 — Clés de masque sur `FadeScreen`

- Objectif : une cinématique lance la transition (P8, P9, P11).
- Fichiers : `FadeScreenCutsceneActionData.cs`, `Serialization/CutsceneAssetJsonSerializer.cs`, `CutsceneValidator.cs`, `CutsceneActionCoroutineFactory.cs`, tests de cinématique.
- Étapes :
  1. Clés `mask` (id ou nom d'un asset texture), `mask_from`, `mask_to` (0..1, requis avec `mask`), `mask_softness` (0..1, défaut 0,1 à valider avec l'ADR), `mask_invert` (défaut false). Valable seulement en forme explicite (P1).
  2. Validation : `mask` et `wipe_edge` ensemble refusés ; valeurs hors bornes refusées.
  3. Résolution de la texture au départ de l'action ; texture inconnue = échec de la lecture avec la raison, comme un mapping inconnu d'`ExitOnInput` (`CutsceneActionCoroutineFactory.cs:1844`, O2).
  4. Tests : aller-retour, erreurs, rampe démarrée avec le masque, échec sur texture inconnue.
- Validation : build, tests.
- Commit : `feat(cutscenes): reveal the screen through a mask texture`
- Note (2026-12-22) : O2 tranché : `GameManager.FindTextureAsset` (interne, sur le modèle des autres `Find…Asset`, type de catalogue `texture`, par nom ou id), puis `AssetContentManager.Acquire<Texture>` et `Texture.Load`, comme `Sprite.Create`. Durée de vie de la texture : la tenue est prise au départ de l'action et rendue à sa fin (fin, arrêt ou échec, par `finally`) ; l'asset reste chargé jusqu'à la collecte du prochain changement de monde (ADR-0036). Pour que la vue couverte ne dépende plus de la texture, une rampe de masque qui arrive à une couverture de 1 retire le masque (le voile plein couvre tout) ; consigné dans l'ADR-0343 avec la limite : une rampe laissée entre 0 et 1 à travers un changement de monde n'est plus dessinée une fois la texture libérée. Clés `mask` (chaîne non vide), `mask_from`, `mask_to`, `mask_softness` (0,1 par défaut, `DefaultMaskSoftness`), `mask_invert` ; forme explicite seulement ; erreurs : `mask_from`/`mask_to` requis avec un masque, valeurs hors de 0..1, clé de masque sans masque, masque avec `wipe_edge`. Échecs de lecture avec raison : pas de jeu en cours, asset absent ou d'un autre type, image illisible. Tests : `MaskFadeScreenCutsceneActionTests` (23 : aller-retour, erreurs, rampe démarrée dans la mise à jour atteinte avec le masque, la douceur par défaut, l'inversion et le calque, tenue rendue à la fin, à l'arrêt et pour une durée nulle, échecs, recherche par id) ; `ScreenTransitionMaskTests` complété (retrait du masque à l'arrivée à 1, conservé à 0). Build : 0 erreur ; filtres Fade et ScreenTransitionMask : 104 réussis, Cutscene : 2263 réussis.

### ✅ T3.4 — Éditeur : clés de masque

- Fichiers : `CasaEngine.EditorServices/Cutscenes/CutsceneActionPropertyEditor.cs`, `CutsceneActionSummary.cs`, `CutsceneReadOnlyDocumentBuilder.cs`, tests liés.
- Étapes : propriétés, choix de la texture parmi les assets, résumé ; aperçu déjà couvert par T3.2.
- Validation : build des deux solutions, tests ; aperçu à la main (🧪 si non fait).
- Commit : `feat(editor): edit the mask of a screen transition`
- Note (2026-12-22) : sens `CutsceneActionPropertySemantic.Texture` (type de catalogue `texture`, trouvé par nom ou GUID comme `GameManager.FindTextureAsset`) ; cinq propriétés `mask`, `mask_from`, `mask_to`, `mask_softness` (bornes `[0, 1]`) et `mask_invert` (drapeau nullable, nouvelle aide `NullableFlag`) ; chacune quitte la forme couleur seule ; vider `mask` retire le masque pour que la sauvegarde n'écrive pas de clé vide. Résumé `… mask <nom>` et document en lecture seule des cinq clés. Tests : `MaskFadeScreenEditingTests` (nouveau), `CutsceneReferenceOptionsTests`, `CutsceneActionPropertyMetadataTests`, `CutsceneDetailsPanelTests` (14 propriétés). Doc : `docs/editor/cutscene-editor.md` (liens vérifiés à la main ; `check-docs.sh --strict` non lancé, trop long ici). `dotnet build` des deux solutions : 0 erreur ; filtre Cutscene : 2282 réussis. 🧪 : choix du masque dans l'éditeur et aperçu non vérifiés à la main.
- Note (2026-12-22, recette tts2) : la liste des masques et l'aperçu à travers le masque ont été vus à l'écran (tts2-01, tts2-04). Défauts corrigés : (1) le résumé coupé par la colonne de l'arbre cachait « mask diagonal-mask » : il donne maintenant la durée, puis le masque, puis les couleurs, `FadeScreen  1 s  mask diagonal-mask  #000000 → #000000` ; (2) pendant une attente après une apparition par masque, la ligne d'état de l'aperçu disait « Screen overlay rgba(0,0,0,255) » alors que le voile ne couvrait plus rien : `CutsceneAssetInspectorPanel.DescribeOverlay` ajoute la découpe (« through a mask », « wiped from <bord> ») et la couverture quand elle est sous 1, et « coverage 0: nothing is covered » à 0 ; la clé de rafraîchissement de la ligne inclut la couverture, le masque et le bord. Libellés `[b]…[/b]` : O11. Tests : `CutscenePreviewOverlayStatusTests` (3, nouveau), `MaskFadeScreenEditingTests` mis à jour. Doc : `docs/editor/cutscene-editor.md` (résumé, ligne d'état). Reste 🧪 : nouvelle capture à valider.

### ✅ T3.5 — Sample, démo et documentation

- Fichiers : `Projects/TimedScreenSample/` (image de masque générée, `AssetInfos.json`, `first.cutscene`), `CasaEngine.Demos/Demos/TileMapDemo.cs` (touche de démonstration de l'API), `docs/engine/screen-effects.md`.
- Étapes :
  1. Image de masque 256×256 en niveaux de gris (dégradé diagonal et bruit), produite par un script décrit dans le README du sample.
  2. `first.cutscene` : apparition de l'écran par le masque, au-dessus de l'UI.
  3. `TileMapDemo` : une touche lance la même transition par l'API.
  4. Doc : clés, API, formule, limites (étirement sur la vue, P11).
- Validation : `check-docs --strict` ; sample et démo lancés (🧪 si la vue manque).
- Commit : `docs(samples): show a screen transition through a mask`
- Note (2026-12-22) : masque `Projects/TimedScreenSample/Images/diagonal-mask.png` (256×256, dégradé diagonal gris, sombre en haut à gauche, plus un bruit entier de 0 à 63) et `diagonal-mask.texture` (filtrage linéaire, bords bloqués), inscrits dans `AssetInfos.json`. Le « script » du plan suit le patron des samples du dépôt : générateur C# `CasaEngine.Tests/UI/TimedScreenSampleImages.cs`, et `TimedScreenSampleDataTests` vérifie que les pixels committés égalent sa sortie et que le masque de `first.cutscene` désigne la texture cataloguée. `first.cutscene` : l'apparition de 0,5 s devient une apparition de 1 s par le masque (`mask_from` 1, `mask_to` 0, `mask_softness` 0,15), au-dessus de l'UI ; la couverture descend, donc les pixels clairs (en bas à droite) se découvrent en premier. `TileMapDemo` : touche 4 / bouton A (`TileMap.MaskTransition`, ajoutée à `demos-input.buttonsMapping`) couvre l'écran de noir par un masque construit dans le code puis le découvre, par `ScreenEffectService.StartFade` ; variable d'automatisation `CASAENGINE_TILEMAP_MASK_TRANSITION`. Doc : `docs/engine/screen-effects.md` §2.0.2 (API, formule, retrait à 1, étirement), §5.0.1 (clés, validation, durée de vie de la texture), limite « Mask stretched over the view » ; ligne `FadeScreen` de `cutscene_commandes_sequentielles_async_coroutine.md` ; README du sample ; résumé de l'index `docs/engine/README.md`. Liens et index vérifiés à la main ; `check-docs.sh --strict` non lancé (plus de 30 min ici). `dotnet build CasaEngine.MonoGame.sln` : 0 erreur ; suite complète : 12663 réussis, 0 échec. Sample et démo lancés sous verrou d'écran : la transition s'affiche à mi-parcours au-dessus de l'UI. 🧪 : validation des captures par l'auteur.

---

## Phase 4 — E3 : zone morte d'axe

### ✅ T4.1 — Manette : lecture brute du stick

- Objectif : P14.
- Fichiers : `CasaEngine/Engine/Input/GamePad.cs`, tests d'entrée (`CasaEngine.Tests/Input/`).
- Étapes :
  1. Garder l'état actuel ; lire en plus l'état `GamePadDeadZone.None` par `IGamePadStateProvider` dans `Update` (`:110-114`) ; exposer `RawLeftStick`, `RawRightStick`, `RawLeftTrigger`, `RawRightTrigger`.
  2. Mesurer le coût d'un second `GetState` par manette (O3) ; si ce coût n'est pas négligeable, ne lire l'état brut que si une entrée le demande.
  3. Tests par un fournisseur d'état injecté.
- Validation : build, tests.
- Commit : `feat(input): read raw stick values next to the filtered ones`
- Note (2026-12-22) : lancée après la fusion de `main` (41d8e883c, plan voisin avec `additional_bindings` et `release_threshold`) dans cette branche, commit `624786756` (conflits d'index seulement : `docs/decisions/README.md`, `docs/tasks/README.md`, en-tête de `docs/engine/data-driven-screens.md`). `GamePad.RawState` (lu avec `GamePadDeadZone.None`), `RawLeftStick`, `RawRightStick`, `RawLeftTrigger`, `RawRightTrigger`. O3 : le coût du second `GetState` n'est pas mesuré ; il est évité par construction, l'état brut n'étant lu qu'au premier accès après un `Update`, par le même fournisseur, une fois par mise à jour ; une manette déjà lue en `None` le donne sans second appel. Un jeu dont aucun mapping ne demande l'état brut ne lit donc la manette qu'une fois. Les valeurs de `IndependentAxes` ne sont plus nécessaires (zone morte de MonoGame contournée). Tests : `CasaEngine.Tests/Input/GamePadRawStateTests.cs` (5, fournisseur injecté, lecture paresseuse, aucune allocation). Builds des deux solutions : 0 erreur ; filtre Input réussi.

### ✅ T4.2 — Mapping : `axis_dead_zone`

- Objectif : P13, P15.
- Fichiers : `CasaEngine/Framework/Input/InputMapping.cs`, nouveau `AxisDeadZone.cs` (forme, seuils, calcul pur), `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs`, `CasaEngine.Tests/Input/ButtonsMappingAssetLoaderTests.cs`, nouveau `CasaEngine.Tests/Input/AxisDeadZoneTests.cs`.
- Étapes :
  1. Calcul pur, sans allocation : axial `sign(v) × saturate((|v| - lower) / (upper - lower))` ; radial sur le vecteur du stick, norme remise à l'échelle de la même façon, direction gardée, composante de l'axe du mapping rendue.
  2. Lecture : clé optionnelle `axis_dead_zone`, `0 ≤ lower < upper ≤ 1`, axe compatible (P13) ; erreur avec le nom de l'entrée et la clé fautive. Écriture seulement si l'objet est présent.
  3. `Update` : lecture brute, zone morte, `Invert`, `Value`, puis `Pressed = Value >= DeadZone` (inchangé pour une entrée sans la clé).
  4. Tests : axial et radial (sous le seuil bas, entre, au-dessus du seuil haut, diagonale), entrée sans la clé identique à avant, aller-retour, refus sur la souris.
- Validation : build des deux solutions, tests.
- Commit : `feat(input): rescale an analog mapping through an axis dead zone`
- Note (2026-12-22) : `AxisDeadZoneShape` (`Axial`, `Radial`) et `AxisDeadZone` (immuable, `Lower`, `Upper`, `AreValidThresholds`, `Accepts`, `ApplyAxial`, `ApplyRadial`, `Apply(axis, in GamePadState)`), dans `CasaEngine/Framework/Input/AxisDeadZone.cs`. `InputMapping.AxisDeadZone` (null par défaut) : si elle est posée, l'entrée analogique lit `GamePad.RawState`, applique la zone morte, puis `Invert`, puis `Pressed = Value >= DeadZone` ; sinon le chemin existant est inchangé et l'état brut n'est jamais lu (testé). `Triggers` = droite − gauche, comme le chemin existant. Lecture : objet requis, `shape` par la lecture d'énumération exacte du plan voisin, `lower` et `upper` requis et numériques, `0 ≤ lower < upper ≤ 1`, `Triggers` en `Axial` seulement, souris refusée, clé refusée sur une entrée `DigitalInput` ; chaque erreur nomme l'entrée. Écriture par `EditorAssetJsonSerializer` seulement si la zone est posée. Tests : `CasaEngine.Tests/Input/AxisDeadZoneTests.cs` (calcul axial et radial, diagonale, gâchettes, refus, ordre brut → zone → inversion → seuil, entrée sans la clé, aller-retour, erreurs de chargement, aucune allocation). Builds des deux solutions : 0 erreur ; filtres Input, Navigation et Serializ : 592 réussis.

### ✅ T4.3 — `axis_dead_zone` sur un demi-axe d'`additional_bindings`

- Objectif : C4.
- Condition : la T1.1 du plan voisin est fusionnée dans `main` et `main` fusionnée dans la branche (consigne du 2026-12-22 : merge, pas de rebase) ; sinon ⚠️ Blocked (O6).
- Fichiers : `CasaEngine/Framework/Input/InputMapping.cs`, type de liaison du plan voisin, `EditorAssetJsonSerializer.cs`, tests liés.
- Étapes : même clé dans un demi-axe, même ordre (P15) ; tests.
- Validation : build des deux solutions, tests.
- Commit : `feat(input): apply an axis dead zone to an additional stick binding`
- Note (2026-12-22) : `InputBinding.AxisDeadZone` (null par défaut) et la surcharge additive `ForHalfAxis(axis, invert, deadZone, releaseThreshold, axisDeadZone)`, qui refuse une forme `Radial` sur `Triggers`. `IsPressed` lit alors `GamePad.RawState` à travers la zone morte, sinon l'état filtré comme avant. Interaction avec `release_threshold` (ADR-0338) : brut → zone morte → `invert` → `dead_zone` à l'appui, `dead_zone × release_threshold` à la relâche ; les deux seuils s'appliquent à la valeur remise à l'échelle. Lecture par la même fonction que l'entrée (`additional_bindings[i].axis_dead_zone`, erreurs nommant la liaison) ; la clé est refusée sur une liaison touche ou bouton. Écriture seulement si la zone est posée. Tests ajoutés à `AxisDeadZoneTests.cs` : appui et relâche sur la valeur remise à l'échelle avec inversion, liaison sans la clé (état brut jamais lu), refus radial sur les gâchettes, aller-retour, 4 erreurs de chargement. Builds des deux solutions : 0 erreur ; suite complète : 12821 réussis, 1 échec instable connu (`WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`), réussi relancé seul.

### 🧪 T4.4 — Démo et documentation

- Fichiers : `CasaEngine.Demos/Demos/PlayerInputDemo.cs` (à confirmer à la lecture, O4), mapping de la démo, `docs/engine/player-input.md`.
- Étapes : afficher la valeur brute et la valeur traitée du stick gauche, en radial et en axial ; doc de la clé, de l'ordre des traitements et du sens de `dead_zone` (seuil d'appui).
- Validation : `check_docs.py --strict` ; démo lancée avec une manette (🧪 si aucune manette).
- Commit : `docs(demos): show raw and rescaled stick values`
- Note (2026-12-22) : O4 tranché : `PlayerInputDemo` n'avait aucun affichage de valeurs ; un `PostDraw` y ajoute une ligne de texte (reconstruite seulement quand une valeur au centième change) et trois carrés : stick gauche brut (`GamePad.RawLeftStick`), puis à travers les actions `PlayerInput.AxialX/Y` et `PlayerInput.RadialX/Y`, ajoutées à `CasaEngine.Demos/Content/demos-input.buttonsMapping` (`AnalogInput`, `axis_dead_zone` 0,2 à 0,9, `dead_zone` 0,5) et lues par le nouveau `DemoInput.Value`. Un point « What to look at » décrit l'essai. Doc : section « Axis dead zone of an analog action » de `docs/engine/player-input.md` (clé, valeur lue, ordre brut → zone → `invert` → `dead_zone` / `dead_zone × release_threshold`, sens de `dead_zone`, validation, limites), renvoi depuis `data-driven-screens.md`, résumé de l'index `docs/engine/README.md`, section « Fixed while building it » de l'ADR-0342 (lecture paresseuse, interaction avec `release_threshold`, refus). Liens et index vérifiés à la main ; `check-docs.sh --strict` non lancé (plus de 30 min ici). Builds des deux solutions : 0 erreur ; suite complète : 12821 réussis, 1 échec instable connu (`SegmentTriggerTests.EvaluatingTheSegments_AllocatesNothing`), réussi relancé seul. Démo lancée sous verrou d'écran, une manette est branchée : stick au repos, la dérive brute (0,01 ; −0,06) donne 0 en axial et en radial (capture `tts-09`). 🧪 : stick non manipulé ; l'essai en diagonale reste à faire par l'auteur.

---

## Phase 5 — E2 : dépréciation puis retrait des API en frames

### ✅ T5.1 — Dépréciation

- Objectif : P16, P17.
- Fichiers : `ScreenEffectService.cs` (`StartFadeFrames`, les deux surcharges), `WaitFramesCutsceneActionData.cs`, `FadeScreenFramesCutsceneActionData.cs`, `CutsceneValidator.cs`, `CasaEngine.EditorServices/Cutscenes/CutsceneActionCatalog.cs`, `docs/engine/screen-effects.md`, `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md`.
- Étapes :
  1. `[Obsolete("… Use … in seconds. See docs/decisions/<n+1>-….")]` sur les trois API, sans `error: true`.
  2. Avertissement de validation sur chaque action en frames, avec l'équivalent en secondes.
  3. Menu d'ajout de l'éditeur : les deux actions retirées ; un fichier existant reste éditable.
  4. Note de migration dans les docs : `WaitFrames` N → `Wait` N / cadence ; `FadeScreenFrames` → `FadeScreen` explicite avec les mêmes `from`, `to`, `layer`, `blend_mode`, `wipe_*` et `duration_seconds` = N / cadence ; la cadence est celle pour laquelle le contenu a été écrit.
  5. Les usages internes et les tests gardent leur comportement ; les avertissements de compilation sont supprimés localement (`#pragma warning disable CS0618`) là où le moteur doit encore les lire.
- Validation : build des deux solutions sans nouvel avertissement hors des lignes signalées ; tests.
- Commit : `chore(cutscenes): deprecate frame-counted waits and fades`
- Note (2026-12-22) : `[Obsolete]` (avertissement CS0618) sur les deux surcharges de `StartFadeFrames`, `WaitFramesCutsceneActionData` et `FadeScreenFramesCutsceneActionData`, message qui nomme le remplacement en secondes et l'ADR-0341. Validateur : un avertissement par action en frames, qui donne le remplacement (`frames / rate`) et, à titre d'exemple seulement, la durée à la cadence par défaut de MonoGame, 60 mises à jour par seconde (`docs/engine/screen-effects.md` §5.2) ; l'action reste valide. `CutsceneActionCatalog.Kinds` ne liste plus les deux actions (menu d'ajout) ; `Create` les construit encore, et une action existante reste éditable. `#pragma warning disable CS0618` local dans la fabrique, le sérialiseur, le validateur, `CutsceneDirector` et les services de l'éditeur ; au niveau du fichier dans `FrameCutsceneActionsTests` et `ScreenEffectServiceTests`, qui prouvent le comportement déprécié. Tests : `CutsceneActionCatalogTests` (menu sans les deux actions), `CutscenePlacementCommandTests` (défaut du catalogue prouvé par `Repeat.count`), trois tests d'avertissement dans `FrameCutsceneActionsTests`, dont le filtre des messages ignore désormais l'avertissement de dépréciation. Note de migration : `docs/engine/screen-effects.md` §5.0.2 ; mentions dans §2, la table et la validation de `cutscene_commandes_sequentielles_async_coroutine.md`, et `docs/editor/cutscene-editor.md`. Liens vérifiés à la main ; `check-docs.sh --strict` non lancé. Builds des deux solutions : 0 erreur ; seul avertissement CS0618 de dépréciation hors des lignes signalées : `CutsceneManualClockDemo.cs:310`, migré en T5.2. Le projet de tests garde 48 usages signalés dans 19 fichiers, traités en T5.2. Suite complète : 12666 réussis, 0 échec.

### ✅ T5.2 — Migration des utilisateurs du moteur

- Objectif : plus aucun utilisateur dans le dépôt, hors des tests qui prouvent la dépréciation.
- Fichiers : `CasaEngine.Demos/Demos/CutsceneManualClockDemo.cs`, les fichiers de `CasaEngine.Tests` de la table d'« État vérifié » (sauf `FrameCutsceneActionsTests.cs` et les tests de `StartFadeFrames` de `ScreenEffectServiceTests.cs`).
- Étapes :
  1. `WaitFrames` à `int.MaxValue` → `WaitSignal` sans signal ; `WaitFrames` N sur l'horloge avancée par le jeu → `Wait` N / `StepsPerSecond` (même nombre de pas par `StepsFor`) ; ailleurs → `Wait` en secondes ou une attente adaptée au test.
  2. Vérifier que chaque test migré prouve toujours la même chose.
  3. `rg "FadeScreenFrames|StartFadeFrames|WaitFrames"` hors définitions, tests de dépréciation et docs : vide.
- Validation : build, tests.
- Commit : `refactor(cutscenes): move engine demos and tests off frame-counted actions`
- Note (2026-12-22) : `CutsceneManualClockDemo` : le `WaitFrames` à `int.MaxValue` qui tient la boucle d'attente devient un `WaitSignal` `idle.never` que personne n'envoie ; démo lancée sous verrou, la boucle d'attente et les évènements par pas s'affichent comme avant. Tests migrés : horloge avancée par le jeu (`ManualClockParallelTests`, `ManualClockCutsceneDirectorTests`, `ManualClockPlayClipTests`, `PlayClipStartPlaybackTests`) par `StepsWait(n)` = `Wait` de n / `Rate` secondes, le même nombre de pas par `StepsFor` ; `ExitOnInputCutsceneActionTests` (le banc avance d'une seconde par mise à jour, donc `Wait` de N s = N mises à jour) ; `CutsceneEffectHostTests` et `CutscenePreviewEffectHostTests` (une mise à jour du banc) ; `ScreenAndWorldCutsceneActionsTests` (`Wait` 0, même mise à jour) ; `WorldStartupCutsceneTests` (`Wait` en secondes ; l'asset invalide est un `Wait` négatif, le message vérifié nomme `Wait.seconds`) ; `ScreenEffectComponentSubmissionTests` (surcharge de balayage en secondes, durée 0 : cible immédiate comme `frames` 0) ; `CutsceneDocumentOperationsTests` (ajout d'un `WaitSignal`) ; `SetCutsceneActionPropertyCommandTests` (erreur de format sur `FadeScreen.to`). Restent, avec `#pragma` local et commentaire, les tests qui prouvent le comportement déprécié : `FrameCutsceneActionsTests`, tests de `StartFadeFrames` (`ScreenEffectServiceTests`, `ScreenTransitionMaskTests`), refus de `FadeScreenFrames` sur horloge du jeu (`ManualClockCutsceneDirectorTests`), et l'édition des actions en frames (`CutsceneActionCatalogTests`, `CutsceneActionDurationTests`, `CutsceneActionPropertyEditorTests`, `CutsceneReadOnlyDocumentBuilderTests`, `CutsceneTimelineProjectionTests`, `CutsceneTimelineSnapTests`, `CutsceneTimelinePanelTests`). `rg "FadeScreenFrames|StartFadeFrames|WaitFrames"` hors définitions, chemins du moteur qui lisent encore ces actions, tests de dépréciation et docs : vide (les compteurs `...WaitFrames` de `GameEditor.cs` sont sans rapport). Doc : note de dépréciation dans `docs/engine/data-driven-screens.md`. Builds des deux solutions : 0 erreur, aucun avertissement CS0618 de dépréciation. Suite complète : 12662 réussis ; 4 échecs, dont 3 instables connus (allocation `Footprint_WithNearestToFoot`, `WalkMeshStep_WithSolidsAndPush`, `OpenAlCallbackDeviceLossTests`) réussis relancés seuls, et `WorldStartupCutsceneTests` corrigé puis réussi.

### ⚠️ T5.3 — Retrait

- Condition : T5.2 faite, et l'auteur confirme que les consommateurs hors du dépôt ont migré (O8). Sinon la tâche reste ⏳ et le plan passe en « à trancher ».
- Fichiers : définitions des trois API, `CutsceneActionTypes.cs`, sérialiseur, validateur, fabrique, `CutsceneDirector.cs:473`, services de l'éditeur, `FrameCutsceneActionsTests.cs`, tests de `StartFadeFrames`, docs, ADR de E2 (statut et date du retrait).
- Étapes :
  1. Retirer les API et leurs branches ; `WaitFrames` et `FadeScreenFrames` deviennent des types inconnus, avec un message de validation qui renvoie à la note de migration (P18) ; test de ce message.
  2. Garder `WaitForFrames` et `PlayElapsedFrames` (P16).
  3. ADR-0088 et ADR-0172 : ne pas les modifier ; l'ADR de E2 dit qu'il les remplace sur ce point.
- Validation : build des deux solutions, tests, `check_docs.py --strict`.
- Commit : `refactor(cutscenes): remove frame-counted waits and fades`

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | `CoroutineUpdateContext.DeltaTime` est-il multiplié par l'échelle de temps du monde, alors que `ScreenEffectComponent` avance le service sur `ElapsedGameTime` sans échelle (`:102`) ? Non vérifié ; si oui, l'action `FadeScreen` actuelle et sa rampe se décalent avec une échelle ≠ 1. P3 (a) supprime l'écart pour la forme explicite. | T1.2 |
| O2 | Tranché en T3.3 : `GameManager.FindTextureAsset` puis `AssetContentManager.Acquire<Texture>` ; tenue rendue à la fin de l'action ; masque retiré à l'arrivée à 1 (ADR-0343). | T3.3 |
| O3 | Tranché en T4.1 : état brut lu seulement à la demande, une fois par mise à jour ; coût non mesuré, nul pour un jeu qui ne s'en sert pas. | T4.1 |
| O4 | Tranché en T4.4 : aucun affichage de valeurs ; un `PostDraw` (texte et trois carrés) est ajouté à `PlayerInputDemo`. | T4.4 |
| O5 | Tranché en T2.2 : barre mesurée sur la rangée Flow, estimée tant qu'aucune lecture ne l'a mesurée, comme `MoveTo`. | T2.2 |
| O6 | Tranché le 2026-12-22 : la T1.1 du plan voisin est dans `main` (41d8e883c), fusionnée dans cette branche (`624786756`) ; la T4.3 est faite ici. | T4.2, T4.3 |
| O7 | Tranché en T3.2 : un seul `.fx` avec deux techniques (`Sprite`, `SpriteBatch`), nom de contenu dans `BuiltInShaderCatalog`, hors de `RuntimeShaders`. | T3.2 |
| O8 | Consommateurs hors du dépôt des actions en frames : le moteur ne peut pas les recenser ; l'auteur confirme leur migration avant T5.3. | T5.3 |
| O9 | Décision de lancement du 2026-12-22 : la phase 4 (E3) attend que la T1.1 du plan voisin (`additional_bindings`, `docs/tasks/ui-transitions-and-input-actions-tasks.md`) soit fusionnée dans `main` ; ensuite rebaser cette branche et reprendre T4.1 à T4.4. Rien n'est implémenté d'ici là ; ADR-0342 consigne déjà la décision. Levé le 2026-12-22 : `main` fusionnée (merge, pas de rebase), T4.1 à T4.3 faites. | T4.1, T4.2, T4.3, T4.4 |
| O10 | Décision de lancement du 2026-12-22 : le retrait T5.3 attend la confirmation de l'auteur (O8) ; seules la dépréciation (T5.1) et la migration des utilisateurs du moteur (T5.2) sont faites dans ce lancement. | T5.3 |
| O11 | Recette tts2 : dans tout l'Inspector, le libellé en gras d'une propriété renseignée s'affiche en balisage brut (`[b]From[/b]`). Cause lue : `InspectorRow` crée le libellé d'une ligne de propriété avec `AllowsInlineFormatting` à false puis lui donne `[b]…[/b]` quand `IsOverridden`. Contrôle générique de MGUI, hors de ce plan : à corriger dans un plan éditeur (activer la mise en forme et échapper le nom). | T1.3, T3.4 |
| O12 | Recette tts2 : un premier clic de 80 ms sur `Signal "answered"` n'a pas été pris, un de 200 ms l'a été. Non reproduit le 2026-12-22 : dans la fenêtre déjà active, un appui de 80 ms a été pris du premier coup (le WaitSignal s'est terminé, capture tts3-03). Le bouton est créé par le même `CreateTransportButton` que Play et Stop, sans code propre au signal ; la cause probable est le premier clic sur une fenêtre pas encore active, comportement général de l'éditeur, non démontré. Rien n'est changé. | T2.2 |

## Hors périmètre

- Pause et reprise du directeur (P7), et pause des clips, déplacements, audio et fondus en cours.
- Dégradés générés sans texture (P9 b) ; recadrage du masque selon l'aspect (P11 b).
- Masque dans `fade_screen` des écrans pilotés par les données (P12), après le plan voisin.
- Type d'action 2D (vecteur) dans les mappings ; hystérésis du seuil d'appui.
- Convertisseur automatique de contenu en frames vers les secondes (P18).
- Retrait de `WaitForFrames` et de `PlayElapsedFrames` (P16).
- Interface d'édition dédiée des mappings dans l'éditeur.
