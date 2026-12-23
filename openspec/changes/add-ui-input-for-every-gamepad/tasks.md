# Tasks

## Règle moteur moderne

Toute décision suit cette règle : le jeu et les features s'implémentent comme dans un moteur de jeu moderne (Unity, Unreal, Godot). On ne recrée pas le fonctionnement de la PSX ; on n'ajoute au moteur aucune exception de feature qui ne soit pas « moderne » ; on ne contourne pas les features du moteur dans la DLL gameplay (décision de l'auteur du 2026-12-22).

**Statuts :** ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked. Une tâche = un commit buildable, qui met à jour ce fichier.

**Contrôles communs**, notés « contrôles » : `dotnet build CasaEngine.MonoGame.sln`, `dotnet build CasaEngine.Editor.MonoGame.sln` et les tests ciblés de `CasaEngine.Tests` (règles de sécurité d'`AGENTS.md` §6).

**Accord :** l'auteur a approuvé ce plan le 2026-12-23, avec l'option A pour Q1, Q2 et Q3 de `proposal.md`.

**Place :** après `add-ui-screen-settings-binding`, avant `add-runtime-input-rebinding` ; en dernier si l'accord arrive plus tard.

## 1. Lecture

- [x] ✅ 1.1 Lire et garder la clé de projet `UIGamePads`. Validation : contrôles ; tests d'aller-retour, d'un projet sans la clé, et d'une erreur par règle. Fait le 2026-12-23 : `UIGamePadSelection`, 19 tests (`ProjectSettingsUIGamePadsTests`), dont 4 échouent quand on retire les règles ; tests de `Configuration` verts ; les deux solutions à 0 erreur.
- [x] ✅ 1.2 Lire chaque action sur les manettes choisies : navigation, demi-axes, répétition, `input_commands`, suspension. Écrire l'ADR et sa ligne d'index. Validation : contrôles ; tests des scénarios avec états injectés ; `UINavigationInputTests` sans modification de leurs cas actuels ; aucune allocation par image. Fait le 2026-12-23 : ADR-0404 ; 29 tests (`UINavigationInputGamePadTests`), dont 18 échouent quand on casse la lecture par manette ; `UINavigationInputTests` inchangés et verts ; les deux solutions à 0 erreur. Mesuré : quand rien n'a le focus, la première direction ou validation d'une autre manette que celle de MGUI donne le focus et rien d'autre ; Cancel et les entrées nommées agissent tout de suite. Corrigé après la relecture indépendante : MGUI lit une manette choisie quand la liste laisse la première de côté, sinon celle-ci donnait encore le focus.

## 2. Sample et documentation

- [x] ✅ 2.1 Accepter toutes les manettes dans `Projects/PixelUiSample` ; mettre à jour les documents nommés dans `proposal.md`. Validation : contrôles ; test qui charge le sample ; essai de l'auteur avec deux manettes. Fait le 2026-12-23 : `UIGamePads` à `"All"` dans le sample, documents à jour, liens et en-têtes contrôlés sur les seuls fichiers modifiés (`check-docs.sh` trop lent). Lancé dans le Launcher : le sample s'ouvre ; une copie dont les actions nomment la manette 2 s'ouvre avec la clé et s'arrête sans elle ; `[1, 5]` arrête le chargement avec le message attendu. Essai avec deux vraies manettes : « manettes OK », réponse de l'auteur du 2026-12-23.

## Validation finale (2026-12-23)

- Relecture indépendante : `CONFIRMED` après correction (`ed47047a5`). Reste sans test automatique : le passage de `UIGamePads` par `UIRoot` (vérifié dans le Launcher) et la lecture des vraies manettes.
- Suite complète par groupes sous le chien de garde, sans arrêt : tout est vert sauf `OpenAlCallbackDeviceLossTests.After_the_device_is_lost_game_commands_beyond_the_ring_capacity_do_not_wait_and_the_backend_stays_available` (une commande audio mesurée à 12,02 ms, machine chargée). Ce changement ne touche pas l'audio ; le test passe lancé seul.
- Essai de l'auteur avec deux vraies manettes (2.1) : « manettes OK », le 2026-12-23. Aucune tâche ne reste ouverte.
