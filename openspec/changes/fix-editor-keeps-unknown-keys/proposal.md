# Proposal

## Why

Un enregistrement de l'éditeur ne relit rien du fichier qu'il remplace : il écrit ce que le modèle en mémoire sait écrire. Tout ce que le chargeur n'a pas compris disparaît du fichier, sans message. Une clé écrite par une version plus récente du moteur, par un outil, ou lue par le code d'un jeu, est perdue au premier Ctrl+S.

### Faits vérifiés par des essais

Essais du 2026-12-25 sur `56f758009`, par les vrais chargeurs et les vrais sérialiseurs, en mémoire, sur 2 164 fichiers de 18 formats (dépôt et projets qui utilisent le moteur). Une clé inconnue a été ajoutée à chaque objet JSON de chaque fichier.

| Ce qui est dans le fichier | Ce que devient la donnée aujourd'hui |
|---|---|
| Clé inconnue à la racine, dans un objet ou dans un élément de liste | **Perdue, sans message, dans les 18 formats** : monde, entité et composants, effet visuel, particules, écran (`.uiscreen`), cutscene, matériau, texture, modèle statique, sprite, animation 2D, son, mixeur, tuiles (deux formats), spline, mode de jeu, touches. |
| Clé inconnue du catalogue (`AssetInfos.json`) ou du fichier de projet | **Perdue** (`EditorAssetCatalogService.cs:78-96`, `ProjectSettingsHelper.cs:190-305`). |
| Composant dont le type est introuvable | **Gardé en entier** (`UnresolvedComponent`, ADR-0119), y compris dans une copie. |
| Script de gameplay dont la classe est introuvable, ou pas encore créé | **Gardé** (`EditorEntityJsonSerializer.AddGameplayProxyState`). |
| Script créé : clé inconnue, ou clé qu'il lit et n'écrit pas | **Perdue** : seule la sortie de `Save` du script est écrite. |
| Composant d'un jeu avec son propre `Load` : clé lue, sans `[SerializedProperty]` | **Perdue** : aucun point d'écriture n'existe pour elle. |
| Clé `updates_enabled` d'une entité | Lue par le moteur (`Entity.cs:1561`), jamais écrite : **perdue**. |
| Valeur connue mais refusée | Le plus souvent le fichier ne s'ouvre pas, donc rien n'est perdu. Sinon elle est remplacée par une autre sans message : 129 endroits pour les effets visuels, 35 pour les entités, 23 pour les écrans, 22 pour les mondes, 10 pour les sons, 10 pour les mixeurs. |
| Action de cutscene de type inconnu, valeur mal lue d'une cutscene | L'enregistrement est refusé (`CutsceneSaveGuard`, ADR-0134) ; une clé inconnue y est pourtant effacée sans message. |

Des clés gardées aujourd'hui le sont par des solutions séparées : `TypedDataAssetSerializer.ApplyEdits` (ADR-0388), `UIScreenWorldAttachmentFileWriter` (ADR-0435), le XAML des écrans, `CameraTrackAssetJsonWriter`. Aucune ne sert aux autres formats. Les formats `.skeleton`, `.skeletonAnim` et `.model` n'ont pas d'exemple dans l'ensemble essayé : leur perte est déduite du même chemin d'écriture, pas mesurée.

### Ce que font les moteurs modernes

Pages officielles lues le 2026-12-25 :

