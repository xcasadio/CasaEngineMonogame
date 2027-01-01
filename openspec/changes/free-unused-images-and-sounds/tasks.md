# Tasks

Écrit le 2027-01-01 sur `d7474c7ac`. **Tâches 1.1 et 1.2 demandées ; tâche 1.3 non retenue** (réponses de l'auteur du 2027-01-01, « Points ouverts »). Lire d'abord [design.md](design.md).

Une tâche = un commit atomique et buildable, avec ses tests, ses documents et le statut ici. Icônes : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked. Chaque tâche compile les deux solutions. Un test se voit d'abord rouge, puis vert. Tests ciblés seulement, selon `AGENTS.md` §6.

## 1. Mémoire

- [x] ✅ 1.1 Libérer l'image en double (S). D1. **Un seul commit, aucune décision : peut partir tout de suite.**
  - Tests : dans `TextureAssetMipmapsGpuTests`, image absente du cache après le chargement, image partagée gardée, perte de la carte graphique.
  - Docs : `docs/engine/texture-mipmaps.md`.
  - Commit : `perf(assets): free the source image of a mipmapped texture at once`
  - Mémoire vidéo réservée par texture, lue au pilote après un `Present` (programme jetable)  : le chargement réserve autant avant qu’après (10 035 Ko en 1024 × 1024, 37 273 Ko en 2048 × 2048), car l’image n’est détruite qu’au `Present` suivant. Après lui, autant de nouvelles images de la même taille demandaient 4 096 et 16 384 Ko chacune avant (l’image était gardée), 0 Ko après (sa place est réutilisée). Deux passes, chiffres identiques.
- [x] ✅ 1.2 Libérer les sons par monde (S). D2, ADR-0634.
  - Fichiers : fournisseur de sons, `AudioService.cs`, `GameManager.cs`.
  - Tests : un par scénario de la spec ; voix en pause ; monde endormi puis repris ; les deux backends, sans carte son.
  - Essai de l'agent : `AudioDemo`, puis RPGDemo sur une copie avec trois changements de monde ; journal et nombre de sons gardés relevés à chaque changement, captures des écrans.
  - Docs : `audio-system.md`, `docs/architecture/audio.md`, commentaire périmé du fournisseur.
  - Commit : `perf(audio): free the sounds a whole world did not use`
  - Fait : tests rouges puis verts ; cycle automatique des démos (148 visites, `AudioDemo` comprise, 297 étapes, 0 erreur) ; capture d’`AudioDemo` ; programme jetable sur le backend MonoGame réel (10 changements : un son joué une fois est gardé au premier, libéré au deuxième, une boucle en cours n’est jamais coupée).
  - Essai de RPGDemo, sur une copie, joué par clics rejoués (`input.replay`) le 2027-01-01, avec trois sons et une musique ajoutés à la copie : titre, carte, « Game Over », titre, carte. La musique joue à travers les trois changements sans être relancée, et chaque son rejoué repart. Sons gardés avant puis après chaque changement : 2 puis 2, 3 puis 2, 3 puis 2 ; le son commun n’est lu qu’une fois, les sons propres à un monde sont relus au retour. La mémoire du processus de l’éditeur (468 à 525 Mo, dont 63 à 80 Mo gérés) varie trop pour isoler des sons de 1 875 Ko : elle ne prouve rien.
- [ ] ⏳ 1.3 **Non retenue (réponse de l'auteur, 2027-01-01) : ne pas faire.** Garder le JSON des entités (S). D3, ADR (numéro à attribuer).
  - Tests : deux apparitions, une lecture ; fichier modifié relu ; JSON inchangé après `Load` pour chaque composant du moteur ; état d'un script non partagé.
  - Validation : mesure avant et après, par un programme jetable sous `E:\temp-ai`, chiffres dans ce fichier.
  - Docs : `docs/engine/assets.md`, `docs/architecture/assets.md`.
  - Commit : `perf(world): keep the parsed file of a spawned entity`

## Points ouverts

Aucun point ouvert. Réponses de l'auteur, 2027-01-01 :

- Libérer les sons qu'un monde entier n'a pas utilisés : **oui** (D2, tâche 1.2).
- Garder en mémoire le fichier des entités (Q1) : **non** (tâche 1.3 écartée ; une apparition ne coûte que 0,15 à 0,23 ms).
