# Tasks

## Règle de l'auteur

« Toutes decission doit suivre cette regle : il faut implementer le jeu et les featurs comme si on le faisait dans un moteur de jeu moderne (unity, unreal, godot). On ne recréé pas le fonctionnement de la PSX et on ne rajoutes pas d'exception de feature qui ne sont pas dites 'moderne' dans le moteur et on ne contourne pas le features du moteur dans la DLL gameplay. »

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. Icônes : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Branche `xcasadio/cutscene-animation-tracks`. **Aucun code avant la réponse du coordinateur.**

Builds : `dotnet build CasaEngine.MonoGame.sln -m:4` et `dotnet build CasaEngine.Editor.MonoGame.sln -m:4`. Tests : ciblés par classe ou par dossier. **Pas de suite complète sur cette branche** : elle se fait une seule fois, sur la branche commune (consigne du coordinateur). `Tools/check-docs.sh` est très lent : le contrôle des documents est ciblé, et c'est noté.

## 1. Asset

- [x] ✅ 1.1 Créer l'asset `.transformtrack`, son chargeur et son échantillonnage (design, décisions 1 et 2). Validation : un test par erreur, valeurs avant, entre et après les clés, saut, arc le plus court, canaux inégaux, reprise après un saut en arrière, aucune allocation, mesure sur 5 000 clés ; build moteur.

## 2. Action

- [x] ✅ 2.1 Ajouter `PlayTransformTrack` : données, type, lecture et écriture, validation, rôles, et pose par le directeur (décisions 3 à 6). Validation : aller-retour et erreurs ; pose locale et relative, référence tournée et mobile ; arrêt, échec, remplacement, entité ou référence retirée, asset rendu dans chaque cas ; 30/60/144 et horloge avancée par le jeu ; aucune allocation ; build moteur.

## 3. Éditeur

- [x] ✅ 3.1 Ajouter l'action aux services d'édition, au choix d'asset et à la timeline (décision 7). Validation : tests de `CasaEngine.Tests/EditorServices/Cutscenes/` étendus ; build éditeur.

## 4. Sample, documentation et ADR

- [ ] 🧪 4.1 Compléter la cinématique de `Projects/OrientedSpriteSample` : un personnage suit une piste relative à une entité du décor, avec un saut et une échelle animée. Validation : test des données ; sample lancé une fois. Reste 🧪 tant que l'auteur ne l'a pas vu.
  - Sample lancé le 2026-12-23, vérifié par la session sur dix captures : le personnage suit la piste autour de la boîte, rétrécit, puis saute à son départ. L'œil de l'auteur manque.
- [x] ✅ 4.2 Écrire `docs/engine/transform-tracks.md` avec les mesures, mettre à jour les autres documents de la section « Documentation Impact », écrire l'ADR-0478 (`Proposed`) et les index. Validation : contrôle ciblé des liens et des index.
  - Contrôle ciblé : 957 liens relatifs vérifiés par un script, aucun cassé. `Tools/check-docs.sh` n'a pas été lancé.

## 5. Intégration

- [x] ✅ 5.1 Lancer les deux builds, les tests des dossiers touchés et `openspec validate add-cutscene-transform-tracks --strict`, puis envoyer le commit au coordinateur. Validation : sorties notées ici.
  - Builds des deux solutions : 0 erreur. Tests ciblés du 2026-12-24 : filtre « Cutscene » 3161 sur 3165, sprites, animations et pistes 648 sur 652 ; les échecs étaient des attentes de tests fausses, corrigées, puis 246 sur 246 sur les classes concernées. `openspec validate --strict` : valide.
  - Mesure en Debug, machine chargée, 5 000 clés par canal (446 Kio) : 31 ms et 51 ms pour deux chargements, 0,67 µs par échantillon, aucune allocation. Le chargement dépasse une image à 60 images par seconde (16,7 ms) : signalé au coordinateur.

## Workflow follow-up

- Recette de l'auteur sur le sample et l'éditeur.
- Suite complète sur la branche commune, par le coordinateur.
- Archivage, avec le conflit de specs signalé dans la proposition.
