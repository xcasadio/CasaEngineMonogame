# Tasks

> **Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

Plan écrit le 2026-12-31, à la suite de `sort-blended-sprites-with-translucent-meshes`. L'auteur a accepté le plan et répondu oui à P1, P2 et P3 le 2026-12-31 (`design.md`, « Open Questions »). Branche `feat/particle-draw-order`, partie de `7488816f8`. Un commit par tâche, qui contient la mise à jour de ce fichier.

Builds : `dotnet build CasaEngine.MonoGame.sln`, et `dotnet build CasaEngine.Editor.MonoGame.sln` pour 1.6. Tests graphiques en série.

## 1. Runtime et éditeur

- [x] ✅ 1.1 (moyenne) Garder les paquets par groupe dans `ParticleRendererComponent` : un groupe par système, traînée, faisceau ou appel public ; tri dans le groupe ; groupes dessinés à la place actuelle, dans l'ordre de leur rang ; soumissions mises de côté comprises. Cette tâche change déjà l'image entre deux effets : ils ne s'entrelacent plus et leurs files ne les classent plus. Validation : tests d'ordre sans carte graphique, écrits d'abord ; image d'un système seul comparée au pixel près ; tests des particules, des traînées et des faisceaux verts.
- [x] ✅ 1.2 (petite) Envoyer les quads sur la carte une fois par vue, dans un tampon dynamique, et dessiner par plages d'indices (`design.md`, § 4). Aucune image ne change. Validation : tests des particules, des traînées et des faisceaux verts, images comparées au pixel près ; aucune allocation par image ; temps du § 8 sans maillage alterné, avant et après. **Résultat :** sommets envoyés une fois par vue, indices fixes. Sans maillage alterné, temps processeur médian de l'ancien moteur, puis du nouveau (tâches 1.1 à 1.6 comprises) : 1 système de 2 000 particules, 2,4 ms puis 1,8 ms ; 50 de 100, 17,8 ms puis 0,8 ms ; 200 de 20, 10,6 ms puis 0,4 ms. Un appel de dessin et aucune allocation, avant comme après. Conditions du banc en 1.7.
- [x] ✅ 1.3 (moyenne) Inscrire les groupes dans la file translucide de la vue et les fusionner avec les maillages et les sprites ; laisser à leur place les groupes plus proches que tout le reste. Validation : tests graphiques écrits d'abord, rouges pour « fumée derrière un sprite mélangé » ; les trois genres alternés ; film ; voile ; deux résolutions ; centre non fini ; tests des ADR-0570 et 0571 verts.
- [x] ✅ 1.4 (petite) Ajouter `draw_order` à `ParticleSystemComponent` : lecture, copie, rang. Validation : tests du composant et du format, fichier sans la clé compris.
- [x] ✅ 1.5 (petite) Ajouter `draw_order` à un effet visuel, avec la version suivante du format, et le donner à ses particules, traînées et faisceaux. Validation : tests du format, version antérieure comprise ; test graphique d'une aura autour d'un modèle translucide animé, sur plusieurs images. **Résultat :** version 16 du format `.vfx`.
- [x] ✅ 1.6 (petite) Écrire `draw_order` dans l'éditeur, pour le composant et pour l'effet visuel : inspecteur, enregistrement, annulation. Validation : tests de l'éditeur, aller-retour d'un monde et d'un `.vfx`, build de l'éditeur.
- [x] ✅ 1.7 (petite) Couvrir les voisins (`HideParticles`, `HideTransparent`, `LinearHdr`, image capturée par un effet, particules en maillage) et mesurer le coût du § 8. Validation : ces tests, les groupes `Particles`, `Effects` et `Rendering`, chiffres notés ici. **Résultat :** temps processeur du dépôt des paquets et du dessin de la vue, attente de la carte exclue ; Release, 160 images mesurées par scène, 4 tours alternés, profondeurs mélangées ; médiane des tours, avant puis après. 50 systèmes de 100 particules avec 50 maillages alternés : 18,4 ms et 51 appels, puis 1,1 ms et 100 appels. 200 de 20 avec 200 maillages : 10,9 ms et 201 appels, puis 1,5 ms et 400 appels. 50 de 100 avec 50 maillages et 50 sprites : 15,8 ms et 101 appels, puis 1,2 ms et 150 appels. Aucune allocation nouvelle : les 3 600 et 14 400 octets par image de ces scènes viennent de leurs maillages et sont les mêmes avant et après. L'ancien temps venait surtout du tri par insertion de toute la vue, sur une liste mélangée : un jeu qui dépose ses effets presque dans l'ordre y gagne moins.

## 2. Démo

