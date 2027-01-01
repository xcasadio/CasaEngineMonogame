# Tasks

Écrit le 2027-01-01 sur `d7474c7ac`. **Reporté par l'auteur le 2027-01-01 : ne rien commencer.** Relance : la première publication d'un gros jeu (« Points ouverts »). Lire d'abord [design.md](design.md).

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

Réponse de l'auteur, 2027-01-01, à Q1 de [design.md](design.md) : **d'accord pour attendre la première publication d'un gros jeu, mais c'est à noter**.

**Condition de relance** : la première publication d'un gros jeu. La tâche 1.1 mesure alors, et D4 décide sur le nombre de fichiers.

Noté ici, hors de ce changement : à la même date, l'auteur a dit **oui au tri du catalogue dans l'éditeur** (défaut P13 de l'audit), fait à part.
