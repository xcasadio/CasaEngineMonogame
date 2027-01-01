# Tâches

## 1. Geste du gizmo

- [x] 1.1 ✅ Toute interruption restaure la pose initiale sans entrée ; tests, documentation, ADR-0441. Validation : build des tests et de la solution éditeur, tests `CasaEngine.Tests.Editor.`.

## 2. Descendants

- [x] 2.1 ✅ Les corps et les boîtes des descendants suivent leur parent en aperçu d'édition ; tests. Validation : mêmes builds, tests `Physics`, `Scene` et `Editor`.

## 3. Relecture

- [x] 3.1 ✅ Sortie d'une vue 2D, commande refusée, tests sur plusieurs objets, documentation, ADR renumérotées 0441 et 0442.

## Validation de l'intégration

Le 2026-12-24, sur `e791015af` (`integration/editor-tiles-2` : `origin/main` `456d9d4e2`, `fix/gizmo-cancel-and-child-bodies` et `fix/tilemap-leftovers`) : les deux solutions et `CasaEngine.Tests.csproj` à 0 erreur ; suite complète par groupes sous le chien de garde, graphiques compris : 18605 tests, 18605 réussis, 0 échec, 0 ignoré ; pic de 18 objets USER et 17 GDI, aucun arrêt. Le script sort en 1 pour le seul groupe `Diagnostics`, qui ne contient aucun test. `openspec validate --all` 38/38, contrôle rapide de documentation sans violation.

Un premier passage sur `fb712de37` avait un échec, `AllocationWindowGuardTests` : une fenêtre zéro allocation de `EditorPreviewDescendantBodyTests` s'ouvrait par une lecture directe du compteur ; corrigé par `67a86f9a0`.

## Points ouverts

- Vérification à l'œil dans l'éditeur (aucune fenêtre lancée).
- Corps de `TileMapComponent` (TileMapComponent.cs, `CreateCollisionObject`) et d'`AnimatedSpriteComponent` sous un parent déplacé dans l'éditeur : ils restent à l'ancienne place. Défaut antérieur, non corrigé.
- L'ordre de `GameEditor.SaveCurrentProjectCore` (annulation avant écriture) n'a pas de test : la méthode demande l'éditeur entier.

## Suivi du 2026-12-31

- L'archivage attend le nouveau gizmo : la vérification à l'œil dans l'éditeur, jamais faite, se fera avec lui. Le changement reste ouvert d'ici là.