- [x] ✅ 2.1 (petite) Ajouter une fumée à `TranslucentDrawOrderDemo`, derrière puis devant le sprite mélangé. Validation : captures aux deux instants ; captures avant et après des contenus du § 7, les neuf effets composés compris. Reste 🧪 jusqu'à la recette de l'auteur. **Résultat :** une fumée croise un sprite mélangé et une plaque translucide. Devant, l'image est la même au pixel près qu'avec l'ancien moteur ; derrière, le sprite et la plaque la couvrent. Effets d'exemple, image par image : 31 systèmes seuls identiques ; 24 effets composés comparés, dont 18 identiques. `CameraFrame` et `MeshMotion` changent parce qu'un voile ou une carte plus proche couvre les particules (`draw_order` 1 y rend l'image d'avant, au pixel près) ; `RenderClockImpact`, `ParticleContacts`, `SkinWalkSparks` et `ParticleSpawnFrames` parce que leurs émetteurs ont `sort_mode` `None`, la valeur par défaut : leurs systèmes se dessinaient dans l'ordre de soumission, ils se dessinent maintenant du plus loin au plus proche (au plus 5 pixels et 2/255 pour les deux derniers, additifs). `AttachPointSpark` n'a pas pu être joué hors de sa démo. Attend la recette de l'auteur. **Recette acceptée par l'auteur le 2027-01-01.**

## 3. Documentation

- [x] ✅ 3.1 (petite) Mettre à jour les pages de « Documentation Impact » et le suivi ; retirer la limite « une fumée derrière un sprite mélangé s'affiche devant ». Validation : `python -I Tools/check_docs.py --strict`, `openspec validate sort-particle-effects-with-translucent-objects --strict`.

## 4. Intégration

- [x] ✅ 4.1 Relecture indépendante, les deux builds, puis la suite complète par `Tools/test-resources/run-test-groups.sh`. Validation : résultats notés ici. **Résultat :** les deux solutions compilent sans erreur. Suite complète par groupes : 23 155 tests réussis après la fusion de `9be6164be`, puis 23 569 après celle de `c5570e411`, aucun échec, un test ignoré par `origin/main` lui-même. Après la fusion de `533b96177`, qui ne change aucun code du moteur, les douze groupes concernés sont repassés : 16 382 tests réussis. Commits 1.1 à 1.7 compilés et testés un par un. Relecture indépendante faite, retours au § 5. Après les corrections, les deux solutions et les tests recompilés sans erreur, et les douze groupes concernés repassés : 16 648 tests réussis, aucun échec, le même test ignoré.

## 5. Retours de la relecture

Relecture indépendante du 2026-12-31 : approuvée avec réserves, aucun défaut dans le tri, le tampon ni le format.

- [x] ✅ 5.1 (petite) R1. Corriger la cause du changement de `RenderClockImpact` et de `ParticleContacts` : ce n'est pas la fin d'un entrelacement, c'est l'ordre de soumission remplacé par la distance. Écrire ce cas au § 7 de `design.md` et dans l'ADR-0590, avec la limite entre deux éléments d'un même `.vfx`. Validation : `check_docs.py --strict`, `openspec validate --strict`.
- [x] ✅ 5.2 (petite) R2. Donner `draw_order` 1 à l'exemple `MeshMotion`, et dire dans `particles.md` qu'une seule mort peut déplacer le centre d'un effet. Validation : l'image de l'ancien moteur, au pixel près, à chaque pas ; tests du format. **Résultat :** 30 images sur 30 identiques à celles de l'ancien moteur. Sans `draw_order`, 14 images diffèrent, de la 7 à la 24 (148 pixels sur la 24), et plus aucune à partir de la 25 : c'est le saut.
- [x] ✅ 5.3 (petite) R3. Prouver sur la carte que les trois composants (système, traînée, faisceau) donnent leur `draw_order` au rendu. Validation : le test est rouge si l'un d'eux ouvre son groupe à 0. **Résultat :** avec `OpenGroup(0)` remis dans les trois composants, les trois cas sont rouges.
- [x] ✅ 5.4 (petite) R4. Doubler la taille du tampon des quads quand il grandit, comme celui des sprites, et corriger son commentaire. Validation : test de croissance, rouge avant. **Résultat :** un quad de plus que la taille double le tampon, et les vues suivantes gardent le même.
- [x] ✅ 5.5 (petite) R5. Tester deux vues opposées, et dire ce qu'est devenu le tour 2 du banc. Validation : ce test. **Résultat :** deux vues opposées, dessinées dans les deux ordres, quatre fois : chacune trie de son côté. Le tour 2 du banc avait été écarté par le script, parce qu'un autre processus de test tournait à ce moment ; les médianes sont celles des tours 1, 3, 4 et 5.

## Suites (hors de ce plan)

- Priorité par élément d'un `.vfx`, pour ordonner deux éléments de particules entre eux (écartée au § 2 de `design.md`).
- Film dessiné comme une image opaque qui teste et écrit la profondeur : lève la limite du § 5.
- Regroupement de tri d'entités ou d'effets visuels composés (P1).
- `draw_order` sur les composants de maillage, et sur les maillages d'un effet visuel.
- Clé de tri d'un `DepthSortable2DComponent` lue par un effet, pour le placer dans une couche 2D.

## Points ouverts

Aucun. P1, P2 et P3 ont leur réponse (`design.md`, « Open Questions »).
