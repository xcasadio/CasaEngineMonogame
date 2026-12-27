# Design

## Context

Voir [proposal.md](proposal.md) et l'audit cité. Faits qui guident le travail, lus à `bc04140d8` et relus à `d58f1fe2b` :

- Le bon modèle existe : pour l'`AudioMixerAsset`, le runtime garde les clés et le chargement, et `EditorAudioMixerAssetJsonWriter` écrit dans `EditorServices`.
- `CasaEngine` ouvre déjà ses membres `internal` à `CasaEngine.EditorServices` (`CasaEngine/InternalsVisibleTo.EditorServices.cs`).
- `EditorAssetWriterService.SaveDocument` vide le fichier avant de l'écrire (`File.CreateText`). Le catalogue et `CollisionTriangleMeshWriter` aussi.
- `FileReplacement`, dans `main` avec le réimport, remplace un groupe de fichiers, tout ou rien, et sait l'annuler. Il écrit aussi le catalogue. `ImportSourceStore.Write` a déjà sa propre écriture « à côté, puis échange ».
- Les chantiers fusionnés depuis (réimport, outils de débogage) n'ajoutent au runtime qu'une écriture sur disque, `perf.export`, et aucune fonction qui remplit un `JObject`. L'inspecteur d'entités, `DebugDraw` et les valeurs changées en jeu n'écrivent aucun fichier. Les captures et rapports sont écrits par `CasaEngine.Remote`, hors du runtime (ADR-0504).
- Deux précisions à l'audit, vues en préparant ce plan :
  - **E6** : le document `.texture` de l'import ne perd rien. L'écriture commune n'écrit `generate_mipmaps` que s'il est vrai, et l'import ne l'active jamais. Il reste un doublon, sans perte.
  - **E2** : l'écran a volontairement deux façons de composer son contenu (ADR-0435). Seul l'accès au disque est à réunir.

## Goals / Non-Goals

**Goals :** fichiers identiques avant et après chaque déplacement ; chaque commit compile et se teste seul ; la liste des écarts ne peut que diminuer.

**Non-Goals :** changer un format hors des anciennes clés ; renommer les classes de chargement ; rendre un enregistrement de plusieurs fichiers résistant à une coupure entre deux fichiers.

## Decisions

### D1. Un test garde-fou avec une liste qui diminue

Le test lit l'assembly `CasaEngine` compilée et cherche :

1. les méthodes, privées comprises, dont le nom commence par `Save`, `Write`, `Serialize` ou `ToJson` et dont un paramètre ou le résultat est un `JToken` ou un type dérivé ;
2. les appels, dans le corps des méthodes, aux écritures de `File`, à `Directory.CreateDirectory`, `StreamWriter` et `FileStream` ;
3. après la relecture du 2026-12-26, les méthodes qui remplissent un `JToken` (indexeur, `Add`, `new JProperty`), quel que soit leur nom. Chaque ligne nomme la méthode avec les types de ses paramètres.

Chaque résultat doit être dans l'une de deux listes : **exceptions permanentes**, avec leur raison, ou **écarts restants**, avec la tâche qui les retire. Une ligne sans code correspondant fait échouer le test. Un `FileStream` ouvert en lecture est inscrit comme lecture, par méthode. Le code généré par le compilateur (lambdas, fonctions locales) est rattaché à la méthode qui le contient.

- *Écarté* : la recherche de texte dans les sources, trompée par les commentaires et dépendante du dossier de travail ; un analyseur Roslyn, qui ajoute une dépendance.
- *Limite* : une écriture par une bibliothèque qui écrit elle-même dans un chemin, ou sur un flux déjà ouvert, n'est pas vue.

### D2. Déplacer sans changer le contenu

