# Tasks

## Règle moteur moderne

Toute décision suit cette règle : le jeu et les features s'implémentent comme dans un moteur de jeu moderne (Unity, Unreal, Godot). On ne recrée pas le fonctionnement de la PSX ; on n'ajoute au moteur aucune exception de feature qui ne soit pas « moderne » ; on ne contourne pas les features du moteur dans la DLL gameplay (décision de l'auteur du 2026-12-22).

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). **Plan approuvé le 2026-12-23, sous le mandat de l'auteur.**

Tests : ciblés par classe ; tests graphiques en série, sous le verrou commun (AGENTS.md §6).

## 1. Rendu et format

- [x] ✅ 1.1 Ajouter le réglage, le porter jusqu'au dessin, le lire et l'écrire (design, décisions 1 à 4). Validation :
  - tests : groupes de dessin, aller-retour, version 8 seulement avec `Point`, valeurs refusées, refus en mode `Mesh`, aucune allocation ;
  - tests sur carte graphique : blocs unis avec `Point`, dégradé avec `Linear`, deux émetteurs mêlés, retour après un maillage, état restauré ;
  - contrôle négatif : sans le changement de sampler, le test des blocs échoue.
  - Fait : 460 tests de particules sans carte graphique passent ; 30 tests graphiques de particules sur 30 passent, dont 4 nouveaux ; contrôle négatif (sampler toujours lissé) : 3 des 4 échouent, le quatrième contrôle seulement l'état et l'allocation. Aucune des branches récentes n'utilise la version 8 du format.

## 2. Éditeur

- [ ] ⏳ 2.1 Ajouter le réglage à l'éditeur de particules et à son pilotage à distance. Validation : tests du panneau, de l'annulation et de la commande ; build de l'éditeur.

## 3. Démo et documentation

- [ ] ⏳ 3.1 Montrer les deux filtrages dans `ParticleSystemDemo`. Validation : démo lancée et capturée ; 🧪 tant que l'auteur ne l'a pas vue.
- [ ] ⏳ 3.2 Mettre à jour les documents de la section « Documentation Impact » et écrire l'ADR (`Proposed`). Validation : liens contrôlés sur les fichiers touchés.
  - Fait sur la branche commune : ADR-0417 (`Proposed`), écrit d'après `design.md`. Restent les documents.

## 4. Intégration

- [ ] ⏳ 4.1 Builds, `openspec validate --all`, relecture par un agent `general-purpose` (modèle opus). La suite complète est lancée une seule fois, sur la branche commune ; la tâche reste 🧪 jusque-là.

## Workflow follow-up

- Recette de l'auteur, puis ADR en `Accepted`.
