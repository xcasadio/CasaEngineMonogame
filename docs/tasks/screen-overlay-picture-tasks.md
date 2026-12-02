# Plan agent IA — Image du voile d'écran

Besoin générique remonté par un projet de jeu : un voile d'écran qui n'est pas d'une seule couleur, par exemple un dégradé linéaire incliné, calculé par le code de jeu à chaque mise à jour et mélangé à la scène (soustraction, addition, alpha). Plan écrit, approuvé et lancé par l'agent sur l'autonomie complète donnée par l'auteur le 2026-11-28 (« sans approbation »).

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

- `ScreenEffectComponent` peut dessiner une image fournie par le code de jeu à la place du pixel blanc du voile : l'image (ou un rectangle de l'image) est étirée sur la partie couverte de la vue et multipliée par la couleur du voile, avec son mélange et sa couche.
- Sans image, le voile est dessiné exactement comme avant.

Hors périmètre : voir la dernière section.

## État vérifié du dépôt (2026-11-28)

Branche depuis `main` = `756c50a0`. Reprise le 2026-12-02 : branche recréée depuis `main` = `8aba7597`, base choisie par l'auteur.

- `ScreenEffectService` (sans type MonoGame) porte la couleur, l'alpha, le mélange, la couche, la rampe et la part couverte (`Coverage`, `WipeEdge`, ADR-0172) ; `GetCoveredArea` donne le rectangle couvert.
- `ScreenEffectComponent.SubmitOverlay(renderer, cameraPosition, viewportWidth, viewportHeight, overlayTexture = null, scissorRectangle = null)` met en file un quad : la texture `overlayTexture` (paramètre de test) ou le pixel blanc 1×1 du composant, avec la source fixe `PixelSource` (0, 0, 1, 1), étirée à la taille couverte, teintée par la couleur du service, avec `Service.Blend` et `ignoresDepth`. `Update` (couche `BelowUI`) et `Draw` (`IPostUIOverlay`, couche `AboveUI`) l'appellent tous deux.
- Le mélange `Subtractive` de `SpriteRendererComponent` calcule destination − (texture × couleur) (`ReverseSubtract`, `One`, `One`).
- `docs/engine/screen-effects.md` §2.0 et ADR-0172 listent le volet par masque comme non couvert. `rg -n "OverlayPicture|SetOverlayPicture" CasaEngine` ne trouve rien.
- `CasaEngine.Demos/Demos/TileMapDemo.cs` montre déjà le voile (touches 1 et 2) ; `CasaEngine.Demos/Content/demos-input.buttonsMapping` déclare ses actions.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | (agent) `ScreenEffectComponent.SetOverlayPicture(Texture2D picture, Rectangle source)` : le voile dessine `source` de `picture` étiré sur la partie couverte, multiplié par la couleur du service. Une source vide ou de taille négative lève `ArgumentOutOfRangeException` ; une image nulle lève `ArgumentNullException`. `ClearOverlayPicture()` revient au pixel blanc. Propriétés en lecture `OverlayPicture` et `OverlayPictureSource`. Le composant ne possède pas l'image : il ne la libère pas. |
| D2 | (agent) L'image est un réglage de rendu du composant, pas un état du service : `SetOverlay`, `StartFade`, `StartFadeFrames` et `Clear` ne la changent pas ; le code qui la pose la retire. Le service reste sans type MonoGame. L'aperçu de cutscene de l'éditeur n'est pas concerné (aucune donnée de cutscene ne pose d'image). ADR-0248 (le plan prévoyait 0173, numéro pris depuis par `0173-documentation-layout.md`). |

## Règles d'exécution pour l'agent

Celles de `docs/plan-template.md`. Branche `feature/screen-gradient-overlay`, dans un worktree hors du dépôt parent. Fusion en avance rapide dans le `main` local à la fin, sans push.

## Légende des statuts

⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tout passe.
- Démo des cartes de tuiles : la touche 3 pose et retire un dégradé soustractif au-dessus de l'interface.

---

## Tâches

### ✅ T1 — Image du voile

- Fichiers : `CasaEngine/Framework/Application/Components/ScreenEffectComponent.cs`, `CasaEngine.Tests/Rendering/ScreenEffects/ScreenEffectComponentSubmissionTests.cs`, `docs/engine/screen-effects.md`, `docs/decisions/0248-the-screen-overlay-can-draw-a-picture.md`, `docs/decisions/README.md`.
- Validation : build de `CasaEngine.MonoGame.sln`, `dotnet test`.
- Commit : `feat(screen-effects): let the screen overlay draw a picture`.
- Résultat : le code et les tests écrits le 2026-11-28 n'avaient pas été commités ; le worktree a été supprimé le 2026-12-01. Ils sont reconstitués le 2026-12-02 à l'identique depuis le journal de la session de l'agent, puis la documentation et l'ADR, non écrites alors, sont ajoutées. Ordre vertical de l'image déduit du code du rendu de sprites, pas encore vu à l'écran (T2).

### ✅ T2 — Démo

- Fichiers : `CasaEngine.Demos/Demos/TileMapDemo.cs`, `CasaEngine.Demos/Content/demos-input.buttonsMapping`.
- Validation : build, `dotnet test` (tests de configuration des démos), lancement de la démo.
- Commit : `docs(demos): show a gradient screen overlay picture in the tile map demo`.
- Résultat : action `TileMap.GradientOverlay` (touche 3, bouton B) ; la démo crée une image 64×64 de gris `(x + 3y) × 255 / 252`, la pose au-dessus de l'interface en soustraction blanche, et la retire au second appui. Variable d'automatisation `CASAENGINE_TILEMAP_GRADIENT_OVERLAY=1`. Capture 1024×768 comparée à la même capture sans image (fond 100, 149, 237) : soustraction du bleu de 63 en haut à droite, 106 à gauche à y = 430, 170 à droite à y = 430, 191 en bas à gauche, égale au dégradé attendu à ±1 ; la rangée du haut de l'image est en haut de l'écran, la fenêtre d'aide est assombrie.

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Aucune donnée de cutscene ne pose d'image : un dégradé décrit par les données (`FadeScreenFrames`) reste à décider si un projet en a besoin. | T1 |

## Hors périmètre

- Image du voile dans les données de cutscene et dans l'aperçu de l'éditeur.
- Génération de dégradés par le moteur : l'image est fournie par le code de jeu.
