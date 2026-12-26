# Design

## Context

Voir la proposition pour les défauts et leur emplacement. Trois mécanismes communs expliquent la forme des correctifs :

- **Historique.** `EditorHistoryStack` numérote les commandes, et `EditorDirtyStateService` compare la révision courante à la révision enregistrée. L'état modifié n'est donc juste que si annuler puis rétablir rend exactement le même document.
- **Écran.** Le panneau d'aperçu tient le document. Tout chemin qui met `_currentDocument` à null perd le travail, puisque l'enregistrement refuse ensuite faute de document.
- **Opérations de fichiers.** `ExecutedContentBrowserCommand.Undo` ignore l'échec, et la pile déplace l'entrée quand même.

## Goals / Non-Goals

**Goals**

- Aucun des gestes décrits ne perd de travail ni n'écrit une valeur fausse sans le dire.
- Chaque correctif a un test qui échoue avant lui, ou une vérification manuelle écrite quand le code ne se teste pas seul.

**Non-Goals**

- Refondre l'historique, le modèle d'écran ou `GameEditor`.
- Fusionner deux versions d'un écran modifié des deux côtés.

## Decisions

### 1. Une valeur nulle veut dire « absente »

Le sérialiseur n'écrit pas une propriété dont `EffectiveSerializedValue` est nulle, dans `ReconcileAttributes` comme dans `SerializeNode`. `UIScreenSemanticSnapshot` l'ignore aussi : après annulation, le document redevient égal à l'original et se réécrit octet pour octet. Une chaîne vide saisie reste écrite.

Écarté : faire retirer la propriété par `SetPropertyCommand.Undo`. Les autres chemins qui posent null resteraient ouverts.

### 2. L'aperçu ne possède pas le sort du document

`LoadDocumentDirectly` garde le document quand la construction de l'aperçu échoue, et affiche l'erreur, comme `RefreshPreviewOnly` le fait déjà. `LoadAsset` garde un document analysé avec succès dont seul l'aperçu échoue. Un document sans racine donne un échec d'enregistrement signalé : `TrySaveDocument` intercepte aussi `InvalidOperationException` de la sérialisation.

### 3. Refus avant la commande

Sur le modèle de `DuplicateNodeCommand.CanDuplicate`, deux règles pures et testables, `AddNodeCommand.CanAdd` et `RemoveNodeCommand.CanRemove`, sont lues avant de construire la commande. Un refus affiche un message et n'ajoute rien à l'historique. Couper refuse **avant** de copier, pour laisser le presse-papiers intact. Le chemin sans pile de commandes de `DeleteSelectedNode` suit la même règle.

Une racine feuille **sélectionnée** garde le comportement actuel : elle est enveloppée dans un `StackPanel`. La décision de l'auteur ne vise que l'absence de sélection.

### 4. Rétablir réinsère les mêmes objets

`UIScreenNodeFactory` sépare créer et insérer. Chaque commande garde le nœud créé, et l'enveloppe éventuelle, puis les remet à leur place à chaque `Execute`. Les identifiants restent stables et les commandes suivantes de la pile retrouvent leurs cibles.

Écarté : chercher les nœuds par identifiant dans chaque commande. Cela toucherait toutes les commandes et demanderait quand même de réutiliser l'identifiant.

### 5. Changement externe d'un écran

