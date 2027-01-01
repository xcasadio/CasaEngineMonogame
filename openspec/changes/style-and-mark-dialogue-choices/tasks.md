# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked. Branche de code à créer depuis `main`. Builds : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`.

**Accord de l'auteur le 2027-01-01**, avec les quatre recommandations de `design.md`. Branche de code : `feat/dialogue-choices`, depuis `d3107dd65`.

## 1. Marque

- [x] ✅ 1.1 (petite) Choisir la réponse marquée au départ (D3). Tests : première réponse sans réglage ; autre réponse marquée et validée par une seule pression ; index hors de la liste refusé sans rien changer ; nouvelle liste sur une boîte ouverte ; présentateur d'un jeu qui n'a pas la nouvelle méthode ; boîte modale et non modale. Builds des deux solutions ; groupe `Dialogue`. Commit : `feat(dialogue): choose the answer marked at first`
- [x] ✅ 1.2 (petite) Ajouter `MarkedChoice` et `MarkedChoiceChanged` (D4). La dernière réponse marquée est gardée quand un autre élément de la boîte a le focus. Tests : clavier, manette, touche répétée, Tab qui revient au début ; Haut sur la première réponse et Bas sur la dernière sans changement ni événement ; passage par `btnClose`, puis retour sur la même réponse et sur une autre ; souris enfoncée sur une réponse et relâchée ailleurs, puis une touche ; silence à l'ouverture, à la nouvelle liste, à la fermeture, au survol, au clic et au retour d'un menu ; validation, nouvelle liste et fermeture depuis le gestionnaire ; aucune allocation sans changement. Builds des deux solutions ; groupes `Dialogue` et `UI`. Commit : `feat(dialogue): tell when the marked answer changes`

## 2. Aspect

- [x] ✅ 2.1 (petite) Dans MGUI, retirer un élément nommé d'un balisage lu (D2), avec son ADR. Tests : élément direct et imbriqué, absent, styles du balisage gardés par l'élément retiré, fenêtre construite sans lui. `MGUI.Tests`, groupe `Xaml`, puis build des deux solutions. Commit dans MGUI : `feat(xaml): take a named element out of a parsed definition` ; pointeur dans le commit de 2.2.
- [x] ✅ 2.2 (moyenne) Construire les réponses depuis `btnChoice` (D1). Tests : sans modèle, mêmes boutons et même taille qu'avant ; couleurs, marges, alignement, style du balisage et `FocusedBackground` repris ; texte écrit, texte d'exemple remplacé, liaisons ; chaque réponse valide son index ; modèle invisible dans le jeu ; modèle hors de `pnlChoices`, d'un autre type, ou avec un élément nommé : avertissement, modèle retiré, réponses validables ; modèle désactivé, caché, insensible à la souris, par attribut, par style et par liaison : avertissement, aspect d'aujourd'hui, et la question se valide au clavier et à la manette ; changement de thème ; boîte placée et boîte ancrée à la bonne taille ; image de la boîte sur la carte graphique. Vérifier aussi que l'éditeur d'écrans montre et enregistre le modèle sans changer le fichier. Builds des deux solutions ; groupes `Dialogue`, `UI` et `ScreenEditor`. Commit : `feat(dialogue): build the answers from a button of the box markup`

## 3. Démo et documentation

- [x] ✅ 3.1 (petite) Dans `PlacedDialogueDemo`, donner un aspect aux réponses, marquer la seconde au départ et jouer un son quand la marque bouge. Montrer un repère à gauche de la réponse marquée, par une image dans `FocusedBackground`, si MGUI le permet sans code (lu, non essayé). Compléter les documents de « Documentation Impact ». Validation : démo lancée et capturée par elle-même ; `python -I Tools/check_docs.py --strict` ; `openspec validate style-and-mark-dialogue-choices --strict` ; 🧪 jusqu'à la recette de l'auteur. Commit : `docs(dialogue): show styled answers in the placed dialogue demo`
  Accepté sur images par l'auteur le 2027-01-01.
- [ ] ⏳ 3.2 Lancer la suite complète une seule fois, par groupes, avec l'accord du coordinateur.

## Workflow follow-up

- Recette de l'auteur : accepté sur images le 2027-01-01. Aucun essai au clavier ou à la manette n'est noté ici.
- ADR-0613 et ADR-0068 de MGUI `Accepted` le 2027-01-01. Reste `openspec archive style-and-mark-dialogue-choices`.
