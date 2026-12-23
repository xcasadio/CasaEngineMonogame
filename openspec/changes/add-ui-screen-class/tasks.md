# Tasks

## Règle moteur moderne

Toute décision suit cette règle : le jeu et les features s'implémentent comme dans un moteur de jeu moderne (Unity, Unreal, Godot). On ne recrée pas le fonctionnement de la PSX ; on n'ajoute au moteur aucune exception de feature qui ne soit pas « moderne » ; on ne contourne pas les features du moteur dans la DLL gameplay (décision de l'auteur du 2026-12-22).

**Statuts :** ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked. Une tâche = un commit buildable, message en anglais, qui met à jour ce fichier.

**Contrôles communs**, notés « contrôles » : les deux solutions construites, puis les tests ciblés par `--filter`. La suite complète se fait sur la branche commune (décision du coordinateur, 2026-12-23).

**Accord, 2026-12-23** : plan approuvé par le coordinateur, sous le mandat VS de l'auteur, avec un ajout : `PlayAnimation` et `StopAnimation`, et un test à deux joueurs.

## 1. Runtime

- [x] ✅ 1.1 Lire et écrire `screen_class_name`, et créer l'écran avec sa classe par les quatre chemins d'ouverture. Écrire l'ADR. Validation : contrôles ; tests d'aller-retour, d'un fichier sans le champ, des deux erreurs, de la réservation rendue, et de chaque chemin avec une DLL compilée par `ScriptAssemblyCompiler`. Commit : `feat(ui): let a data-driven screen name its game class`.
  - **Fait le 2026-12-23.** `DataDrivenScreen.Create` ; ADR-0426, numéro provisoire donné par le coordinateur, statut Proposed. Les quatre chemins passent par `GameManager.CreateDataDrivenScreen` : lu dans le code ; les tests appellent la création elle-même, sans partie lancée.
- [x] ✅ 1.2 Ajouter les membres de la décision 4. Validation : contrôles ; un test par scénario de la spec ; un test où la classe étend `Update`, lit `Game` pour deux joueurs et change deux contrôles dans la même image ; tests d'écrans existants inchangés et verts. Commit : `feat(ui): give a screen class its parameters, commands and animations`.
  - **Fait le 2026-12-23.** `OnLoaded`, `OnCommand`, `GetParameter`, `SetDefaultFocus`, `TryRunCommand`, `PlayAnimation`, `StopAnimation` et `Game`. Vérifié par la session : les deux solutions construites, 0 erreur ; tests ciblés des écrans, scripts et cutscenes réussis. Non vu dans un jeu lancé.

## 2. Éditeur

- [ ] 🧪 2.1 Prouver l'aperçu sans exécution, l'enregistrement qui garde le champ, et le déchargement de la DLL après la fermeture d'un écran. Validation : contrôles ; un test pour chacun. Commit : `test(editor): keep the class of a screen out of the editor`.
  - **Écrit le 2026-12-23.** L'aperçu est prouvé ; l'enregistrement l'est par les tests de 1.1. Le test de déchargement après un écran ouvert puis fermé est ignoré ici : il demande le commit MGUI `4ec6616d`. Vérifié par la session dans un clone temporaire avec ce commit : 4 tests réussis sur 4. Reste à retirer le `Skip` quand le sous-module contient ce commit (prévu sur la branche commune).

## 3. Documentation

- [x] ✅ 3.1 Mettre à jour les documents de « Documentation Impact » et la ligne S24, d'après le diff réel. Validation : relecture contre le code, contrôle ciblé des liens, `openspec validate add-ui-screen-class --strict`. Commit : `docs(ui): document the class of a screen`.
  - **Fait le 2026-12-23.** Relu contre le code ; liens et en-têtes contrôlés par un script ciblé, `Tools/check-docs.sh` non lancé (très lent). Pas de relecture par un autre agent.

## Points ouverts

- **Dépendance MGUI.** La DLL du jeu ne se décharge après un écran fermé qu'avec le commit MGUI `4ec6616d` (branche `fix/collectible-assembly-retention`). Voir la tâche 2.1.
