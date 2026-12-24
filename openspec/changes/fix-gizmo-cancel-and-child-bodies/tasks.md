# Tâches

## 1. Geste du gizmo

- [x] 1.1 ✅ Toute interruption restaure la pose initiale sans entrée ; tests, documentation, ADR-0441. Validation : build des tests et de la solution éditeur, tests `CasaEngine.Tests.Editor.`.

## 2. Descendants

- [x] 2.1 ✅ Les corps et les boîtes des descendants suivent leur parent en aperçu d'édition ; tests. Validation : mêmes builds, tests `Physics`, `Scene` et `Editor`.

## 3. Relecture

- [x] 3.1 ✅ Sortie d'une vue 2D, commande refusée, tests sur plusieurs objets, documentation, ADR renumérotées 0441 et 0442.

## Points ouverts

- Vérification à l'œil dans l'éditeur (aucune fenêtre lancée).
- Corps de `TileMapComponent` (TileMapComponent.cs, `CreateCollisionObject`) et d'`AnimatedSpriteComponent` sous un parent déplacé dans l'éditeur : ils restent à l'ancienne place. Défaut antérieur, non corrigé.
- L'ordre de `GameEditor.SaveCurrentProjectCore` (annulation avant écriture) n'a pas de test : la méthode demande l'éditeur entier.
