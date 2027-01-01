# Tasks

Écrit le 2027-01-01 sur `d7474c7ac`. **En attente de l'accord de l'auteur ; conseil : ne pas commencer maintenant (Q1).** Lire d'abord [design.md](design.md).

Une tâche = un commit atomique et buildable, avec ses tests, ses documents et le statut ici. Icônes : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked. Chaque tâche de code compile les deux solutions. Un test se voit d'abord rouge, puis vert. Tests ciblés seulement.

## 1. Fichier réuni

- [ ] ⏳ 1.1 Écrire et lire le fichier réuni, sans le brancher, et mesurer (S). D1, D4, ADR (numéro à attribuer).
  - Tests : aller-retour, table triée, fichier coupé, version inconnue, mêmes octets deux fois.
  - Validation : mesure écrite ici ; arrêt selon D4.
  - Commit : `feat(assets): add a bundle of small JSON assets`
- [ ] ⏳ 1.2 Lire un asset dans le fichier réuni (S, après 1.1). D2, D3.
  - Tests : tous les assets de RPGDemo chargés des deux façons et comparés ; fichier séparé prioritaire ; sans fichier réuni, rien ne change.
  - Docs : `docs/architecture/assets.md`.
  - Commit : `feat(assets): load assets from the bundle of a published game`
- [ ] ⏳ 1.3 Réunir à la publication (S, après 1.2 et `add-asset-dependency-report`).
  - Tests : un par scénario de la spec ; projet intact ; `Include` respecté.
  - Docs : `publishing-a-game.md`, `game-publishing.md`.
  - Commit : `feat(publishing): bundle the small assets of a game`

## 2. Essai joué par l'agent

- [ ] ⏳ 2.1 Publier une copie de RPGDemo avant et après (S). Lancer le jeu publié, changer de monde, captures identiques, nombre de fichiers, taille et temps de chargement des mondes.
  - Commit : `docs(publishing): record the trial of the asset bundle`

## Points ouverts

- Q1, dans [design.md](design.md).
