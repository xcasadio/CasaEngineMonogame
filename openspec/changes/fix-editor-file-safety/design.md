## Context

Dix défauts locaux, lus sur `56f758009`. Les faits et les lignes sont dans `proposal.md`.

## Goals / Non-Goals

**Goals:** ne plus écraser, perdre ni toucher le mauvais fichier ; un test rouge avant chaque correctif.

**Non-Goals:** refactor, nouvelle fonction du Content Browser, réparation de données déjà perdues.

## Decisions

### Import

- **S09-D26** : `.tileset` et `.tileMap` prennent un nom libre sur le disque, avec le suffixe `_2` déjà utilisé par `CreateUniqueImportedFileName` (`:1110-1123`). « Libre » se lit sur le disque, pas dans le catalogue : une entrée de catalogue sans fichier est réutilisée avec son identifiant, comme aujourd'hui (`EnsureAssetInfo`, `:1321-1327`).
- **Contenu identique** : le document est comparé à celui du fichier présent et de ses copies numérotées, sans l'identifiant ni le nom, qui diffèrent toujours. S'il est égal, l'asset présent est réutilisé et rien n'est écrit.
- **S09-D27** : l'image intégrée passe par `FindIdenticalImage` (`:1225`), puis par un nom libre. Le cas « image déjà à sa place » reste réservé aux vraies images externes : le test `ContentImport_WhenTheLogicalImagePathIsTheDestinationTexture_OverwritesAStaleFile` doit rester vert. Le `.staticModel` suit la règle du `.tileMap`. Un `.material` existant n'est réutilisé que si le modèle réimporté s'en sert déjà (retour de relecture) ; sinon copie numérotée.
- Autre choix écarté : demander à l'auteur à chaque conflit. Un import de plusieurs fichiers poserait trop de questions.

### Content Browser

- **S31-D24** : `DetailView` choisit la ligne sous le pointeur avant l'ouverture du menu ; hors d'une ligne, le menu du dossier s'ouvre. `GridView` le fait déjà pour ses cartes (`:424-428`). MGUI n'est pas modifié.
- **S31-D5** : en cas d'échec, les déplacements déjà faits sont défaits dans l'ordre inverse et les copies déjà créées sont supprimées, sur le modèle de `PutBackFromTrash` (`:1180`). La copie interrompue est supprimée aussi, mais jamais un chemin qui existait avant l'opération. Ce qui ne peut pas être remis est nommé dans le message.
- **S31-D4** : le cache prévient quand il retire une image ; le panneau vide `item.Thumbnail`, la carte et l'infobulle avant la libération. L'image revient à la prochaine demande.
- **S31-D21** : même condition que le menu (`ContentContextMenu.cs:50`), un dossier sans parent.
- **S31-D9** : un avertissement par chemin et par cause, effacé quand le fichier change. Les vignettes se chargent hors du thread principal : la mémoire des chemins signalés est protégée.
- **S31-D3** : `UIScreenPreviewPanel` garde l'identifiant de catalogue et appelle `OpenAssetFile.TryFollow` avant d'enregistrer et de recharger ; la surveillance du fichier suit le nouveau chemin. Fichier supprimé : l'onglet reste ouvert et l'enregistrement est refusé avec un message.

### Entités

- **S13-D16** : la clé est écrite par son nom, et seulement si la valeur diffère de `RiggedModelDefault`. Un fichier sans ce réglage reste identique à l'octet près.
- **S25-D15** : `[SerializedProperty]` (ADR-0118) pour les propriétés simples ; l'écriture et la lecture existent déjà (`EditorEntityJsonSerializer.cs:352`).

| Composant | Réglages enregistrés |
|---|---|
| `SteeringObstacleComponent` | `Radius` |
| `SteeringWallComponent` | `LocalStart`, `LocalEnd`, `Thickness` |
| `SteeringAgentComponent` | bloc `settings` : les sept valeurs de `SteeringAgentSettings` |
| `NavigationAgentComponent` | `StoppingDistance`, `AutoRequestPathOnUpdate`, bloc `query` (`NavigationQuery` et son `AgentSettings`) |
| `CharacterControllerNavigationDriverComponent` | `AutoSetControlMode`, `ControlMode`, `RestoreControlModeOnComplete` |
| `CharacterControllerSteeringBridgeComponent` | `AutoSetControlMode`, `ControlMode`, `SteeringUsesXYPlane`, `StopWhenIdle`, `MinimumCommandSpeed` |
| `SteeringPhysicsBridgeComponent` | `AutoOrient`, `MinimumFacingSpeed`, `IdleBrakingFactor`, `MinimumLinearSpeed` |

  Les deux blocs ne passent pas par l'attribut, qui n'accepte ni objet ni entier non signé (`SerializedProperties.IsSupportedType`) : `Load` dans le composant, écriture dans `EditorEntityJsonSerializer`. `SteeringAgentComponent.Clone` (`:711-725`) oublie `NeighborhoodParticipationMask` : à copier dans la même tâche, sinon une entité clonée perd la valeur relue.

