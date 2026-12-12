# Plan agent IA — Mise en page de l'interface après les écrans, avant le dessin (résumé)

Plan terminé le 2026-12-12. Version complète : `git show 7839c7e22:docs/tasks/ui-layout-before-draw-tasks.md`.

- **Sujet** : un écran qui change un élément dans son `Update` le voyait dessiné une frame avec la mise en page de la frame précédente (un élément
  montré et déplacé dans le même `Update` apparaissait une frame à son ancienne place). Ordre des moteurs actuels : mise en page juste avant le
  rendu (Unity `Canvas.willRenderCanvases`, passe de layout de WPF).
- **Dates** : demande et approbation du plan le 2026-12-12 (« pas de workaround mais un correctif intelligent », « ok plan approuvé, vas-y ») ;
  accord de fusion le 2026-12-12 (« ok merge dans main du moteur et mets à jour le pointeur »).
- **Branche** : `chantier/layout-before-draw` depuis `main` `9c4b1b79c` (moteur) et depuis `develop` `466b7c7a` (MGUI), fusionnées en avance rapide,
  sans commit de fusion, non poussées.
- **Commits** : MGUI `146ffa44` (`MGDesktop.ValidateLayout()`, tests, ADR-0043 de MGUI) ; moteur `f70414583` (plan), `579a78d26` (pointeur MGUI),
  `c80d6bc3a` (appel en fin de `UIRoot.RunFrame`, test `CasaEngine.Tests/UI/UIRootRunFrameLayoutTests.cs`), `c37c42f57` (vérification), `7839c7e22`
  (recette).
- **ADR produites** : [ADR-0309](../../decisions/0309-a-ui-frame-lays-out-the-screens-changes-before-it-is-drawn.md) (moteur) et ADR-0043 de MGUI
  (`MGUI/Docs/decisions/0043-a-desktop-lays-out-invalidated-windows-between-update-and-draw.md`).
- **Résultat** : `UIRoot.RunFrame` finit par `desktop.ValidateLayout()`, qui met en page les fenêtres invalidées (racines, superposition, modales,
  imbriquées) sans traiter d'entrée et sans allocation quand rien n'est invalide. Builds des deux solutions sans erreur, `MGUI.Tests` 5309/5309,
  `CasaEngine.Tests` 11754/11754, vérification indépendante CONFIRMED, mesure dans un jeu : 2 frames mal placées sans l'appel, 0 sur 1834 avec.
- **Remarques de la vérification (P4, laissées en l'état)** : la passe valide toujours taille et position d'une fenêtre valide, donc les événements
  de position et de taille d'une fenêtre déplacée par un écran partent en fin de `RunFrame` ; une fenêtre invalidée dans la même frame par une
  animation et par un écran est mise en page deux fois.

## Restes et points ouverts recopiés

- O1 : les popups (menu contextuel, info-bulle) ne sont pas dans la passe ; proposition retenue : non.
- O2 : l'éditeur appelle `_desktop.Update()` lui-même (`CasaEngine.Editor/GameEditor.cs`) et garde le décalage d'une frame ; chantier à part si
  l'auteur le souhaite.
- Hors périmètre : retirer les contournements écrits dans les jeux (chaque jeu dans son dépôt) ; le survol calculé sur les `ActualLayoutBounds` de
  la mise à jour précédente (un élément déplacé sous une souris immobile n'est survolé qu'au prochain mouvement), limite préexistante de MGUI.
