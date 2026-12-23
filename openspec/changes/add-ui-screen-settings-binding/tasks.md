# Tasks

## Règle moteur moderne

Toute décision suit cette règle : le jeu et les features s'implémentent comme dans un moteur de jeu moderne (Unity, Unreal, Godot). On ne recrée pas le fonctionnement de la PSX ; on n'ajoute au moteur aucune exception de feature qui ne soit pas « moderne » ; on ne contourne pas les features du moteur dans la DLL gameplay (décision de l'auteur du 2026-12-22).

**Statuts :** ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked. Une tâche = un commit buildable, qui met à jour ce fichier.

**Contrôles communs**, notés « contrôles » : `dotnet build CasaEngine.MonoGame.sln`, `dotnet build CasaEngine.Editor.MonoGame.sln` et `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.

**Accord de l'auteur, 2026-12-23** : plan approuvé, avec l'option recommandée pour chaque question (Q1 : A, Q2 : A (plan `add-ui-input-for-every-gamepad`)).

Tout ce changement attend l'archivage de `add-user-settings`.

## 1. Format

- [x] ✅ 1.1 Lire et écrire `selectors`, `remember_state` et les trois actions. Validation : contrôles ; tests d'aller-retour, d'un fichier sans ces champs, et d'une erreur de format par champ.
  - **Fait le 2026-12-23.** `UIScreenSelectorData`, `UIScreenAsset.Settings.cs`, trois types d'action. Précisions : `button` sur une option pour la souris (Q1 : A), `marker` facultatif, et une condition `available_when` inconnue est une erreur. Validation : build des tests (moteur et éditeur) sans erreur ; 135 tests ciblés réussis : aller-retour, fichier sans les champs, 21 erreurs de format.

## 2. Sélecteurs

- [x] ✅ 2.1 Vérifier les sélecteurs au chargement et montrer la valeur par les marqueurs. Validation : contrôles ; un test par règle de la décision 11 ; scénarios « Sélecteur » et « Valeur changée ailleurs ».
  - **Fait le 2026-12-23.** `ScreenSelectors` porte les sélecteurs, `DataDrivenScreen` ne fait que l'appeler. Règles ajoutées aux contrôles : un élément ou un état par sélecteur, un bouton d'option ne lance pas déjà une commande et ne choisit qu'une option, un marqueur ne contient ni sélecteur ni bouton d'option. Validation : build des tests (moteur et éditeur) sans erreur ; 323 tests ciblés réussis (écrans décrits en données) ; contrôle négatif (abonnement gardé, valeur sans option acceptée, marqueur qui perd sa place) : les tests visés échouent.
- [x] ✅ 2.2 Donner gauche et droite au sélecteur qui a le focus, avec boucle, répétition et souris (Q1). Validation : contrôles ; tests avec entrées injectées, dont un écran `vertical` et une attente ; aucune allocation par image.
  - **Fait le 2026-12-23.** `UINavigationInput` reçoit `IsHorizontalCaptured` et `HorizontalStep`, réglés par `UIRoot.RunFrame` d'après l'écran du dessus. Un clic sur le `button` d'une option la choisit à la mise à jour suivante de l'écran, selon les règles d'un clic. Validation : build des tests (moteur et éditeur) sans erreur ; 408 tests ciblés réussis, dont un écran `vertical`, une attente, la répétition et zéro allocation par image ; contrôle négatif (filtre de direction gardé, boucle forcée, clic accepté sous un autre écran) : les tests visés échouent.
- [x] ✅ 2.3 Ajouter `available_when` et la commande par option. Validation : contrôles ; tests avec une manette branchée puis retirée.
  - **Fait le 2026-12-23.** La disponibilité est lue quand le joueur agit, pas à chaque image : décision 6 corrigée. Un clic sur le bouton d'une option non disponible ne fait rien. Validation : build des tests (moteur et éditeur) sans erreur ; 368 tests ciblés réussis, dont une manette branchée puis retirée ; contrôle négatif (disponibilité ignorée au changement, puis à la validation) : les tests visés échouent. La manette simulée ne remplace pas l'essai réel de la tâche 4.1.

## 3. Actions et mémoire

- [x] ✅ 3.1 Exécuter `save_settings`, `reload_settings` et `reset_setting`, avec la commande du résultat. Écrire l'ADR et sa ligne d'index. Validation : contrôles ; un test par résultat, avec un service de réglages de test.
  - **Fait le 2026-12-23.** ADR-0397. La commande du résultat part dans la même image que l'enregistrement ; si elle enregistre à son tour, la suivante attend l'image d'après, pour qu'un écran qui réessaie sans fin ne fige pas le jeu. Contrôles ajoutés : pas de `not_found_command` sur `save_settings` ; pas de commande de résultat après une action qui quitte ou couvre l'écran. `reset_setting` peut précéder une attente. Validation : les deux solutions et les tests construits sans erreur ; 352 tests ciblés réussis (enregistré, fichier tenu par un autre programme, absent, abîmé, valeur refusée) ; contrôle négatif : les tests visés échouent.
- [x] ✅ 3.2 Garder le focus et les états pendant la session. Validation : contrôles ; scénarios « Mémoire d'un écran ».
  - **Fait le 2026-12-23.** `ScreenMemory`, une par jeu, vidée au début d'une session de Play : décision 9 corrigée, car le contrôleur de Play peut finir avant la fermeture des écrans. L'écran retient le dernier élément nommé qui avait le focus, même si un autre écran l'a pris ensuite. Validation : build des tests (moteur et éditeur) sans erreur ; 385 tests ciblés réussis ; contrôles négatifs (focus non retrouvé, focus non suivi, états non rendus, mémoire non vidée) : les tests visés échouent.

## 4. Sample et documentation

- [ ] 🧪 4.1 Faire de l'écran d'options de `Projects/PixelUiSample` un vrai menu : un réglage, un état, enregistrer, recharger, un message d'échec. Validation : contrôles ; test qui charge le sample ; essai de l'auteur au clavier et à la manette (🧪 jusque-là).
  - **Fait le 2026-12-23, essai de l'auteur à faire.** L'écran d'options a un réglage (son), un état (`SHOW`, avec une option qui attend une manette), enregistrer, recharger, remettre au défaut et un message par résultat. Validation : les tests et le Launcher construits sans erreur ; 89 tests ciblés réussis, dont un qui joue les vrais fichiers du sample au clavier ; mise en page vue sur une copie temporaire lancée dans le Launcher. Il reste à essayer au clavier, à la souris et à la manette dans le Launcher, et à écouter le son en mono.
- [x] ✅ 4.2 Compléter `docs/engine/data-driven-screens.md` (champs, actions, erreurs, limites). Validation : relecture contre le code.
  - **Fait le 2026-12-23.** Section « Options menus », actions, erreurs et limites ; pages liées, architecture, index et couverture mis à jour. Validation : relecture contre le code ; liens des fichiers modifiés contrôlés (`Tools/check-docs.sh` est trop lent ici) ; `openspec validate --strict` réussi.

## Relecture indépendante

Faite le 2026-12-23 sur `0faf84b33` : confirmé, avec réserves. Corrigé : le delta de spec oubliait la règle des actions admises avant une attente et la cible de `reset_setting` ; un écran refermé avant l'arrivée du focus perdait la ligne retenue ; un marqueur de `focus_markers` pouvait cacher un sélecteur ; un clic pouvait rester en attente sous un écran modal ; documentation complétée (éditeur, erreurs, limites). Dans le sample, Droite sautait de `RELOAD` à `STEREO` : les colonnes sont alignées. Laissé en l'état : deux entrées pressées dans la même image, par exemple Bas et Droite, suivent l'ordre du mapping, et la direction horizontale peut alors être perdue ou agir sur le nouveau sélecteur. Validation : build des tests (moteur et éditeur) sans erreur ; 393 tests ciblés réussis ; contrôles négatifs : les tests visés échouent.