- L'écriture va dans une classe `<Format>JsonWriter` de `CasaEngine.EditorServices`, dans le dossier du système. Elle est `public` seulement si la fonction d'origine l'était.
- La classe `<Format>JsonSerializer` du runtime garde son nom et ne garde que le chargement.
- Les correspondances utilisées dans les deux sens (noms d'enum, valeurs par défaut, clés partagées) restent dans le runtime, en `internal`. Aucune copie dans l'éditeur.
- Les méthodes d'instance `Save` des réglages d'environnement deviennent des fonctions de l'éditeur qui reçoivent l'objet.
- Preuve : avant le déplacement, un test enregistre un asset qui remplit tous les champs et compare le texte à un fichier de référence. Le même test, inchangé hors nom de classe, passe après. C'est un test de non-changement : il est vert avant et après, puis on le voit rouge en retirant une clé.

### D3. Une petite brique d'écriture sûre, partagée avec `FileReplacement`

`FileReplacement` ne convient pas tel quel à chaque Ctrl+S : il garde dans `.editor-trash/reimport/` l'ancien et le nouveau contenu pour l'annulation, et ces copies s'accumuleraient. On en sort donc la partie utile, « écrire à côté, puis échanger » (`Stage` et `Exchange`), dans une classe interne d'`EditorServices` que `FileReplacement` et `EditorAssetWriterService` utilisent tous deux.

- Le contenu est forcé sur le disque avant l'échange, comme dans `SaveGameFileStorage.cs:217-224`.
- Le suffixe provisoire est commun et finit par `.tmp`, que le Content Browser ignore déjà (`ContentBrowserConfig.ExcludedExtensions`) ; le catalogue l'ignore aussi. Le suffixe actuel de `FileReplacement`, `.reimport-tmp`, n'est pas ignoré.
- `ImportSourceStore.Write` passe par la même brique.
- `EditorCreatedPaths.Write` entoure toujours l'écriture : l'annulation d'un import en dépend.
- `AssetSaved` part après l'échange, donc jamais après un échec.
- Un réimport ne lance pas `AssetSaved` : il recharge en une fois les assets changés, après le dernier fichier (Q10, réponse de l'auteur du 2026-12-26).
- *Écarté* : une seconde brique indépendante, qui ferait deux règles pour un même besoin ; `File.Replace`, qui exige un fichier déjà présent.

### D4. Un seul point d'écriture, plusieurs contenus

`EditorAssetWriterService` reçoit une entrée pour un contenu déjà prêt (octets) à côté de `SaveAsset` et `SaveDocument`. Les écrans, pistes de caméra et matériaux créés à distance y passent. L'écran garde sa composition (ADR-0435). Une création garde sa protection « échoue si le fichier existe déjà ».

### D5. Exceptions et ADR

ADR-0527 fixe la règle et ses six exceptions, remplace ADR-0233 et complète ADR-0044, qui se disait seul chemin d'écriture. Il note aussi les membres publics retirés (2.2, 2.3) et la table des anciens et nouveaux noms. ADR-0528 fixe l'écriture sûre, ADR-0529 les anciennes clés. Les numéros 0524 à 0526 sont pris par d'autres branches.

### D6. Mode de jeu

`EditorAssetJsonSerializer` apprend à écrire `GameplayModeAsset` avec les clés déjà lues, dont `mode_class_name`. La création se fait par clic droit dans un dossier du Content Browser et la classe se choisit dans l'inspecteur du monde (Q6). `PendingGameModeEdits` règle déjà un asset partagé depuis l'inspecteur du monde : le même modèle sert ici.

## Chantiers voisins

Déjà dans `main` à `d58f1fe2b` : `fix/lost-component-settings`, le réimport des modèles, le rechargement en place, le retrait des compilateurs et du dessin groupé, les outils de débogage.

Trois corrections entrent dans `main` avant le code de ce chantier :

| Branche | Fichiers communs | Tâches touchées |
|---|---|---|
| `fix/component-settings-leftovers` | `StaticSpriteComponent`, `SkinnedMeshComponent`, `EditorEntityJsonSerializer`, `ComponentSettingsRoundTripTests` | 2.3 et 6.5 : même composant, et la nouvelle clé `sprite_asset_id` à garder. 4.2 et 4.6 : même sérialiseur. |
| `fix/reimport-backup-cleanup` | `FileReplacement`, `ModelReimport`, `GameEditor` | 6.1 surtout. 6.2 : la suppression des copies ne doit pas prendre un fichier provisoire. |
| `fix/import-continues-after-failure` | `FileOperationService`, `EditorCreatedPaths`, peut-être `EditorAssetImportService` | 6.2 et 6.6. 8.2 : même service pour créer un fichier. |

Lu le 2026-12-26 dans leur état en cours, sans commit. Fusionnées dans cette branche avec `origin/main` (`c1a2821b3`) et relues : les tâches 2.3, 4.2, 4.6, 6.1, 6.2, 6.5, 6.6 et 8.2 restent justes. `SpriteEffect` a toujours sa ligne dans `NotSaved`, les trois lectures par réflexion et les deux appelants de `CreateTextureWrapperDocument` sont là, `FileReplacement` garde le suffixe `.reimport-tmp` que deux recherches de `FileReplacementTests` citent. La suppression des copies (ADR-0525) ne supprime que les fichiers de sa liste, donc aucun fichier provisoire d'écriture. L'import ne réécrit plus un `.texture` existant (ADR-0532), ce que 6.6 doit garder. Les ADR 0524 à 0526 et 0530 à 0532 sont pris ; 0527 à 0529 sont libres.

`chore/fast-docs-check` (ADR-0530) entre aussi dans `main` avant le code : `Tools/check_docs.py` y remplace `Tools/check-docs.sh`. Les tâches qui contrôlent les documents l'utilisent.

`add-model-reimport` garde ouvertes ses tâches 4.1 à 4.3 (image, son, carte Tiled). 4.1 touche au document `.texture` de 6.6 : ne pas les faire en même temps.

## Risks / Trade-offs

- [Un champ oublié pendant un déplacement] → texte de référence complet (D2), un format par commit.
- [Beaucoup de tests changent de nom de classe : 113 appels dans 52 fichiers pour les cutscenes] → le commit ne fait que le déplacement.
- [L'échange d'un fichier produit d'autres signaux de surveillance qu'une écriture] → 6.2 teste le Content Browser et l'éditeur d'écrans ouverts sur le fichier.
- [Un fichier lié ou à droits particuliers peut perdre ses attributs] → 6.1 vérifie la lecture seule ; les liens ne sont pas pris en charge, à écrire dans la documentation.
- [Un groupe de fichiers peut rester à moitié remplacé si l'éditeur s'arrête entre deux échanges] → limite de `FileReplacement`, documentée, hors périmètre.
- [Les outils externes ne compilent plus] → rupture acceptée ; l'ADR donne la table des anciens et nouveaux noms.

## Migration Plan

1. Branche `refactor/separate-saving`, créée depuis `d58f1fe2b`. Y fusionner `main` une fois les trois corrections en cours intégrées, avant 1.2.
2. Les lots 1 à 5 ne changent aucun fichier de projet. Un retour en arrière est un `git revert` par commit.
3. Le lot 7 change le contenu des fichiers au prochain enregistrement. Les anciens fichiers restent lisibles.