- **Unity** garde les données d'une référence dont le *type* manque : « Unity replaces the instance with null, but the serialized information is preserved » ([SerializeReference](https://docs.unity3d.com/ScriptReference/SerializeReference.html)). Renommer un champ demande un attribut pour ne pas perdre sa valeur ([FormerlySerializedAs](https://docs.unity3d.com/ScriptReference/Serialization.FormerlySerializedAsAttribute.html)). Champ inconnu d'une classe connue : non vérifié.
- **Godot** garde les données d'un nœud ou d'une ressource dont le *type* manque ([MissingNode](https://docs.godotengine.org/en/stable/classes/class_missingnode.html), [MissingResource](https://docs.godotengine.org/en/stable/classes/class_missingresource.html)). Propriété inconnue d'un nœud connu : non vérifié.
- **Unreal** documente l'inverse pour un *champ* retiré : il est ignoré au chargement et absent du fichier enregistré ensuite ([Versioning of Assets and Packages](https://dev.epicgames.com/documentation/en-us/unreal-engine/versioning-of-assets-and-packages-in-unreal-engine)).

Garder les données d'un type absent est donc l'usage d'au moins deux moteurs, et CasaEngine le fait déjà. Garder une clé inconnue d'un type connu va plus loin que ce que leurs pages promettent. C'est un choix, justifié ici par des fichiers en texte, modifiés aussi par des outils et par plusieurs versions du moteur, et déjà pris par l'ADR-0388 et l'ADR-0435.

## What Changes

**Un enregistrement garde, à sa place, ce que l'éditeur n'a pas compris. Quand il ne peut pas, il le dit avant d'écrire.**

- L'écriture partagée compare trois versions : le fichier sur le disque, ce qu'un enregistrement en ferait sans aucune modification, et ce que l'éditeur veut écrire. La différence entre les deux premières est exactement ce que l'éditeur ne comprend pas.
- Ce qui n'est pas compris est reporté dans le document écrit. Ce que l'auteur a changé ou effacé dans l'éditeur l'emporte toujours.
- Une valeur connue que le chargeur a refusée ou réécrite garde son texte tant que personne ne la change dans l'éditeur.
- Une clé retirée exprès ou un ancien nom converti ne revient pas (petite table de noms).
- Une clé qu'un script ou un composant de jeu lit sans l'écrire est gardée, et l'éditeur l'annonce.
- Quand une donnée ne peut pas être gardée (type d'un élément changé, éléments impossibles à distinguer), une question Oui / Non la nomme avant l'écriture. Sans personne devant l'écran, l'enregistrement est refusé avec une erreur.
- Un test général échoue pour tout format, composant, action de cutscene ou élément d'effet qui perdrait une clé.

**Règle moderne** : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

**Équivalent moderne** : la conservation des données d'un type absent (Unity, Godot), étendue aux clés inconnues. L'écart est assumé et décrit ci-dessus.

### Preuve de faisabilité

Un prototype jetable, non committé, a appliqué cette règle aux mêmes fichiers :

- 20 872 clés inconnues ajoutées, 20 872 retrouvées après l'enregistrement, à la même place ;
- aucun fichier où une donnée gardée change ce que le moteur relit ;
- 4 128 modifications simulées de listes (effacer, déplacer, modifier, ajouter, modifier et effacer) : 3 869 justes, 259 annoncées comme impossibles à garder, 0 perte silencieuse, 0 donnée rendue au mauvais élément ;
- quelques millisecondes par fichier en général, 344 ms au pire (premier fichier, compilation du code comprise) ; 248 ms pour un catalogue de 12 000 entrées.

### Hors périmètre

- Le jeu : aucun chargeur du runtime ne garde de donnée inconnue, et rien ne change à l'exécution.
- Le XAML des écrans, les `.typeddata` et les `.cameraTrack`, qui gardent déjà leurs données.
- Les fichiers propres à l'éditeur (préférences, disposition, `.casaeditor/`) et les réglages d'affichage écrits par le jeu.
- Les commentaires JSON : aucun des fichiers essayés n'en a. Ils restent perdus ; un message du journal le dit.
- Une commande qui nettoie les clés gardées devenues inutiles. Elles se retirent à la main.
- Le drapeau « désactivée » d'une entité, qu'aucune clé ne porte.

## Capabilities

### New Capabilities

- `editor-save-fidelity`: ce qu'un enregistrement de l'éditeur garde, annonce ou refuse quand le fichier contient des données qu'il ne connaît pas.

### Modified Capabilities

Aucune. `editor-documents`, créée par `fix-editor-data-loss`, traite de l'état modifié et des échecs de fichier ; elle ne change pas.

## Impact

- **Services d'édition** : `EditorAssetWriterService`, `EditorAssetJsonSerializer` (l'aiguillage devient une table de formats), `EditorEntityJsonSerializer`, `EditorWorldWriter`, `EditorEntityWriter`, `EditorAssetCatalogService`, `CutsceneSaveGuard` ; un nouveau module de fusion sans interface.
- **Éditeur** : `EditorWorldOperations` (copies), `ReloadedWorldKeeper`, la demande d'enregistrement de `GameEditor`, `GameEditor.Remote.cs`.
- **Runtime** : `ProjectSettingsHelper` seulement, dont la lecture et l'écriture sont séparées de leurs effets, sans changement de comportement.
- **Formats** : aucun nouveau champ. Un fichier sans donnée inconnue ni valeur réécrite reste identique, octet pour octet, à celui d'aujourd'hui : 2 091 des 2 164 fichiers essayés. Les 73 autres gardent en plus une valeur par défaut écrite explicitement, ou une valeur que l'éditeur réécrivait (question Q1 de `design.md`).
- **Pilotage à distance** : `project.save` et les commandes d'enregistrement répondent une erreur quand un document n'a pas été écrit.
- **Taille** : L. 16 tâches, un commit chacune.

## Documentation Impact

- **Engine** : `world-and-entities.md` (données enregistrées, clés gardées, clé `updates_enabled` ; la ligne 283 dit à tort que les entités enfants ne sont pas enregistrées, alors que `EditorEntityJsonSerializer.SaveEntity` les écrit), `scripting-and-coroutines.md` si le guide décrit `Save` d'un script.
- **Editor** : `cutscene-editor.md` (forme canonique, « load loss », limites), `world-editing.md`, `world-and-entities-editor.md`, `scripting-and-coroutines-editor.md`, `asset-documents.md`, `assets-editor.md`, `particles-editor.md`, `ui-screens-editor.md`, `editor-remote-control.md`.
- **Architecture** : `assets.md` (écriture partagée, table des formats), `cutscenes.md` (refus d'enregistrer).
- **Tutorials** : aucun attendu ; à relire dans la tâche 6.1.
- **ADR** : ADR-0465, `Proposed`. Il remplace deux points de l'ADR-0134 et une conséquence de l'ADR-0404, et généralise l'ADR-0388.
- **Screenshots** : la question avant l'enregistrement, à prendre dans la tâche 5.1.
- **Examples** : aucun.
- **Documentation validation** : contrôles de `Tools/check-docs.sh --strict` à chaque tâche qui touche un document.
