# Tasks

## Règle moteur moderne

Toute décision suit cette règle : le jeu et les features s'implémentent comme dans un moteur de jeu moderne (Unity, Unreal, Godot). On ne recrée pas le fonctionnement de la PSX ; on n'ajoute au moteur aucune exception de feature qui ne soit pas « moderne » ; on ne contourne pas les features du moteur dans la DLL gameplay (décision de l'auteur du 2026-12-22).

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). **Plan approuvé le 2026-12-23, sous le mandat de l'auteur.**

Tests : ciblés par classe ; tests graphiques en série, sous le verrou commun (AGENTS.md §6).

## 1. Rendu

- [x] ✅ 1.1 Ajouter les deux réglages à `AnimatedSpriteComponent` et les appliquer aux entrées envoyées (design, décisions 1 à 3 et 5). Validation :
  - tests des entrées : identiques avec les valeurs par défaut ; mélange sur les huit chemins de dessin ; `Translucent` sans effet avec une clé de tri ; copie du composant ; aucune allocation ;
  - tests sur carte graphique : couleur attendue en alpha et en additif, objet opaque devant et derrière, ordre des parties en `Planar` et en orienté, vue directionnelle ;
  - contrôle négatif : sans l'application du mélange, ces tests échouent.
  - Fait : 685 tests ciblés sans carte graphique passent, avec ceux de 2.1. Les chemins `Planar` lisent la zone de découpe de la carte graphique : ils sont testés seulement par `AnimatedSpriteBlendingGpuTests`. Sur carte graphique, 67 tests de sprites sur 67 passent (2026-12-23) ; contrôle négatif sans l'application du mélange : 24 échouent, tous dans `AnimatedSpriteBlendingGpuTests`.

## 2. Format et éditeur

- [x] ✅ 2.1 Lire et écrire les deux clés, en partageant la lecture avec le sprite statique, et vérifier l'inspecteur. Validation : aller-retour, défauts non écrits, valeurs refusées, annulation ; tests du sprite statique inchangés ; builds moteur et éditeur ; contrôle négatif.
  - Fait : aller-retour, défauts, refus et annulation testés ; tests du sprite statique inchangés et verts ; deux builds sans erreur. Contrôle négatif : sans l'écriture de `blend_mode` et la lecture de `translucent`, 6 tests échouent.

## 3. Sample et documentation

- [ ] 🧪 3.1 Ajouter à `Projects/OrientedSpriteSample` un sprite animé additif et un en alpha. Validation : test des données, sample lancé et capturé ; 🧪 tant que l'auteur ne l'a pas vu.
  - Fait : `BlendWorldSample.json` montre une figure opaque, une en alpha et une additive autour d'un cube ; test des données vert ; sample lancé et capturé (le sol se voit à travers l'alpha, l'additive éclaire, le cube cache ce qui est derrière lui). **Reste : le regard de l'auteur.**
- [x] ✅ 3.2 Mettre à jour les documents de la section « Documentation Impact » et écrire l'ADR (`Proposed`). Validation : liens contrôlés sur les fichiers touchés. Fait : ADR-0416 ; 553 liens, aucun cassé ; `Tools/check-docs.sh` non lancé, trop lent sur cette machine.

## 4. Intégration

- [ ] ⏳ 4.1 Builds, `openspec validate --all`, relecture par un agent `general-purpose` (modèle opus). La suite complète est lancée une seule fois, sur la branche commune ; la tâche reste 🧪 jusque-là.

## Workflow follow-up

- Recette de l'auteur, puis ADR en `Accepted`.
