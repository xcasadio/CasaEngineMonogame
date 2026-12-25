# Design

## Context

Voir la proposition pour les faits. Trois points du code donnent la forme de la solution :

- **Une seule écriture.** Tous les documents d'assets passent par `EditorAssetWriterService.SaveDocument`, directement ou par `SaveAsset`. Seuls le catalogue et le fichier de projet écrivent eux-mêmes.
- **Des objets remplacés.** L'annulation des sprites, sons, particules, animations 2D, effets visuels et mixeurs recrée les objets du modèle depuis un instantané JSON. Une donnée attachée à ces objets serait perdue à la première annulation.
- **D'anciens noms encore lus en premier.** `SceneComponent.Load` préfère `coordinates` à `local_transform` (`SceneComponent.cs:1199`), et `EntityReference.Load` préfère `initial_coordinates` (`EntityReference.cs:32`). Recopier simplement tout ce qui manque ramènerait les anciennes positions.

## Goals / Non-Goals

**Goals**

- Aucun enregistrement n'efface une donnée du fichier sans que l'auteur l'ait effacée ou en ait été prévenu avant.
- Un seul chemin pour tous les formats. Un nouveau format ne peut pas l'éviter sans faire échouer un test.
- Aucun coût ni aucune donnée de plus dans le jeu.

**Non-Goals**

- Montrer ou modifier les clés inconnues dans l'inspecteur.
- Fusionner deux versions d'un fichier modifié à la fois dans l'éditeur et en dehors. Pour une clé connue, l'éditeur l'emporte, comme aujourd'hui.

## Decisions

### 1. Fusion à trois versions, au moment d'écrire

| Version | Ce que c'est |
|---|---|
| Fichier | Le JSON lu sur le disque juste avant de l'écraser. |
| Référence | Ce fichier chargé dans un modèle jetable, puis sérialisé : ce qu'écrirait un enregistrement sans modification. |
| Courant | Ce que l'éditeur veut écrire. |

Pour chaque clé d'un objet :

- présente dans le courant : le courant l'emporte (sauf décision 2) ;
- dans la référence mais pas dans le courant : l'auteur l'a effacée ou remise à sa valeur par défaut, elle reste absente ;
- dans le fichier seulement : l'éditeur ne la comprend pas, elle est gardée, après la clé qui la précédait dans le fichier.

Quand rien n'est à garder, le courant est écrit tel quel : mêmes octets qu'aujourd'hui. Quand le fichier n'existe pas, il n'y a pas de fusion. Les imports passent par le même chemin.

Écarté :

- *Garder les clés inconnues dans les objets du modèle.* Elles ne survivent pas à l'annulation, il faudrait toucher des centaines de sites, et le jeu en paierait le coût.
- *Recopier tout ce qui manque, sans référence.* Une valeur remise à zéro par l'auteur reviendrait, et `coordinates` reprendrait la main.
- *Une liste des clés connues par type.* Elle serait à tenir à la main, donc fausse un jour.

### 2. Une valeur connue que le chargeur a réécrite

Si la valeur du fichier et celle de la référence diffèrent, et que l'auteur n'y a pas touché (courant égal à la référence), le texte du fichier reste. S'il l'a changée, sa valeur est écrite.

- Les nombres se comparent en `float`, les textes sans tenir compte de la casse, comme `CutsceneLoadFidelity`.
- Une liste de valeurs simples appartient au sérialiseur : `[r, g, b]` devient `[r, g, b, a]` comme aujourd'hui.
- Un fichier d'une version plus ancienne est d'abord converti par le convertisseur du format. Ses valeurs suivent la nouvelle version ; seules ses clés inconnues sont gardées.
- `id` et `name` à la racine appartiennent au catalogue.

### 3. Noms retirés

Une table dans les services d'édition donne, pour chaque nom, le format, l'objet concerné et la clé qui le remplace. Ces noms ne sont jamais gardés :

