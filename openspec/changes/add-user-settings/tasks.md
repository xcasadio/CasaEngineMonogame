# Tasks

## Règle moteur moderne

Toute décision suit cette règle : le jeu et les features s'implémentent comme dans un moteur de jeu moderne (Unity, Unreal, Godot). On ne recrée pas le fonctionnement de la PSX ; on n'ajoute au moteur aucune exception de feature qui ne soit pas « moderne » ; on ne contourne pas les features du moteur dans la DLL gameplay (décision de l'auteur du 2026-12-22).

**Statuts :** ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked. Une tâche = un commit buildable, qui met à jour ce fichier.

**Contrôles communs**, notés « contrôles » : `dotnet build CasaEngine.MonoGame.sln`, `dotnet build CasaEngine.Editor.MonoGame.sln` et `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.

**Accord de l'auteur, 2026-12-23** : plan approuvé, avec l'option recommandée pour chaque question (Q1 : A, Q2 : A, Q3 : A).

## 1. Déclaration et valeurs

- [x] ✅ 1.1 Lire l'asset `.userSettings` et la clé de projet `UserSettings` ; les écrire côté éditeur sans perte. Validation : contrôles ; tests d'aller-retour, d'un projet sans la clé, et d'une erreur par règle de déclaration.
  - **Fait le 2026-12-23.** Précision apportée au plan : une clé inconnue dans un réglage est refusée, pour qu'une faute de frappe se voie. Le chargeur lève l'erreur au lieu de rendre `null` comme le chargeur générique : sans cela, le message ne nommerait pas le réglage. Validation : les deux solutions sans erreur ; 26 tests ciblés réussis, dont un cas par règle de déclaration.
- [x] ✅ 1.2 Ajouter le service : lire, changer, remettre au défaut, évènement. Validation : contrôles ; tests des scénarios « Valeur active » ; lecture sans allocation.
  - **Fait le 2026-12-23.** `UserSettingsService` et `GameSettings.UserSettings` : `GetValue`/`SetValue` pour tous les types (texte), `GetBoolean`/`SetBoolean`, `Reset`, `ResetAll`, `SettingChanged`. Précision : une nouvelle déclaration oublie les abonnés de l'évènement, qui appartiennent au jeu terminé (Play dans l'éditeur). Validation : les deux solutions sans erreur ; 34 tests ciblés réussis, lecture sans allocation ; contrôle négatif (garde « même valeur » et oubli des abonnés retirés) : les tests visés échouent.

## 2. Fichier

- [x] ✅ 2.1 Rendre le dossier et l'extension de `SaveGameFileStorage` paramétrables, sans changer les parties. Validation : contrôles ; les tests de `CasaEngine.Tests/SaveGames` passent sans modification.
  - **Fait le 2026-12-23.** `UserFileKind` porte le dossier, l'extension et le début des messages ; sans lui, `SaveGameFileStorage` écrit les parties comme avant. Validation : build des tests (moteur et éditeur) sans erreur ; `SaveGames` et `UserSettings`, 400 tests réussis, ceux des parties sans modification ; contrôle négatif (même dossier pour les deux) : un test échoue comme prévu.
- [x] ✅ 2.2 Enregistrer et recharger, avec résultats typés et tout ou rien ; lire au démarrage. Écrire l'ADR et sa ligne d'index. Validation : contrôles ; tests dans un dossier temporaire : absent, illisible, trop grand, valeur non permise, réglage absent, nom inconnu, disque refusé.
  - **Fait le 2026-12-23.** `Save`, `Reload`, lecture au démarrage dans `CasaEngineGame.Initialize`, ADR-0406. Le plan se contredisait sur l'éditeur : décision 7 corrigée et exigence « Jeu lancé dans l'éditeur » ajoutée ; `EditorUserSettingsSession` porte ce cas. Un fichier trop grand donne « invalide ». Validation : les deux solutions sans erreur ; 455 tests ciblés réussis (réglages, parties, Play), dont 18 fichiers abîmés, UTF-8 invalide, trop grand et fichier tenu par un autre programme ; contrôle négatif (valeur refusée remplacée par son défaut, réglages gardés après l'arrêt du Play) : les tests visés échouent.

## 3. Lien avec le moteur

- [x] ✅ 3.1 Ajouter `engine_target` et la cible `audio.output_mode`. Validation : contrôles ; tests au démarrage, au changement et au rechargement. La dépendance attendue était « `add-audio-mono-output` archivé » ; son code est sur cette branche, ce qui suffit.
  - **Fait le 2026-12-23.** `UserSettingTargets` porte la liste fermée ; la cible est servie avant l'évènement. Validation : build des tests sans erreur ; 89 tests ciblés réussis (démarrage, changement, remise au défaut, rechargement, fichier refusé, session de Play) ; contrôle négatif (cible non servie au changement et au rechargement) : les tests visés échouent.

## 4. Sample et documentation

- [x] ✅ 4.1 Déclarer un réglage dans `Projects/PixelUiSample`. Validation : contrôles ; test qui charge le sample ; valeur du fichier écrit à la main retrouvée dans le Launcher.
  - **Fait le 2026-12-23.** `player.userSettings` déclare `audio.output`. Une ligne de journal donne au démarrage l'état du fichier et les valeurs. Validation : build des tests et du Launcher sans erreur ; 95 tests ciblés réussis ; Launcher lancé trois fois : sans fichier (`stereo`), avec un fichier écrit à la main (`mono`), avec un fichier coupé (refusé, `stereo`, le jeu tourne). Le menu qui change ce réglage vient avec `add-ui-screen-settings-binding`.
- [x] ✅ 4.2 Écrire `docs/engine/user-settings.md` (usage, fichier, limites, différence avec les parties et l'affichage) et sa ligne d'index ; mettre à jour `docs/engine/save-games.md` et `docs/engine/audio-system-design-notes.md`. Validation : relecture contre le code.
  - **Fait le 2026-12-23.** Guide écrit d'après le code, avec son index ; pages liées mises à jour (parties, notes audio, fichier de projet, architecture, éditeur, couverture). Validation : relecture contre le code ; liens des fichiers modifiés contrôlés (`Tools/check-docs.sh` est trop lent ici) ; les deux solutions sans erreur.

## Relecture indépendante

Faite le 2026-12-23 sur `5795c1821`. Corrigé : un Play dont le monde ne peut pas être copié laissait les réglages et le mono actifs dans l'éditeur ; une déclaration sans `id` ou `name` valable ne nommait pas son fichier ; le guide disait trop sur les fichiers refusés et ne parlait pas du fichier tenu par un autre programme. Constat écarté : `new ()` dans le fichier du joueur ne fait pas planter le jeu, Newtonsoft lève une `JsonReaderException` déjà traitée ; deux cas de test le gardent. Limites documentées, laissées en l'état : un abonné qui change un autre réglage pendant `Reload` peut le voir annoncé deux fois ; sans dossier `LocalApplicationData`, le jeu s'arrête au démarrage comme pour les parties. Validation : build des tests (moteur et éditeur) sans erreur ; 97 tests ciblés réussis ; contrôles négatifs : les tests visés échouent.
