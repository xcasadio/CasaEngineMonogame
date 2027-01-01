# Tasks

Écrit le 2027-01-01 sur `d7474c7ac`. **Reporté par l'auteur le 2027-01-01 : ne rien commencer.** Relance : un jeu a de grandes textures 3D hors des `.glb` (« Points ouverts »). Lire d'abord [design.md](design.md).

Une tâche = un commit atomique et buildable, avec ses tests, ses documents et le statut ici. Icônes : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked. Chaque tâche compile les deux solutions. Un test se voit d'abord rouge, puis vert. Tests ciblés seulement ; tests graphiques en série.

## 1. Moteur et publication

- [ ] ⏳ 1.1 Lire une image DDS simple (S). D4. En-tête partagé avec les cubemaps, qui ne changent pas.
  - Tests : BC1, BC3, tous les niveaux, fichier coupé, cubemap refusé, perte de la carte graphique ; tests des cubemaps verts sans être modifiés.
  - Docs : `texture-mipmaps.md`, `docs/architecture/assets.md`.
  - Commit : `feat(assets): load block-compressed DDS textures with their mipmaps`
- [ ] ⏳ 1.2 Ajouter la clé `compression` (S). D1, ADR (numéro à attribuer). Lecture et écriture ensemble, sinon l'éditeur l'effacerait.
  - Tests : ancien fichier identique, aller-retour, valeur inconnue, mipmaps présents.
  - Docs : `texture-mipmaps.md`.
  - Commit : `feat(assets): let a texture asset ask for compression`
- [ ] ⏳ 1.3 Compresser à la publication (M, après 1.1 et 1.2). D2, D3, D5.
  - Tests : un par scénario de la spec ; projet intact ; mêmes octets deux fois ; le jeu publié ne contient pas l'encodeur.
  - Validation : durée par image mesurée ; un projet de `Projects/` publié sur une copie, avec une texture 3D compressée.
  - Docs : `publishing-a-game.md`, `game-publishing.md`.
  - Commit : `feat(publishing): compress the textures that ask for it`

## 2. Éditeur

- [ ] ⏳ 2.1 Régler les mipmaps et la compression dans l'Inspector (S, après 1.2).
  - Tests : modifier, annuler, enregistrer, rouvrir.
  - Docs : `asset-documents.md` et sa capture.
  - Commit : `feat(editor): edit the mipmaps and compression of a texture`
- [ ] ⏳ 2.2 Montrer l'image compressée et les deux tailles (S, après 1.3 et 2.1). D6.
  - Tests : aucun fichier écrit, textures d'aperçu libérées, avertissement pour une carte de normales.
  - Docs : `asset-documents.md` et sa capture.
  - Commit : `feat(editor): preview a compressed texture`

## 3. Essai joué par l'agent

- [ ] ⏳ 3.1 Sur une copie d'un sample 3D : compresser une texture, publier, lancer le jeu publié (S, après 2.2). Captures avant et après, de près et de loin, avec la mémoire vidéo et le temps de chargement. L'auteur juge sur les captures.
  - Commit : `docs(assets): record the trial of compressed textures`

## Points ouverts

Réponses de l'auteur, 2027-01-01, aux questions Q1 à Q3 de [design.md](design.md) : **pas maintenant**. Aucun jeu n'a de grandes textures 3D hors des `.glb` : l'étape 7 attend.

**Condition de relance** : un jeu a de grandes textures 3D hors des `.glb`. Q1 (BCnEncoder.Net) et Q3 (clé `compression`) sont alors à reposer : elles n'ont pas de réponse.