- `flow_graph`, qu'aucun code ne lit ;
- `coordinates`, `initial_coordinates`, `game_mode_asset_id`, `hud_classClass`, `rigged_model_asset_id` ;
- les anciens noms des entrées de matériau de `BuiltInMaterialDefinitions.cs`.

Le nom n'est retiré que dans l'objet indiqué : la même clé ailleurs reste une clé inconnue, donc gardée. Retirer une clé d'un format demande désormais une ligne dans cette table.

### 4. Vérification avant d'écrire

Quand la fusion a gardé quelque chose, le document fusionné est rechargé dans un modèle jetable et sérialisé. Le résultat doit être égal à celui du courant. Sinon, une donnée gardée change ce que lit le moteur : elle est traitée comme une perte à annoncer (décision 8), jamais écrite en silence. Dans les essais, aucun des 2 164 fichiers n'est dans ce cas.

### 5. Éléments de liste

Un élément du fichier retrouve le sien dans le courant par, dans cet ordre :

1. son `id` (entités, composants, entrées du catalogue) ;
2. un contenu identique ;
3. sa place entre les mêmes voisins, avec le même `type`.

Ce que cela donne :

| Geste | Résultat |
|---|---|
| Déplacer | Les données suivent l'élément. |
| Modifier | Les données restent. |
| Effacer | Les données partent avec l'élément. Le journal les nomme (question Q2). |
| Annuler l'effacement, même après un enregistrement | Les données reviennent : l'éditeur garde en mémoire, par fichier et jusqu'à la fermeture du projet, ce que ses enregistrements ont retiré. |
| Dupliquer une entité ou un composant | La copie porte les mêmes données. `EditorWorldOperations.DuplicateEntity`, seule opération de copie, note de quel `id` vient chaque nouvel `id`. |
| Dupliquer un élément sans `id` (action, image clé, élément d'effet) | L'original garde ses données, la copie n'en a pas. |
| Changer le `type` d'un élément | Les données ne peuvent pas suivre : annoncé. |
| Éléments identiques pour le moteur, différents dans le fichier, dont le nombre change | Rien ne dit lequel est parti : annoncé. |

### 6. Scripts et composants de jeu

La référence d'un script créé vient d'un script jetable de la même classe : créé, chargé, sérialisé. Sans cela, la référence contiendrait tout l'état du fichier et une clé non écrite passerait pour effacée par l'auteur.

Une clé que le script ou le composant n'écrit pas est gardée, et un avertissement du journal la nomme une fois par session : « le script `X` n'écrit pas `speed` : le fichier garde sa valeur ; une modification faite dans l'éditeur ne sera pas enregistrée ». L'éditeur ne peut pas savoir si le script la lit : le message ne le prétend pas.

Un script dont la création ou le chargement jetable échoue ne donne pas de référence : son état ne peut pas être vérifié et l'enregistrement l'annonce (décision 8). Un script de classe introuvable garde tout son état, comme aujourd'hui.

`updates_enabled` est une clé du moteur, lue et jamais écrite : son sérialiseur l'écrit quand elle est posée.

### 7. Table des formats

L'aiguillage de `EditorAssetJsonSerializer.TrySerialize` devient une table : type du modèle, extension, chargement jetable, sérialisation. Un format ne peut plus déclarer son écriture sans sa lecture. Le chargement jetable n'a ni jeu, ni contenu graphique, ni catalogue à modifier.

Le catalogue et le fichier de projet passent par la même fusion. `ProjectSettingsHelper.Load` a des effets (chargement de la DLL et des plugins) : la lecture des réglages en est séparée. Le catalogue est enregistré souvent : une lecture rapide cherche d'abord s'il contient une clé inconnue, et la fusion n'a lieu que dans ce cas.

### 8. Dire avant d'écrire

L'écriture partagée refuse par défaut une perte qu'elle ne peut pas éviter, par une exception dérivée de `InvalidOperationException`, que les appelants interceptent déjà. Le message donne le fichier, le chemin de l'élément et la clé.

- **Avec une personne** : les pertes sont cherchées avant l'enregistrement et une question Oui / Non les nomme, sur le modèle de `ScreenOverwriteQuestions`. Oui écrit et les perd. Non n'écrit rien et le document reste modifié. L'accord vaut pour les pertes montrées, pas pour d'autres.
- **Sans personne** (automatisation, pilotage à distance) : pas de question, le document n'est pas écrit, l'appelant reçoit l'erreur. `project.save` répond aujourd'hui `saved: true` quand une cutscene n'a pas été enregistrée (D15) : il regarde désormais tous les documents.

### 9. Cutscenes : ce qui change dans l'ADR-0134

| ADR-0134 | Avec ce changement |
|---|---|
| « unknown keys dropped » à l'enregistrement | Gardées. |
| Refus quand une action a un type inconnu | L'action est réécrite telle quelle, donc l'enregistrement est permis (question Q3). La copier reste refusé. |
| Refus sur une valeur mal lue | La valeur garde son texte tant qu'elle n'est pas modifiée. Le message de validation reste. |
| Forme canonique : ordre des clés, valeurs par défaut écrites | Inchangée pour les clés connues. |

### 10. Tests généraux

- **Formats** : pour chaque ligne de la table, un exemple obligatoire ; une clé inconnue à chaque objet ; elle doit survivre à l'enregistrement. Une ligne sans exemple fait échouer le test.
- **Types** : la même chose pour chaque type de composant, d'action de cutscene et d'élément d'effet, trouvés par réflexion ou par leur registre.
- **Écritures directes** : une recherche de `File.Write*` et `File.Create*` dans les sources de l'éditeur, avec la liste des fichiers permis et leur raison. Une nouvelle écriture directe fait échouer le test.

## Risks / Trade-offs

- [Le code d'un jeu s'exécute une fois de plus, dans le script jetable] → il n'est jamais initialisé ni ajouté au monde ; un échec est annoncé, jamais fatal.
- [Les anciennes clés d'un jeu restent dans ses fichiers] → le journal les nomme ; elles se retirent à la main.
- [L'enregistrement est plus lent] → mesuré à quelques millisecondes par fichier ; à mesurer pour `.skeletonAnim`, qui n'était pas dans l'ensemble essayé.
- [Des formats qui se chargent mal sans jeu] → chaque tâche de format le prouve par son test avant d'être activée.
- [Une copie d'action modifiée avant le premier enregistrement] → la copie n'a pas les clés inconnues, l'original les garde : rien ne sort du fichier.

## Migration Plan

Aucune donnée à migrer. Un format profite de la fusion quand sa ligne de table reçoit son chargement jetable. Chaque commit laisse donc un éditeur utilisable, et les formats pas encore traités enregistrent comme aujourd'hui. Annuler un commit rend l'ancien comportement à son format seul.

## Open Questions

- **Q1. Valeurs par défaut et valeurs réécrites.** 73 des 2 164 fichiers essayés n'ont aucune clé inconnue, mais contiennent une valeur par défaut écrite explicitement (`is_visible: true`) ou une valeur que l'éditeur réécrit (`view_distance` 0 devient 999). Aujourd'hui, l'enregistrement les efface ou les change. Avec la règle proposée, elles restent, donc ces fichiers ne s'enregistrent plus exactement comme aujourd'hui. Les distinguer d'une clé inconnue demanderait une liste de clés par type. *Recommandé : accepter.*
- **Q2. Effacer un élément qui porte des données inconnues.** *Recommandé : pas de question, une ligne du journal.* L'auteur a demandé l'effacement, et l'annulation rend tout. Poser la question ferait aussi refuser l'enregistrement après tout effacement fait à distance.
- **Q3. Action de cutscene de type inconnu.** *Recommandé : permettre l'enregistrement*, puisque l'action reste intacte, comme un composant de type inconnu.
