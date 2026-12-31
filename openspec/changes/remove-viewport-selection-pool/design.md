# Design

Voir `proposal.md` pour les faits.

## Goals / Non-Goals

**Goals :** aucun travail par événement du monde qui dépende de sa taille ; une seule règle pour savoir ce qui change la sélection ; le même objet choisi qu'avant pour un même clic.

**Non-Goals :** corriger le choix de l'objet (V5 à V10) ; accélérer le clic.

## Decisions

### D1. Les objets sont lus au clic (ADR-0591)

`Gizmo.SelectEntities(Vector2, IEnumerable<ITransformable> candidates, bool add, bool remove)` remplace la version sans objets. Le contrôleur parcourt le monde avec la règle actuelle (`AddSelectableRoots`, gardée : racine de chaque entité et de ses enfants, entités cachées selon le réglage), et y ajoute ce qui est déjà choisi, comme aujourd'hui. La règle du choix, `PickObject`, ne change pas dans ce chantier.

`TransformGizmoComponent` ne garde un adaptateur que pour les objets choisis. Les autres vivent le temps du clic.

*Écarté* : garder la liste et la refaire au clic (option B). C'est le même travail, avec une liste périmée possible. *Écarté* : l'index de visibilité (option E) : il ne connaît pas les lumières, caméras et entités vides enfants.

### D2. Ce qui change la sélection

| Événement | Effet dans le viewport |
|---|---|
| Une entité entre | Aucun |
| Une entité choisie sort, une autre est l'objet principal | Elle seule quitte la sélection |
| L'objet principal sort | La sélection se vide, comme aujourd'hui |
| Le monde est vidé ou remplacé | La sélection se vide |
| L'éditeur redonne l'objet principal déjà tenu | Aucun |
| L'éditeur donne un autre objet | Il remplace tout |

L'**objet principal** est le premier de la sélection, celui que montrent la hiérarchie et l'Inspector. S'il part, tout se vide : ces deux panneaux annoncent déjà « rien » à sa sortie (`EntitiesPanel.cs:411-421`), et choisir le suivant ferait passer l'Inspector par chaque objet d'une suppression multiple.

« Déjà tenu » se teste dans `SetSelectedTransformable` : même objet principal, présent dans la sélection du gizmo. Quand un clic change l'objet principal, le contrôleur le note avant de l'annoncer ; la réponse de l'éditeur est alors un « déjà tenu » et ne réduit rien. La hiérarchie ne peut pas demander « lui seul » pour l'objet déjà choisi : recliquer sa ligne n'envoie rien aujourd'hui (`MGTreeView.NotifyItemSelected`).

Limite : l'éditeur redonne l'entité, puis son composant (`GameEditor.cs:8784-8785`). Si l'objet principal est un sous-composant, la première étape le remplace encore. Une sélection multiple qui commence par un sous-composant est donc réduite après une commande.

### D3. Les poignées de composant

Une poignée remplace l'objet dans le gizmo sans entrer dans la liste (ADR-0398). Rien ne change pour elle. La branche qui la garde lors d'un rafraîchissement (`EditorViewportGizmoController.cs:367-382`) perd seulement la reconstruction.

## Risks / Trade-offs

- **`SetSelectedTransformable` sert partout.** Les tests couvrent chaque ligne du tableau par le vrai panneau et le vrai contrôleur, sans carte graphique, comme le banc de l'audit.
- **Un déplacement en cours** n'est plus annulé quand une entité entre ou qu'une entité non choisie sort. Si une entité choisie sort pendant le geste, il est annulé, comme aujourd'hui : ses positions de départ ne valent plus.
- **Un clic parcourt le monde** : environ 3 ms à 10 000 entités (audit, section 5).

## Preuve

Des comptes, pas du temps : 1 000 entités qui entrent ne font aucun parcours du monde par le viewport ; un clic en fait un. La mesure de l'audit est refaite à la main dans la tâche 2.1 ; attendu : les valeurs « 0 vue » de sa section 3.

## Ordre avec les autres chantiers

- Après `update-hierarchies-row-by-row` : même abonnement de `GameEditor.cs`, même page `world-editing.md`.
- Avant `pick-viewport-entities-precisely` : mêmes fichiers, l'un après l'autre.
- `fix/protect-editor-documents` : `GameEditor.cs` ; déjà fusionné à ce stade. `fix/repair-editor-script-builds` et `repair-world-and-entity-state` : aucun fichier de code commun, seulement l'index des ADR et la table de couverture.
