# Proposal

## Why

Un script de gameplay qui lit une clé de son état sans l'écrire dans `Save` perd cette clé au premier enregistrement. L'éditeur crée le script dès l'ouverture du monde, puis n'écrit que la sortie de `Save` (`EditorEntityJsonSerializer.AddGameplayProxyState`). Rien ne le dit.

Une relecture l'a mesuré sur un projet qui utilise le moteur : deux mondes perdent leurs 15 clés de script au premier enregistrement, puis ne se rouvrent plus.

### Faits vérifiés par des essais

Essais du 2026-12-26 sur `79c51372d`, avec un script qui lit `speed` et n'écrit que `id` et `name` :

| Geste | Aujourd'hui | Avec un correctif jetable, retiré ensuite |
|---|---|---|
| Enregistrer un monde ou une entité | `speed` perdue ; la réouverture lève une exception | `speed` gardée ; un second enregistrement donne le même fichier |
| Copier l'entité | `speed` absente de la copie enregistrée | Gardée |
| Jouer dans l'éditeur | La copie de jeu ne s'ouvre pas | Elle s'ouvre avec la bonne valeur |
| Recharger le code | Le monde ne se rouvre pas | Même état qu'avant |
| Enregistrer un monde qui contient une référence d'entité avec ce script | Refusé : « has changes that cannot be saved » | Enregistré |
| Changer la classe du script, puis enregistrer | L'état de l'ancienne classe est écrit sous la nouvelle | Aucun état écrit ; annuler le changement le rend |

Pour les autres clés, les essais sur 2 165 fichiers de 18 formats donnent une seule vraie perte connue, hors assets : `ProjectFileOpened`, dans un fichier de projet d'exemple. Un enregistrement qui efface une clé inconnue n'en dit pourtant rien.

## What Changes

1. **Scripts de monde et d'entité.** Une clé de l'état chargé que `Save` n'écrit pas est gardée dans le fichier. Le journal le dit une fois par session, avec le nom du script et de la clé.
2. **Classe changée.** L'état appartient à la classe qui l'a enregistré. Une autre classe ne le reçoit pas et ne l'écrit pas.
3. **Toutes les autres clés.** Quand une clé inconnue du moteur disparaît à l'enregistrement, une ligne du journal nomme le fichier et la clé. L'enregistrement a lieu comme aujourd'hui : ni question, ni refus, ni fusion.

**Règle moderne** : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

**Équivalent moderne** : dans ces moteurs, un jeu n'écrit pas de code pour que l'éditeur garde les données de ses scripts. Ici, un script sans `Save` ne perd plus son état.

### Hors périmètre

- Garder les clés inconnues ailleurs que dans l'état d'un script.
- `[SerializedProperty]` pour les scripts, comme pour les composants (ADR-0118). C'est la suite naturelle, à planifier à part.
- `project.save` qui répond `saved: true` quand une cutscene n'a pas été enregistrée (D15).
- L'écriture groupée d'une réimportation de modèle (`FileReplacement`).

## Capabilities

### New Capabilities

- `editor-save-fidelity`: ce que l'éditeur garde de l'état d'un script, et ce qu'il dit d'une clé qui disparaît à l'enregistrement.

### Modified Capabilities

Aucune.

## Impact

- **Services d'édition** : `EditorEntityJsonSerializer`, `EditorAssetWriterService`, `EditorAssetCatalogService`, `ProjectSettingsJsonWriter`, et une petite classe pour la ligne du journal.
- **Runtime** : `Entity` et `World` retiennent le nom de la classe à qui appartient l'état, et ne le donnent plus à une autre classe. Rien n'y est enregistré (ADR-0527).
- **Formats** : aucun nouveau champ. Seuls changent les fichiers dont un script perdait des clés, et ceux dont la classe du script a changé.
- **Taille** : S. 3 tâches, un commit chacune.

## Documentation Impact

- **Engine** : `world-and-entities.md` et le guide des scripts, là où ils décrivent l'état enregistré.
- **Editor** : `scripting-and-coroutines-editor.md` (état gardé, classe changée), `asset-documents.md` (ligne du journal).
- **Architecture** : `scripting-and-coroutines.md` (ligne « State »), `assets.md` (écriture partagée).
- **Tutorials** : aucun.
- **ADR** : ADR-0536, `Proposed`.
- **Screenshots** : aucune.
- **Examples** : aucun.
- **Documentation validation** : `python Tools/check_docs.py --strict` à chaque tâche.
