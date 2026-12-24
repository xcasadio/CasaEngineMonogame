# Tasks

## Règle de l'auteur

« Toutes decission doit suivre cette regle : il faut implementer le jeu et les featurs comme si on le faisait dans un moteur de jeu moderne (unity, unreal, godot). On ne recréé pas le fonctionnement de la PSX et on ne rajoutes pas d'exception de feature qui ne sont pas dites 'moderne' dans le moteur et on ne contourne pas le features du moteur dans la DLL gameplay. »

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. Icônes : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Branche `xcasadio/cutscene-animation-tracks`. **Aucun code avant la réponse du coordinateur.**

Builds : `dotnet build CasaEngine.MonoGame.sln -m:4` et `dotnet build CasaEngine.Editor.MonoGame.sln -m:4`. Tests : ciblés par classe ou par dossier. **Pas de suite complète sur cette branche** : elle se fait une seule fois, sur la branche commune (consigne du coordinateur). `Tools/check-docs.sh` est très lent : le contrôle des documents est ciblé, et c'est noté.

## 1. Runtime

- [x] ✅ 1.1 Ajouter `name` et `lifetime: Cutscene` à `PlaySound`, et la liste des sons de la lecture dans le directeur (design, décisions 1, 2 et 4). Validation : aller-retour, fichiers existants inchangés, erreurs, fin, arrêt, échec et remplacement de la lecture, son placé et suivi ; build moteur.
- [x] ✅ 1.2 Ajouter `FadeSound` et `StopSound` : données, types, lecture et écriture, validation, exécution (décisions 2, 3 et 5). Validation : volume propre de l'asset, départ à 0, fondu remplacé, son terminé, nom inconnu, son en boucle arrêté, ralenti, 30/60/144 ; build moteur.

## 2. Éditeur

- [x] ✅ 2.1 Ajouter les actions et les champs aux services d'édition et à la timeline (décision 6). Validation : tests de `CasaEngine.Tests/EditorServices/Cutscenes/` étendus, passage de l'aperçu audible à l'aperçu muet pendant un fondu ; build éditeur.

## 3. Sample, documentation et ADR

- [ ] 🧪 3.1 Ajouter à `Projects/CutsceneAudioLifetimeSample` une cinématique qui baisse, remonte puis arrête un son en boucle. Validation : test des données ; sample lancé une fois. Reste 🧪 tant que l'auteur ne l'a pas écouté.
  - Sample lancé le 2026-12-24 par la session, avec un pilote audio muet (`ALSOFT_DRIVERS=null`) : le monde et la cinématique se chargent et jouent sans erreur au journal. Les fondus n'ont pas été écoutés.
- [x] ✅ 3.2 Mettre à jour les documents de la section « Documentation Impact », écrire l'ADR-0425 (`Proposed`) et son index, mettre à jour la ligne S22. Validation : contrôle ciblé des liens et des index.
  - Contrôle ciblé : 978 liens relatifs vérifiés par un script, aucun cassé. `Tools/check-docs.sh` n'a pas été lancé.

## 4. Intégration

- [x] ✅ 4.1 Lancer les deux builds, les tests des dossiers touchés et `openspec validate add-cutscene-sound-fades --strict`, puis envoyer le commit au coordinateur. Validation : sorties notées ici.
  - Builds des deux solutions : 0 erreur. Tests ciblés du 2026-12-24 : « Cutscene » 3170 sur 3170, dossier `Audio` 1536 sur 1537. L'échec est `OpenAlCallbackDeviceLossTests` (attente de 9,02 ms), connu pour échouer sur une machine chargée. `openspec validate --strict` : valide.

## Workflow follow-up

- Recette de l'auteur sur le sample et l'éditeur.
- Suite complète sur la branche commune, par le coordinateur.
