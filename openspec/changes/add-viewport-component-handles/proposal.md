# Proposal

## Why

Un composant ne peut montrer dans la vue 3D que sa propre position. Une courbe, elle, se règle point par point. Aujourd'hui l'éditeur n'a rien pour cela :

- la vue ne sait pas demander à un composant ses poignées : `ComponentEditorBase` n'a aucune méthode de vue (`CasaEngine.Editor/Controls/ComponentEditors/ComponentEditorBase.cs:25`) ;
- le choix à la souris ne connaît que les composants racines, plus une sélection explicite (`CasaEngine.Editor/Runtime/EditorViewportGizmoController.cs:799`) ;
- choisir un objet qui n'est pas un composant désélectionne l'entité, car seul le propriétaire d'un `EntityComponent` est gardé (`EditorViewportGizmoController.cs:533`) ;
- abandonner un déplacement oublie le geste mais ne remet pas l'objet à sa place (`EditorViewportGizmoController.cs:665`).

Ce changement est E3 du plan « RacingGame comme projet de l'éditeur ». Il sert d'abord à éditer les courbes de `add-spline-asset` (E1), dont dépendra la route de RacingGame (G2, `convert-tracks-to-splines`). Le contrat reste générique : rien de propre à RacingGame n'entre dans le moteur ni dans l'éditeur.

Décisions de l'auteur du 2026-12-23 qui cadrent ce changement :

- la courbe est un asset réutilisable, posé dans un monde par un composant ;
- elle porte des points bruts, des canaux nommés et des plages nommées ;
- pendant qu'un point est tiré : aperçu léger ; au relâchement : reconstruction complète.

## What Changes

- **Contrat de poignées** : un fournisseur, associé à un type de composant, donne à la vue des poignées, des lignes et des actions. Ce changement est le propriétaire du contrat (`design.md`, décision 1).
- **Choix et sous-sélection** : un clic sur une poignée la sélectionne. L'entité reste sélectionnée et le composant s'ouvre dans l'inspecteur.
- **Geste** : début, changements, fin. Un geste donne une seule entrée d'annulation. Échap remet exactement l'état de départ.
- **Affichage** : poignées et lignes seulement pour la sélection, jamais pendant Play.
- **Outil de courbe intégré** : déplacer un point, insérer, supprimer, ouvrir ou fermer la courbe, régler les tangentes en Bézier, déplacer les marqueurs.
- **Inspecteur de courbe** : point sélectionné, canaux, plages et marqueurs.
- **Sauvegarde** : l'asset partagé modifié depuis la vue est écrit avec le projet, comme les modes de jeu (ADR-0077).
- **Commandes distantes** : lister, sélectionner, tirer et agir sur les poignées sans souris.
- **Exemple** : un projet `Projects/SplineEditingSample` et un scénario à essayer à la main.

Aucun changement incompatible. Aucun format n'est créé ici : celui de la courbe appartient à E1.

### Hors périmètre

- Les types de courbe, leur calcul, leur format et leurs notifications : E1.
- Le chargement des plugins et leur registre public : E2 (`add-project-plugins`). E2 ne fait qu'enregistrer des fournisseurs.
- La reconstruction de la route, l'aperçu léger lui-même et les décors : G2.
- Les poignées dans l'éditeur d'entité (`.entity`) et dans les aperçus d'assets.
- La sélection de plusieurs poignées, la rotation et l'échelle d'une poignée.
- Les défauts existants du gizmo des entités. Constat fait en lisant le code : un déplacement d'entité abandonné laisse l'entité déplacée sans entrée d'annulation (`EditorViewportGizmoController.cs:337-345`, `:665`). À traiter dans un autre changement.

## Capabilities

### New Capabilities

- `viewport-component-handles` : poignées de composant dans la vue du monde. Couvre le contrat, le choix, le geste, l'annulation, l'affichage, la sauvegarde d'un asset partagé et les commandes distantes.
- `spline-viewport-editing` : édition d'une courbe dans la vue et dans l'inspecteur, bâtie sur la première.

### Modified Capabilities

Aucune. Aucune spec de `openspec/specs/` ne décrit la vue du monde.

## Impact

- **Services d'édition** (`CasaEngine.EditorServices`) : nouveau dossier `ViewportHandles/` avec le contrat public et le registre. Une bibliothèque, donc référençable par un plugin sans dépendre de l'exécutable `CasaEngine.Editor` (`CasaEngine.Editor/CasaEngine.Editor.csproj`, `OutputType` `WinExe`).
- **Éditeur** (`CasaEngine.Editor`) :
  - nouveaux dossiers `ViewportHandles/` et `ViewportHandles/Splines/` ;
  - `Runtime/EditorViewportGizmoController.cs`, `Controls/WorldViewportPanel.cs`, `GameEditor.cs`, `GameEditor.Remote.cs` ;
  - `History/EditorHistoryService.cs` : annulation d'un geste ouvert ;
  - `Remote/` : six commandes ;
  - `Controls/ComponentEditors/` et `Controls/EntityDetailsPanel.cs` : inspecteur de courbe.
- **Runtime** (`CasaEngine`) : aucun fichier.
- **Tests** : `CasaEngine.Tests/Editor/ViewportHandles/`, `CasaEngine.Tests/Editor/Remote/`.
- **Dépendances** : aucune nouvelle bibliothèque.
- **Autres changements** : les lots A à D, E.1 et F.1 n'attendent aucun autre changement. E.2 et E.3 passent après la tâche 4.4 de E2, et tout le lot E avant les tâches 5.1 à 5.5 de E4 (`add-game-lifecycle-and-full-play`), à cause des fichiers communs. F.2 passe avant la tâche 5.6 de E4. Les lots G à I attendent E1.

## Documentation Impact

- **Engine** : aucun. Le guide de la courbe appartient à E1 ; il reçoit seulement un lien vers le guide de l'éditeur.
- **Editor** : nouveau `docs/editor/viewport-component-handles.md` ; mises à jour de `world-editing.md`, `editor-history.md`, `editor-remote-control.md` et de l'index.
- **Architecture** : nouveau `docs/architecture/viewport-component-handles.md` (écrire un fournisseur, cycle d'un geste) ; `remote-control-and-automation.md` ; index.
- **Tutorials** : aucun. Le scénario de l'exemple suffit.
- **ADR** : ADR-0398.
- **Screenshots** : une courbe avec un point sélectionné, et l'inspecteur de courbe.
- **Examples** : `Projects/SplineEditingSample` et son `README.md`.
- **Documentation validation** : `python -I Tools/check_docs.py --strict`, ligne S29 de `docs/documentation-coverage.md`, revue par `doc-verifier`.