### Inspecteur (3.3)

- **Mur** : `Vector2` entre dans `EditorPropertyRules.IsSupportedType`. La commande à distance utilise la même règle : `EditorRemoteValidation` (`:349`) et `EditorRemoteWorldModel` (`:162`, `:173`) reçoivent donc le cas `Vector2`, sous la forme `[x, y]`. Tout `Vector2` modifiable d'un autre composant générique apparaît aussi : en faire la liste dans la tâche, et vérifier que chacun est enregistré.
- **Agents** : `SteeringAgentComponent.Settings` et `NavigationAgentComponent.Query` sont des objets. Un éditeur dédié pour chacun, inscrit dans `ComponentEditorRegistry` avant l'entrée générique, sur le modèle des éditeurs voisins. Autre choix écarté : accepter tout objet dans la règle commune, qui ouvrirait des champs non voulus partout.
- **Obstacle** : rien à ajouter, `Radius` est déjà affiché ; 3.2 l'enregistre.
- Chaque champ passe par l'historique de l'éditeur : une modification, une annulation.

### Parallélisme

Trois voies sans fichier de code, de test ni de document commun.

| Voie | Tâches | Fichiers principaux |
|---|---|---|
| A | 1.1, 1.2 | `EditorAssetImportService` |
| B | 2.1 à 2.6 | `ContentBrowserPanel`, `DetailView`, `FileOperationService`, `ThumbnailCache`, `UIScreenPreviewPanel` |
| C | 3.1 à 3.3 | `EditorEntityJsonSerializer`, composants de `AI/Navigation`, `EditorPropertyRules`, `ComponentEditorRegistry` |

`tasks.md` et `docs/documentation-coverage.md` sont écrits par toutes les voies, sur des lignes distinctes.

### Ordre avec les autres changements

| Ici | Ordre | Pourquoi |
|---|---|---|
| tout | avant `fix-runtime-core-audit-majors`, `fix-content-runtime-audit-majors` et `fix-editor-and-ui-audit-majors` | pertes de données d'abord |
| voie A | après `fix-audit-leftovers` 5.1 | mêmes lignes de `docs/documentation-coverage.md` (S09) ; aucun code commun |
| 2.6 | avant `fix-editor-and-ui-audit-majors` 4.3 | `UIScreenPreviewPanel`, `ui-screens-editor.md` |
| 3.3 | jamais en même temps que `fix-editor-and-ui-audit-majors` 4.4 | `editor-remote-control.md` |
| 3.2 | après `remove-unused-ai-code`, avant `fix-editor-and-ui-audit-majors` 6.1 | `ai-navigation.md` des deux dossiers, `SteeringAgentComponent` |

## Risks / Trade-offs

- Un outil qui réimporte dans un dossier non vidé crée des fichiers numérotés → écrit dans le guide. Deux outils de conversion existants ont été lus : ils vident leur dossier de cartes avant l'import.
- Une comparaison trop large réutiliserait un fichier différent → ignorer seulement l'identifiant et le nom ; test avec une seule valeur changée.
- Remettre en place peut échouer aussi → message qui nomme les éléments restés déplacés, jamais de suppression d'un original.
- Les clés de déplacement sont écrites à chaque enregistrement → une différence de texte à la première sauvegarde d'un monde qui a ces composants.

- Accepter `Vector2` montre des champs dans d'autres composants → liste relevée dans 3.3 ; un champ montré mais non enregistré serait une nouvelle perte.

L'ordre commun aux quatre changements est dans `ordre-execution.md`.

## Migration Plan

Aucune donnée à migrer. Chaque tâche est un commit, annulable seul.

## Open Questions

Dans « Points ouverts » de `tasks.md`.
