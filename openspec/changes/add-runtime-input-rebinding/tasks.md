# Tasks

## Règle moteur moderne

Toute décision suit cette règle : le jeu et les features s'implémentent comme dans un moteur de jeu moderne (Unity, Unreal, Godot). On ne recrée pas le fonctionnement de la PSX ; on n'ajoute au moteur aucune exception de feature qui ne soit pas « moderne » ; on ne contourne pas les features du moteur dans la DLL gameplay (décision de l'auteur du 2026-12-22).

**Statuts :** ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked. Une tâche = un commit buildable, qui met à jour ce fichier.

**Contrôles communs**, notés « contrôles » : `dotnet build CasaEngine.MonoGame.sln`, `dotnet build CasaEngine.Editor.MonoGame.sln` et `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.

**Accord de l'auteur, 2026-12-23** : plan approuvé, avec l'option recommandée pour chaque question (Q1 : A, Q2 : A).

## 1. Touches par joueur

- [x] ✅ 1.1 Ajouter la clé de projet `PlayerInputMapping`, la copie par joueur et la lecture par `PlayerInput`. Validation : contrôles ; tests des scénarios « Touches de jeu par joueur », et `PlayerInputTests` sans modification.
  - **Fait le 2026-12-23.** `PlayerInputMappings` (dans `InputComponent`) tient une copie par joueur, de 1 à 4 ; `PlayerInput` la lit avant la liste partagée. Précisions apportées au plan : l'éditeur charge les copies au début d'une session Play et les oublie à la fin, sinon un jeu qui nomme cette clé ne marcherait pas en Play ; l'avertissement d'une action présente dans les deux listes sort aussi quand du code l'ajoute après le démarrage. Limite gardée : les touches de clavier d'une action valent pour tous les joueurs, comme avant (le clavier est hors périmètre). Validation : `CasaEngine.Tests` et l'éditeur construits sans erreur ; 278 tests ciblés réussis (dossier `Input`, réglages de projet, session Play), `PlayerInputTests` non modifié ; contrôle négatif : toutes les copies sur la manette 1 et sans avertissement, 8 tests échouent. Les deux solutions entières et la suite complète sont pour la fin du changement.

## 2. Échange et enregistrement

- [x] ✅ 2.1 Ajouter le type de réglage `input_bindings` : déclaration, échange, bouton tenu, retour aux défauts. Validation : contrôles ; tests des scénarios correspondants ; aucune allocation à la lecture d'une action.
  - **Fait le 2026-12-23**, après la fusion de `xcasadio/options-engine-plans` (`0874741b0`). `UserSettingsService.SwapButtons` et `GetButton`, `PlayerButtonBindings` pour les boutons actifs ; `Reset` rend ceux de l'asset. Précisions apportées au plan : une déclaration demande au moins deux actions, refuse un axe et un bouton combiné, et refuse une action déjà réglée par un autre réglage du même joueur ; le bouton encore tenu est ignoré jusqu'à son relâchement, mais une touche de clavier de la même action agit toujours. `PlayerInput.GetButtonState` crée un objet à chaque appel depuis l'origine : trois lectures sans allocation s'ajoutent, `IsActionPressed`, `IsActionJustPressed` et `GetActionValue`. Le fichier ne garde pas encore les boutons (2.2). Validation : `CasaEngine.Tests` et l'éditeur construits sans erreur ; 309 tests ciblés réussis ; contrôle négatif : sans l'attente du relâchement et sans le contrôle de doublon, les tests correspondants échouent.
- [x] ✅ 2.2 Enregistrer et recharger les différences, avec le contrôle de permutation. Écrire l'ADR et sa ligne d'index. Validation : contrôles ; tests : relance, doublon, action inconnue, défauts changés.
  - **Fait le 2026-12-23.** ADR-0398. Forme dans le fichier : `"input.player1": { "buttons": { "Attack": "B", "Guard": "A" }, "defaults": { "Attack": "A", "Guard": "B", "Jump": "X" } }` ; rien n'est écrit quand le joueur a les boutons de l'asset. Précision apportée au plan : le choix est d'abord comparé aux défauts écrits dans le fichier (sinon refus du fichier entier, action inconnue comprise), puis à ceux de l'asset (sinon retour aux nouveaux défauts et une ligne de journal). Validation : `CasaEngine.Tests` et l'éditeur construits sans erreur ; 314 tests ciblés réussis, dont relance, doublon, action inconnue, défauts changés et action retirée ; contrôle négatif : sans le contrôle de permutation, les tests correspondants échouent.

## 3. Écran

- [x] ✅ 3.1 Lire, écrire et vérifier `input_binding_rows` ; prendre, échanger, abandonner. Validation : contrôles ; tests d'aller-retour, d'une erreur par règle, et des scénarios de l'écran ; test que l'interface garde ses touches.
  - **Fait le 2026-12-23**, après la fusion de `8b2cda3df`. `ScreenInputBindingRows`, `UIScreenAsset.InputBindingRows` et l'écriture par l'éditeur. Précisions apportées au plan : les lignes ont tous les boutons du réglage, une fois chacun ; chaque image est cherchée au chargement, sinon une image absente ne se verrait qu'après un échange ; la boucle du focus (`focus_wrap`) saute aussi la ligne prise ; le focus donné par une ligne ne lance pas `move_command` ; un clic sur la ligne prise ne fait rien ; une ligne n'est pas prise si aucune autre ne peut recevoir le focus ; après un échange, le focus reste sur la ligne validée. Validation : `CasaEngine.Tests` et l'éditeur construits sans erreur ; 771 tests ciblés réussis (écrans, format `.uiscreen`, réglages de touches), dont une erreur par règle, l'aller-retour et l'interface qui garde ses boutons avec le même fichier ; contrôle négatif : sans le saut de la ligne prise, sans la boucle refaite, sans l'arrêt de `cancel_command` et sans l'exception de `move_command`, les tests correspondants échouent.
- [ ] ⏳ 3.2 Ajouter les animations de l'échange. Validation : contrôles ; même résultat à 30 et à 60 images/s.

## 4. Sample et documentation

- [ ] ⚠️ 4.1 Ajouter un écran de touches à `Projects/PixelUiSample`, avec retour aux défauts. Validation : contrôles ; test qui charge le sample ; essai de l'auteur à la manette (🧪 jusque-là). **Bloquée** : 2.2, 3.2.
- [ ] ⚠️ 4.2 Mettre à jour `docs/engine/player-input.md`, `docs/engine/user-settings.md` et `docs/engine/data-driven-screens.md`. Validation : relecture contre le code. **Bloquée** : 4.1.
  - **Avancé le 2026-12-23**, sans attendre 4.1 : `docs/engine/player-input.md` et `docs/engine/user-settings.md` décrivent les tâches 1.1 à 2.2, avec `docs/engine/input.md`, `docs/architecture/input.md` et la ligne S04 du suivi. Restent : `docs/engine/data-driven-screens.md` (`input_binding_rows`), l'exemple du sample et la relecture indépendante.
