# Design

## Context

- `ScreenStack.Update` (`CasaEngine/Framework/UI/ScreenStack.cs:163-183`) calcule `startIndex` une fois (écran bloquant le plus haut, sinon 0), puis met à jour `_screens[startIndex..Count)` par indice, en relisant `Count` à chaque tour.
- `Remove` (`:123-133`) et `Pop` (`:105-120`) retirent l'écran de `_screens` tout de suite, puis appellent `Hide` et retirent ses fenêtres du bureau. `Clear` appelle `Pop` en boucle. `PushBuilt` et `RemoveBuilt` (`:95`, `:98`) servent aux tests.
- `Push` (`:75-89`) ajoute l'écran en fin de liste : la boucle l'atteint à la même image. `DataDrivenScreen` s'appuie sur ce comportement (`DataDrivenScreen.cs:441-445` : un écran ouvert par `open_screen` reçoit son premier `Update` à l'image où il s'ouvre).
- Les autres chemins : `MGDesktop.Update` parcourt une copie des fenêtres (`MGUI/MGUI.Core/UI/MGDesktop.cs:1673-1688`), un retrait pendant l'entrée ne la perturbe pas ; le clic d'un `DataDrivenScreen` est mémorisé et sa commande s'exécute dans l'`Update` de l'écran (`DataDrivenScreen.cs:1155-1160`), donc dans la boucle de la pile ; `UIRoot.Draw` (`UIRoot.cs:246-255`) ne parcourt pas la pile ; la boucle des écrans gelés (`ScreenStack.cs:173-179`) appelle `FollowFocusWhileFrozen` qui ne touche pas la pile (`DataDrivenScreen.cs:1136-1140`).

## Goals / Non-Goals

**Goals :** aucun écran resté sur la pile n'est sauté ; le retrait reste immédiat ; un écran poussé pendant la boucle est mis à jour à la même image ; aucune allocation par image ; aucune API publique changée.

**Non-Goals :** `NotifyScreenBounds`, le commentaire d'ordre de la classe, la double mise à jour d'un écran retiré puis repoussé (voir `proposal.md`, hors périmètre).

## Decisions

1. **Curseur de mise à jour corrigé par les retraits.** La boucle avance un indice gardé en champ (`-1` hors de la boucle). Tout retrait passe par une seule méthode privée qui retire par indice et, si l'indice retiré est inférieur ou égal au curseur, recule le curseur d'un cran : l'écran qui suivait est atteint au tour suivant. Un retrait au-dessus du curseur ne le touche pas, l'écran retiré n'est donc pas mis à jour. Le curseur est remis à `-1` dans un `finally`, sans allocation.
   - *Alternative : itérer sur un instantané de la pile* (liste conservée, remplie à chaque image). *Rejetée :* un écran poussé pendant la boucle ne serait plus mis à jour à la même image, ce dont `DataDrivenScreen` dépend (`DataDrivenScreen.cs:441-445`) ; un écran retiré pendant la boucle serait mis à jour après son `Hide`, sauf à tester sa présence à chaque tour.
   - *Alternative : différer à la fin de la boucle les retraits demandés pendant `Update`*, comme les moteurs modernes diffèrent les destructions demandées pendant une mise à jour. *Rejetée :* un retrait de la pile n'est pas une destruction (l'écran peut être repoussé), et différer change la sémantique publique de `Remove` et `Pop` : `Pop` doit rendre l'écran retiré, `Top`, `Screens` et `IsTopScreen` resteraient faux jusqu'à la fin de la boucle pour les écrans suivants, `Hide` serait retardé, et un retrait suivi d'un `Push` du même écran dans la même image demanderait des règles nouvelles.
2. **ADR.** Le comportement corrigé lève une limite écrite dans ADR-0082 : ADR-0405 l'enregistre et modifie ADR-0082.

## Risks / Trade-offs

- [Un écran qui dépendait du saut] → aucun cas connu ; le saut n'était documenté que comme limite. La suite complète de tests le vérifie.
- [Une `Update` imbriquée de la même pile (un écran qui appelle `ScreenStack.Update`)] → non prise en charge aujourd'hui non plus ; le curseur de la boucle intérieure écraserait celui de l'extérieure. Aucun appel de ce genre dans le moteur.
