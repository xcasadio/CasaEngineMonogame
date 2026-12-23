# Tasks

## Règle moteur moderne

Toute décision suit cette règle : le jeu et les features s'implémentent comme dans un moteur de jeu moderne (Unity, Unreal, Godot). On ne recrée pas le fonctionnement de la PSX ; on n'ajoute au moteur aucune exception de feature qui ne soit pas « moderne » ; on ne contourne pas les features du moteur dans la DLL gameplay (décision de l'auteur du 2026-12-22).

**Statuts :** ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked. Une tâche = un commit buildable, qui met à jour ce fichier.

**Contrôles communs**, notés « contrôles » : `dotnet build CasaEngine.MonoGame.sln`, `dotnet build CasaEngine.Editor.MonoGame.sln` et `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.

**Accord de l'auteur, 2026-12-23** : plan approuvé, avec l'option recommandée pour chaque question (Q1 : A).

## 1. Mixeur

- [x] ✅ 1.1 Ajouter le mode de sortie à `SoftwareMixer` : commande, moyenne, fondu de 10 ms, place avant le limiteur. Validation : contrôles ; tests hors ligne dans `CasaEngine.Tests/Audio/Software` : canaux identiques, son centré, son d'un côté, stéréo inchangée, même fondu à deux tailles de bloc, aucune allocation.
  - **Fait le 2026-12-23.** `SoftwareMixer.TrySetMonoOutput`, fondu compté en trames de sortie. Validation : les deux solutions sans erreur ; `Audio.Software`, 252 tests réussis dont 8 nouveaux ; contrôle négatif (moyenne faussée et repli placé après le limiteur) : 4 tests échouent comme prévu.

## 2. API

- [x] ✅ 2.1 Ajouter la capacité de backend et `AudioService.OutputMode`, avec le comportement sans mixeur (Q1) et la remise en stéréo à l'ouverture d'un projet. Écrire l'ADR et sa ligne d'index. Validation : contrôles ; tests avec le faux backend, avec et sans la capacité.
  - **Fait le 2026-12-23.** `AudioOutputMode`, `IAudioOutputModeBackend`, `AudioService.OutputMode`, ADR-0405. Validation : les deux solutions sans erreur ; tout `Audio`, un seul échec, `OpenAlCallbackDeviceLossTests` (durée réelle par appel, machine chargée par d'autres sessions ; réussi seul, chemin non touché) ; contrôle négatif (retour en stéréo et renvoi retirés) : 2 tests échouent comme prévu.

## 3. Démo et documentation

- [ ] 🧪 3.1 Ajouter une touche « stéréo / mono » à la démo audio de `CasaEngine.Demos`, et une section à `docs/engine/audio-system.md` (usage, moyenne, limites). Mettre à jour l'index si le résumé change. Validation : contrôles ; écoute par l'auteur (🧪 jusque-là).
  - **Relecture indépendante du 2026-12-23 : CONFIRMED.** Un défaut corrigé : le mono survivait à l'arrêt du Play dans l'éditeur ; `EditorPlaySessionController.StopSession` remet la stéréo (le plan l'avait oublié : décision 6 et spec complétées). Tests ajoutés : arrêt du Play, stéréo par défaut comparée au clip lui-même, comptage des dépassements et mesure de sortie après le repli, capacité absente du backend MonoGame. Documents complétés : ordre du mixage, limites, couverture. Validation : les deux solutions sans erreur ; 26 tests ciblés réussis ; contrôle négatif (retour en stéréo retiré, repli placé après le comptage) : les tests visés échouent. Reste l'écoute de l'auteur.
  - **Code et documentation faits le 2026-12-23, écoute de l'auteur à faire** : démo « Audio demo », touche E, puis B pour les bips gauche et droite. Validation : les deux solutions sans erreur ; 35 tests ciblés réussis ; démo lancée une fois, affichage vérifié sur capture. `Tools/check-docs.sh` remplacé par un contrôle ciblé des fichiers modifiés (script trop lent ici).
