# Tasks

## Règle de l'auteur

« Toutes decission doit suivre cette regle : il faut implementer le jeu et les featurs comme si on le faisait dans un moteur de jeu moderne (unity, unreal, godot). On ne recréé pas le fonctionnement de la PSX et on ne rajoutes pas d'exception de feature qui ne sont pas dites 'moderne' dans le moteur et on ne contourne pas le features du moteur dans la DLL gameplay. »

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. Icônes : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Branche `xcasadio/cutscene-animation-tracks`. **Aucun code avant la réponse du coordinateur.**

Builds : `dotnet build CasaEngine.MonoGame.sln -m:4` et `dotnet build CasaEngine.Editor.MonoGame.sln -m:4`. Tests : ciblés par classe ou par dossier. **Pas de suite complète sur cette branche** : elle se fait une seule fois, sur la branche commune (consigne du coordinateur). `Tools/check-docs.sh` est très lent : le contrôle des documents est ciblé, et c'est noté.

## 1. Composant

- [x] ✅ 1.1 Ajouter à `AnimatedSpriteComponent` la lecture avec options (boucle, vitesse, départ) et le compteur de lectures (design, décisions 3 à 5). Validation : tests de chaque option, animation simple et directionnelle, retour aux valeurs par défaut, horloge logique refusée, événements de fin et de tour, 30/60/144, aucune allocation ; tests existants des sprites animés ; build moteur.
- [x] ✅ 1.2 Partager la teinte progressive entre les deux composants (décision 6). Validation : tests existants de `StaticSpriteComponent` inchangés et verts ; mêmes cas sur le sprite animé, en pause et sans animation ; aucune allocation ; build moteur.

## 2. Actions

- [x] ✅ 2.1 Ajouter `PlaySpriteAnimation` : données, type, lecture et écriture, validation, rôles, exécution, refus sur l'horloge avancée par le jeu ; élargir `TintSprite`. Validation : aller-retour, une erreur par champ, fin, prise par une autre lecture, entité retirée, arrêt et remplacement de la cinématique, 30/60/144 ; build moteur.

## 3. Éditeur

- [x] ✅ 3.1 Ajouter l'action aux services d'édition et à la timeline (décision 7). Validation : tests de `CasaEngine.Tests/EditorServices/Cutscenes/` étendus ; build éditeur.

## 4. Sample, documentation et ADR

- [ ] 🧪 4.1 Ajouter à `Projects/OrientedSpriteSample` une cinématique qui enchaîne deux animations d'un personnage à plusieurs directions et une teinte. Validation : test de chargement et de validation des données ; sample lancé une fois. Reste 🧪 tant que l'auteur ne l'a pas vu.
  - Sample lancé le 2026-12-23, vérifié par la session sur dix captures : le personnage lève la lanterne, prend la teinte orange puis redevient blanc. L'œil de l'auteur manque.
- [x] ✅ 4.2 Mettre à jour les documents de la section « Documentation Impact », écrire l'ADR-0477 (`Proposed`) et son index, mettre à jour la ligne S22. Validation : contrôle ciblé des liens et des index.

## 5. Intégration

- [x] ✅ 5.1 Lancer les deux builds, les tests des dossiers touchés et `openspec validate add-cutscene-sprite-animations --strict`, puis envoyer le commit au coordinateur. Validation : sorties notées ici.
  - Builds des deux solutions : 0 erreur. Tests ciblés du 2026-12-24 : filtre « Cutscene » 3161 sur 3165, sprites, animations et pistes 648 sur 652 ; les échecs étaient des attentes de tests fausses, corrigées, puis 246 sur 246 sur les classes concernées. `openspec validate --strict` : valide. Pas de suite complète, pas de `Tools/check-docs.sh` complet : liens contrôlés par un script ciblé.

## Workflow follow-up

- Recette de l'auteur sur le sample et l'éditeur.
- Suite complète sur la branche commune, par le coordinateur.
- Archivage, avec le conflit de specs signalé dans la proposition.