- Le panneau reçoit l'état modifié par une fonction fournie par `GameEditor` (`IsScreenDocumentModified`). La règle reste une fonction pure, voisine de `ShouldReload`.
- Non modifié : rechargement comme aujourd'hui, puis historique vidé et document marqué enregistré, comme pour les matériaux (`GameEditor.cs:991-997`).
- Modifié : le document reste, un avertissement est affiché une fois par version externe, et la version externe est retenue comme « non prise ».
- Une lecture qui échoue (fichier en cours d'écriture) garde le document et réessaie au changement suivant.
- Avant d'écrire, l'enregistrement compare les octets du disque à ceux du dernier chargement ou enregistrement, pour le `.xaml` et le `.uiscreen`. S'ils diffèrent, il demande avant d'écrire (décision de l'auteur du 2026-12-23) :
  - Une boîte Oui / Non : « le fichier a changé, l'écraser ? ». Oui écrit la version de l'éditeur. Non garde les modifications et annule la fermeture en cours. Tout enregistrer pose une question par écran en conflit.
  - Sans personne devant l'écran, donc sous automatisation ou pour `project.save` à distance, aucune boîte : l'écran n'est pas écrit et l'appelant reçoit une erreur. `SaveCurrentProjectCore` ignore aujourd'hui le résultat de `SaveDirtyScreenDocuments`, et `project.save` ne regarde que le monde : le refus doit remonter jusqu'à sa réponse.
  - La boîte répond plus tard (`EditorMessageBoxes.AskYesNo`), alors que toute la chaîne d'enregistrement rend un booléen tout de suite. Les conflits sont donc cherchés et les questions posées **avant** de lancer l'enregistrement ; l'action demandée (enregistrer, fermer, quitter, changer de projet) reprend une fois les réponses connues. L'accord vaut pour la version externe vue : si le fichier change encore, la question est reposée.

### 6. Suppr : un appui, une suppression

La décision passe dans `EditorViewportGizmoInput`, sur le modèle de `ReadModeKey(current, previous, isKeyboardFocused, ...)` : nouvel appui, et focus clavier de la vue. `Gizmo.Update` ne lit plus la touche par lui-même. `EntityAssetEditorPanel` utilise le même gizmo ; sa vue montre un monde d'aperçu, où la suppression est désactivée (`AllowDeleteSelection = !HasWorldOverride`) : Suppr n'y supprime aucune entité, avant comme après.

### 7. `GetYawPitchRoll`, inverse exact

Le vecteur rendu garde son ordre (X = lacet, Y = tangage, Z = roulis). Pour tout quaternion unitaire, `CreateFromYawPitchRoll(v.X, v.Y, v.Z)` rend la même rotation, au signe du quaternion près. Au blocage de cardan (tangage ±90°), le roulis vaut 0 et le lacet porte toute la rotation. L'identité rend zéro, donc la ligne Rotation retrouve sa valeur par défaut et son bouton de remise à zéro. API publique : un ADR.

### 8. Révision évincée

`EditorHistoryStack` retient la révision de la dernière commande évincée et la rend quand la pile d'annulation est vide. `Clear` la remet à 0, comme aujourd'hui.

### 9. Enregistrement du monde

`TryPersistWorld` intercepte aussi `IOException` et `UnauthorizedAccessException`, signale le fichier en cause et rend faux : le monde reste modifié, la fermeture en cours s'arrête. L'échec de la disposition des panneaux est signalé sans faire échouer l'enregistrement du monde.

### 10. Restauration sous un nom libre

Décision de l'auteur du 2026-12-23, qui remplace le refus décidé d'abord. Quand le chemin d'origine est occupé (fichier ou dossier), l'élément est restauré sous un nom libre (`a_2.txt`, `dossier_2`), et un message donne l'ancien et le nouveau nom. Rien n'est jamais écrasé. Les chemins d'origine de tous les éléments sont réservés avant de choisir un nom libre. Les entrées de catalogue gardent leur identifiant et désignent le nouveau chemin ; le contenu d'un dossier renommé suit. L'entrée de corbeille retient le chemin réel : rétablir remet à la corbeille cet élément, jamais le fichier qui occupe la place, et une nouvelle annulation reprend le chemin d'origine s'il est libre.

Une suppression et une restauration sont entières ou nulles : si un élément ne se déplace pas ou si le catalogue ne s'écrit pas, les éléments déjà déplacés reviennent. `ExecutedContentBrowserCommand` retient si l'opération est appliquée, car la pile passe l'entrée même après un échec. Le contrat de `EditorHistoryStack` ne change pas. Chaque entrée de corbeille retient si son élément y est : un retour arrière ne remet que les éléments réellement sortis, un élément resté du bon côté n'est pas redéplacé, et un emplacement de corbeille occupé n'est jamais effacé (refus avec message). Le nom libre ignore aussi les chemins que le catalogue retient.

Les autres entrées de l'historique (choix B de l'auteur, 2026-12-23) : `FileOperationService` retient le chemin d'origine trouvé pris par une restauration sous un nom libre. Une entrée dont la dernière exécution est antérieure, et qui déplacerait ou retirerait un élément à ce chemin ou dessous, refuse avec un message et ne touche à rien. Le refus cesse quand l'élément d'origine est revenu à ce chemin, quand l'élément restauré retourne à la corbeille, ou quand le chemin est libre. L'entrée qui restaure et les opérations faites ensuite ne sont pas refusées. Cet état est vidé au changement de projet, avec l'historique. Pas de réécriture des chemins. Un fichier qui prend un chemin libéré, dans l'éditeur ou en dehors, sans restauration sous un nom libre, n'est pas vu.

Exception : un `.uiscreen` restauré par la même annulation qu'un fichier qu'il désigne (`source_xaml_file`, `design_time_data_file`, `resource_files`) suit ce fichier quand il change de nom (accord du coordinateur, déduit de la décision de l'auteur : rien n'est écrasé, les fichiers liés restent cohérents). Seuls ces noms sont réécrits, le reste du `.uiscreen` garde ses octets. La réécriture est défaite avant le retour à la corbeille, qui garde donc les noms d'origine. Si elle échoue, toute la restauration est défaite.

Limite : toute autre référence par nom de fichier continue de désigner le nouveau fichier, y compris un écran et son XAML supprimés par deux opérations distinctes.

### 11. New Project

Le contrôle vient avant `ClearProject()` et avant le `try` qui avale les exceptions hors DEBUG. Il est exposé comme fonction de lecture, pour que le lanceur refuse avant de se fermer et avant l'ajout aux projets récents, et que `QueueProjectCreate` refuse avant de fermer les documents. Le dossier est occupé s'il contient `AssetInfos.json`, `DefaultWorld.world` ou `<Nom>.json`, les trois fichiers que la création réécrit (décision de l'auteur du 2026-12-23). Un dossier qui porte seulement un projet d'un autre nom est accepté.

### 12. Nom d'une texture importée

`CreateUniqueImportedFileName` refuse aussi un candidat dont le `.texture` existe et désigne une autre image, ou a été pris dans le même import. Le nom suivant de la suite existante est alors essayé. Réimporter la même image garde son `.texture`.

Une image déjà à sa place dans le dossier cible n'est jamais renommée : quand le `.texture` de son nom de base désigne une autre image, l'import réutilise un `.texture` catalogué du dossier qui la désigne déjà, sinon seul le `.texture` prend un nom libre. Un `.texture` dont l'image ne se résout pas n'est ni réécrit ni réutilisé.

Une image venue d'ailleurs est d'abord cherchée dans le dossier cible, sous son nom et sous la suite numérotée (`wood_2.png`), taille comparée avant les octets (décision de l'auteur du 2026-12-23). Identique, elle est réutilisée avec le `.texture` qui la désigne, sans le réécrire ; différente, elle prend un nouveau nom et rien n'est écrasé. Les textures cube, sans `.texture`, ne changent pas. Import File sur une image seule suit la même règle (`EditorAssetImportService.FindIdenticalImage`, partagée), pour les deux suites numérotées (`wood_2.png`, `wood (1).png`) ; un message nomme l'image réutilisée, que l'annulation ne retire pas (décision de l'auteur du 2026-12-23).

## Risks / Trade-offs

- [`GameEditor` se teste mal seul] → extraire les règles en fonctions pures (refus, résolution de l'onglet, conflit) ; le reste en vérification manuelle, tâche en 🧪.
- [Valeurs de `GetYawPitchRoll` lues par un jeu externe] → ADR et note de rupture dans le rapport.
- [Avertissements répétés pendant qu'un outil externe réécrit le fichier] → un seul avertissement par version externe.
- [Lignes décalées par `fix/editor-camera-near-plane`] → le changement commence après sa fusion dans `main` ; relire les emplacements cités.
- [La question avant écrasement traverse quatre chemins : enregistrer, fermer, quitter, changer de projet] → une seule règle de recherche des conflits, testée, et chaque chemin vérifié à la main.
- [Une vieille disposition ou un script qui comptait sur Suppr tenue] → aucun usage trouvé dans le dépôt.

## Migration Plan

Aucune donnée à migrer. Chaque tâche est un commit réversible seul, sauf 1.6 et 1.7 qui se suivent. Les écrans déjà enregistrés avec un attribut vide se corrigent à la main.

## Open Questions

Aucune. P1 (avertissement avant écrasement) et P2 (ce qui compte comme un projet) ont été tranchées par l'auteur le 2026-12-23 : décisions 5 et 11.
