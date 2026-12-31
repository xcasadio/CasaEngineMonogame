# Tasks

> **Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

Plan écrit le 2026-12-31, à la suite de `sort-blended-sprites-with-translucent-meshes`. **Pas de code avant l'accord sur ce plan et les réponses à P1, P2 et P3.** Branche neuve partie de `main` une fois l'ADR-0571 fusionnée. Un commit par tâche, qui contient la mise à jour de ce fichier.

Builds : `dotnet build CasaEngine.MonoGame.sln`, et `dotnet build CasaEngine.Editor.MonoGame.sln` pour 1.4. Tests graphiques en série.

## 1. Runtime et éditeur

- [ ] ⏳ 1.1 (petite) Garder les paquets par groupe dans `ParticleRendererComponent` : un groupe par système, traînée, faisceau ou appel public ; tri dans le groupe ; groupes dessinés à la place actuelle, dans l'ordre de leur rang ; soumissions mises de côté comprises. Validation : tests d'ordre sans carte graphique, écrits d'abord ; image d'un système seul comparée au pixel près ; tests des particules, des traînées et des faisceaux verts.
- [ ] ⏳ 1.2 (moyenne) Inscrire les groupes dans la file translucide de la vue et les fusionner avec les maillages et les sprites ; laisser à leur place les groupes plus proches que tout le reste. Validation : tests graphiques écrits d'abord, rouges pour « fumée derrière un sprite mélangé » ; les trois genres alternés ; film ; deux résolutions ; tests des ADR-0570 et 0571 verts.
- [ ] ⏳ 1.3 (petite) Ajouter `draw_order` à `ParticleSystemComponent` : lecture, copie, rang. **Seulement si P2 est acceptée.** Validation : tests du composant et du format, fichier sans la clé compris.
- [ ] ⏳ 1.4 (petite) Écrire `draw_order` dans l'éditeur : inspecteur, enregistrement, annulation. **Seulement si P2 est acceptée.** Validation : tests de l'éditeur, aller-retour d'un monde, build de l'éditeur.
- [ ] ⏳ 1.5 (petite) Couvrir les voisins (`HideParticles`, `HideTransparent`, `LinearHdr`, image capturée par un effet, particules en maillage) et mesurer le coût du § 8. Validation : ces tests, les groupes `Particles`, `Effects` et `Rendering`, chiffres notés ici.

## 2. Démo

- [ ] ⏳ 2.1 (petite) Ajouter une fumée à `TranslucentDrawOrderDemo`, derrière puis devant le sprite mélangé. Validation : captures aux deux instants ; captures avant et après des contenus du § 7. Reste 🧪 jusqu'à la recette de l'auteur.

## 3. Documentation

- [ ] ⏳ 3.1 (petite) Mettre à jour les pages de « Documentation Impact » et le suivi ; retirer la limite « une fumée derrière un sprite mélangé s'affiche devant ». Validation : `python -I Tools/check_docs.py --strict`, `openspec validate sort-particle-effects-with-translucent-objects --strict`.

## 4. Intégration

- [ ] ⏳ 4.1 Relecture indépendante, les deux builds, puis la suite complète par `Tools/test-resources/run-test-groups.sh`. Validation : résultats notés ici.

## Suites (hors de ce plan)

- Film dessiné comme une image opaque qui teste et écrit la profondeur : lève la limite du § 5.
- Regroupement de tri d'entités ou d'effets visuels composés (P1).
- `draw_order` sur les éléments d'un effet visuel et sur les composants de maillage.

## Points ouverts

- P1, P2 et P3 (`design.md`, « Open Questions »).
