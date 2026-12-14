# Plan agent IA — Survol après une mise en page, mise en page au moment du dessin (résumé)

Plan terminé le 2026-12-12. Version complète : `git show a89a92f7c:docs/tasks/ui-hover-and-layout-at-draw-tasks.md`.

- **Sujet** : deux restes de [ui-layout-before-draw-tasks.md](ui-layout-before-draw-tasks.md). (1) MGUI testait le survol sur les rectangles
  de la mise à jour d'avant la mise en page : un élément déplacé sous une souris immobile n'était survolé qu'au prochain mouvement. (2) La mise
  en page de fin de `UIRoot.RunFrame` venait avant la mise à jour des mondes : ce qu'un monde règle dans un écran était dessiné une frame avec
  la mise en page d'avant, et un jeu devait mettre sa fenêtre en page lui-même (`ApplySizeToContent`). Équivalents : resynchronisation différée
  de la souris de WPF après le layout, reconstruction des layouts juste avant le rendu de Unity (`Canvas.willRenderCanvases`).
- **Dates** : demande le 2026-12-12 (« pas de workaround que des corrections intelligente ») ; plan approuvé par l'agent sur délégation de
  l'auteur (« sois autonome et approuve le plan tout seul et fait touttes le's taches »).
- **Branches** : `chantier/hover-and-layout-at-draw` depuis `main` `9023d817d` (moteur) et `chantier/hover-after-layout` depuis `develop`
  `4f1b760c` (MGUI).
- **Commits** : MGUI `744e414b` (survol testé de nouveau à la mise à jour qui suit une mise en page, tests `WindowHoverAfterLayoutTests`, deux
  tests de navigation dont la souris était sur une fenêtre) ; moteur `18ae4305f` (plan), `72241a002` (pointeur MGUI), `c7c80af9c` (mise en page
  dans `UIRoot.Draw` par `LayOutBeforeDraw`, tests `UIRootRunFrameLayoutTests`), `a89a92f7c` (vérification).
- **ADR produites** : [ADR-0312](../../decisions/0312-the-ui-is-laid-out-just-before-it-is-drawn.md) (moteur, remplace la place de l'appel
  décidée par l'ADR-0309) et ADR-0044 de MGUI (`MGUI/Docs/decisions/0044-the-hovered-element-is-tested-again-after-a-layout.md`).
- **Résultat** : builds des deux solutions et de MGUI sans erreur, `MGUI.Tests` 5368/5368, `CasaEngine.Tests` 11842/11842, `check-docs`
  0 violation, vérification indépendante CONFIRMED. Essai dans un jeu, relevé au dessin d'une fenêtre réglée par la logique du monde, sans mise
  en page faite par le jeu : 125 dessins sur 1380 avec une mise en page invalide à l'ancienne place de l'appel, 0 sur 1380 dans `Draw`.
- **Remarque de la vérification (P4, laissée en l'état)** : une mise en page pendant un glisser à la souris ne relance pas le test du survol
  après le relâchement ; il est rattrapé au mouvement ou à la mise en page suivante.

## Restes et points ouverts recopiés

- O1 et O2 du plan précédent restent : popups hors de la passe ; l'éditeur appelle `_desktop.Update()` lui-même et garde le décalage d'une frame.
- Hors périmètre : un élément déplacé sans mise en page de sa fenêtre (transformation de rendu, défilement) n'est testé qu'aux événements
  habituels.
