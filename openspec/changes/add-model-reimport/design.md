## Context

Les faits sont dans `proposal.md`. Trois contraintes de code décident de la forme :

- Le catalogue ignore à la lecture toute clé inconnue (`AssetCatalog.cs:174-177`) et n'en réécrit que quatre. Une clé ajoutée là serait effacée sans bruit par un ancien éditeur.
- Un clip qui nomme un os absent ne se charge pas (`AnimationAssetDataConverter.cs:123-126`), et un modèle animé exige que son squelette corresponde à sa géométrie (`RiggedModel.cs:848-870`). Un seul fichier en retard empêche donc de charger tout le modèle.
- `EditorCreatedPaths` ne note que les fichiers créés, jamais ceux qui existaient (`EditorCreatedPaths.cs:47-64`). L'annulation d'un import ne sait donc pas remettre un ancien contenu.

## Goals / Non-Goals

**Goals:** même identifiant, retouches gardées, tout ou rien, annulation exacte, résultat visible tout de suite.

**Non-Goals:** fusionner deux versions d'une même matière ; deviner un renommage ; réparer un import ancien.

## Decisions

### D1. Suivi des sources, dans deux fichiers (ADR-0513)

| Fichier | Contenu | Partagé |
|---|---|---|
| `ImportSources.json`, à côté de `AssetInfos.json` | par source copiée : son identifiant, l'option de matière et, pour chaque produit, son identifiant, son rôle, son nom dans la source et l'empreinte de ce que l'import a écrit | oui, avec le projet |
| `.casaeditor/import-sources.editor.json` | identifiant de la source copiée → chemin complet du fichier d'origine | non, propre au PC |

- Tout est repéré par identifiant : renommer ou déplacer un fichier ne casse rien.
- L'éditeur écrit le suivi à la fin d'un import réussi. Un outil qui appelle `ImportFile` par code n'écrit rien de plus qu'aujourd'hui.
- Fichier illisible ou de version plus récente : un avertissement, il n'est pas réécrit, et le réimport est refusé. « Illisible » comprend un élément qui n'est pas un objet, une valeur du mauvais type, une clé répétée et une source (ou un produit) listée deux fois avec deux contenus ; une répétition strictement égale est lue une seule fois.
- Le chemin ne doit jamais être suivi par git, et `.casaeditor/` n'est pas ignoré de lui-même : avant d'écrire le chemin, l'éditeur crée `.casaeditor/.gitignore` ou y ajoute la seule ligne `import-sources.editor.json*` (l'étoile couvre le `.tmp`), une fois, à nouveau si une règle `!` la suit, en gardant ses lignes et sa fin de ligne (réponse du coordinateur, 2026-12-25). S'il ne peut pas l'écrire, ou si ce `.gitignore` n'est pas du texte UTF-8 (il n'est alors pas touché), l'import réussit avec un avertissement et le chemin n'est pas enregistré. Limite : un fichier déjà suivi par git le reste, l'éditeur ne peut pas le retirer.
- Chaque produit dit si l'import a créé son fichier (`created`). C'est faux pour un fichier qui existait, par exemple une image que deux imports partagent, et pour une partie. Un réimport n'écrase jamais un fichier qui n'est pas marqué `created`.
- Chaque produit de rôle `part` retient la matière que l'import a donnée à une partie (`slot_name`), sans empreinte : D2 en a besoin pour savoir si l'auteur l'a changée.
- Écartés : une clé dans `AssetInfos.json` (effacée par un ancien éditeur) ; une clé dans chaque asset (perdue à l'enregistrement du document, lue par le jeu pour rien) ; le chemin dans le fichier partagé (dossiers personnels visibles, faux sur un autre PC). Ce dernier point est confirmé par l'auteur (Q2, 2026-12-25).

**Retrouver la source.** Chemin connu et présent : utilisé. Sinon l'éditeur ouvre le choix de fichier et retient la réponse.

**Modèle importé avant ce changement.** Pas de suivi. Un `.model` mène à sa géométrie par `geometry_asset_id` ; un `.staticModel` à la source catalogue du même nom dans son dossier. L'éditeur demande le fichier d'origine. Sans empreinte, toutes les matières et images présentes sont considérées comme retouchées, donc gardées. Le suivi est créé à ce moment. Une matière retient ses images : celles que les matières du `.staticModel` échantillonnent sont les images présentes. Ce que la source n'a plus est nommé.

Sans suivi, le modèle est trouvé par son nom : le réimport est refusé si le suivi d'une autre source le tient (le refus la nomme), ou si une autre source du même dossier, de même nom et d'extension `.gltf`, `.glb`, `.fbx`, `.dae` ou `.obj`, peut l'avoir donné (le refus les nomme). Ne comptent pas : la géométrie du modèle et une source qui a son propre suivi sans ce modèle. Exception pour une géométrie `.glb`, qui peut être une source de l'auteur : elle n'est écartée que si son `asset.generator` commence par `Open Asset Import Library` (conversion d'un `.fbx`, `.dae` ou `.obj`) et qu'aucun suivi ne la tient pour source ; sinon le refus nomme les deux fichiers et dit d'importer de nouveau. Le `.glb` empaqueté d'un `.gltf` animé (ADR-0517) ne porte aucune marque : sans suivi, ce modèle ne se réimporte pas. Un squelette qui n'a pas le nom que l'import donne est pris pour un choix de l'auteur, comme une géométrie.

### D2. Règle fichier par fichier (ADR-0514)

« Retouché » veut dire : le contenu diffère de l'empreinte de l'import. L'empreinte des fichiers texte du moteur (`.material`, `.texture`, `.staticModel`, `.model`, `.skeleton`, `.skeletonAnim`) ignore les fins de ligne CRLF ou LF ; images, sources et binaires gardent l'empreinte de leurs octets.

| Fichier | Au réimport |
|---|---|
| Copie de la source, `.glb` converti ou autonome (D2 bis) | mis à jour, même identifiant |
| `.staticModel` : géométrie, nœuds, morphs | mis à jour |
| `.staticModel` : matière de chaque partie | gardée si l'auteur l'a changée, sinon suit la source |
| `.material` | jamais retouché : suit la source ; retouché ou sans empreinte : gardé entier (Q1, oui de l'auteur le 2026-12-25) |
| Image | mise à jour ; gardée si l'auteur l'a modifiée dans le projet |
| `.texture` | gardé ; on part de celui que la matière utilise : si l'auteur lui a donné une autre image que celle de l'import, la matière continue de l'utiliser et le message le nomme |
| `.skeleton` | mis à jour ; si l'auteur a donné un autre squelette au `.model`, ce lien est gardé et ce squelette n'est pas écrit (refus s'il n'a pas les os de la source, le refus le nomme) |
| `.skeletonAnim` | mouvement mis à jour ; `events` gardés |
| `.model` | `animation_events`, clip par défaut et clips ajoutés à la main gardés ; nouveaux clips ajoutés à la fin |
| Matière, image ou clip nouveau dans la source | ajouté, avec un nom libre et un nouvel identifiant |
| Matière, image ou clip absent de la source | fichier et identifiant gardés, signalé comme inutilisé |
| Mondes, entités, cutscenes, `.sound` | jamais écrits |

Correspondances, par nom exact :

- **Partie d'un modèle** : par `slot_name`. Une partie connue garde son `material_slot_index`. Le nom contient la matière (`Body [Paint]`) : si une partie disparaît et qu'une seule partie ajoutée a le même nom sans ce suffixe (un dernier crochet, avant un éventuel numéro), et qu'une seule partie disparue a ce nom, c'est la même partie. Elle garde son numéro ; la matière choisie par l'auteur est gardée et le message dit que la source en donne une autre, sinon elle suit la source. Sinon rien n'est deviné. Les parties ajoutées et disparues sont toujours nommées, et tout choix de matière perdu. Une matière que le catalogue ne connaît pas n'est pas un choix de l'auteur, et de même un identifiant de texture inconnu dans une matière : ce lien est réparé, le reste de la matière est gardé. Une nouvelle prend un numéro jamais utilisé. Sans cela, le repli par numéro (`StaticModelMaterialSlot.cs:127-134`) donnerait à une nouvelle partie la matière choisie dans un monde pour une autre.
- **Matière et clip** : par leur nom dans la source, noté dans le suivi. Sans suivi : par la partie qui porte la matière, ou par le nom que l'import aurait donné au clip.
- **Image intégrée** : par contenu, puis par matière et usage (couleur, relief...). Jamais par son numéro, qui change quand on ajoute une image avant elle.
- **Doublon de nom** : par ordre, et le message le signale.
- **Retouché avant partagé** : un fichier retouché est gardé, même s'il est partagé ou non créé par l'import ; un fichier non retouché mais partagé ou non créé donne un nouveau fichier.
- **Messages** : un `.staticModel` ou un `.model` refait dans un nouveau fichier dit que les mondes montrent toujours l'ancien. Un mouvement de clip corrigé à la main puis remplacé est nommé.

### D2 bis. `.gltf` animé qui cite d'autres fichiers (ADR-0517)

Lu dans `fix/gltf-missing-buffer` (`4a3001491`), en relecture. L'import copie le `.gltf` et écrit à côté un `.glb` autonome, qui devient la géométrie.

- **Réimport** : le `.glb` est refait depuis la source d'origine (`GltfExternalFiles.PackIntoGlb`) et suivi comme un `.glb` converti. Le `.gltf` peut être identique alors que son `.bin` a changé : « rien à changer » se juge donc sur les contenus calculés, pas sur le seul `.gltf`.
- **Modèle importé avant ADR-0517** : son `.model` désigne la copie `.gltf`. Le réimport ajoute le `.glb`, sous un nom libre si un autre `.glb` porte déjà ce nom, et change `geometry_asset_id`. Le `.model` garde son identifiant, donc les mondes aussi : seul le `.model` désigne la géométrie. La copie `.gltf` garde le sien et reste la source suivie. L'annulation remet l'ancien lien.
- **Refus** : si un fichier cité manque à côté de la source, ou si un `.bin` est tronqué. Au réimport (pas au premier import), une source convertie dont une image ou un `.mtl` manque est refusée de même. Le message le nomme (`GltfExternalFiles.FindBroken`). C'est le cas si l'on désigne comme source la copie du projet, qui n'a pas ces fichiers.

### D3. Os et clips renommés ou disparus

- Un renommage est vu comme une disparition et un ajout. Le message donne les deux noms, sans les relier.
- Clip disparu : il reste dans le `.model` s'il se charge encore avec le nouveau squelette. Sinon il sort de la liste, son fichier reste, et le message le nomme.
- Le nom et l'identifiant d'un clip connu ne changent pas : les cutscenes le trouvent par son nom.
- Événement d'un clip absent : gardé dans le `.model`. Le jeu le signale déjà et continue (`SkinnedMesh.cs:180-185`).
- Événement d'un `.skeletonAnim` dont le son suit un os disparu : réimport refusé avant toute écriture, avec le clip et l'os. L'écrire empêcherait de charger le modèle ; l'effacer perdrait un travail de l'auteur.
- Os disparus : listés. Le plan ne cherche pas qui les utilise.

### D4. Tout ou rien

1. **Refuser tôt** : Play en cours, document touché non enregistré, source absente ou illisible, passage de statique à animé.
2. **Calculer** les nouveaux contenus en mémoire. `EditorAssetImportService` est découpé en « lire et construire » puis « écrire » ; un import simple donne les mêmes fichiers qu'avant.
3. **Vérifier** l'ensemble : squelette, géométrie et clips se chargent ensemble.
4. **Sauvegarder** les fichiers à remplacer dans `.editor-trash`, dans le projet, donc sur le même disque, avec `files.txt` qui dit quel fichier est chaque copie. Le dossier des copies porte un `.gitignore` contenant `*` ; les copies sont effacées quand l'historique qui les lit est perdu (ADR-0525). Aucune remise en état n'est automatique. Les copies d'un remplacement refusé sont effacées, sauf si un fichier n'a pas pu être remis.
5. **Écrire** chaque fichier sous un nom provisoire à côté du final, puis l'échanger. Le catalogue et le suivi passent en dernier, de la même façon.
6. **En cas d'échec**, remettre les sauvegardes dans l'ordre inverse, retirer les ajouts, remettre le catalogue en mémoire. Ce qui ne peut pas être remis est nommé avec sa sauvegarde.

L'écriture ne passe pas par `SaveDocument`, qui écrit directement dans le fichier final (`EditorAssetWriterService.cs:66-78`) et lance un rechargement à chaque fichier.

Si le réimport fait monter `next_slot_index`, `ImportSources.json` est d'abord écrit avec ce seul numéro réservé (l'ancien enregistrement, ou un enregistrement sans produit), avant les fichiers. Un enregistrement sans produit vaut « pas de suivi » mais garde le numéro.

Limite : si l'éditeur est tué pendant l'étape 5, aucun fichier n'est à moitié écrit, mais une partie peut être ancienne et l'autre nouvelle. Les sauvegardes restent dans `.editor-trash`. Le réimport suivant termine le travail : un fichier non catalogué qui contient exactement ce que l'import écrit sous son identifiant est repris avec lui (le `.glb` par l'identifiant que le `.model` nomme ; une image avec le `.texture` resté, sans quoi elle est reprise sans jamais être écrasée), et les numéros réservés ne sont pas redonnés.

### D5. Annuler et rétablir

Une entrée « Reimport » dans l'historique du Content Browser, construite sur `ReversibleFileOperation`. Annuler échange les nouveaux contenus et les sauvegardes, retire les ajouts (leur contenu reste dans la corbeille), remet le catalogue et le suivi. Si `AssetInfos.json` ou `ImportSources.json` ont changé depuis par autre chose (un import, par exemple), l'annulation n'est pas refusée pour eux : seuls les entrées et l'enregistrement du réimport en sont retirés ou remis, pour ne rien perdre des autres. Si l'enregistrement de cette source a lui-même changé, l'opération est refusée. Rétablir fait l'inverse, sans relire la source. Si un fichier a changé depuis, par exemple une matière enregistrée entre-temps, l'opération est refusée et le nomme. Si l'auteur a désigné la copie du projet comme source, cette copie n'est pas dans l'annulation : c'est lui qui l'a modifiée.

### D6. Montrer le nouveau modèle (ADR-0515)

- Après l'écriture, et après chaque annulation ou rétablissement, un seul rechargement : images et textures, matières, squelette, géométrie, clips, modèle.
- `AssetContentManager.Replace` garde les détenteurs mais laisse l'ancienne instance à qui la tient (`AssetContentManager.cs:237-257`). Il faut donc recharger ses utilisateurs : composants du monde ouvert et des mondes d'aperçu, particules, effets, documents.
- Un composant repasse par `InitializeWithWorld`, comme quand l'inspecteur change de modèle (`StaticModelComponentEditor.cs:48-51`). Son placement, ses réglages et ses matières choisies ne changent pas. Une animation en cours reprend au début.
- Les anciennes instances sont libérées quand plus aucun utilisateur ne les tient ; un test compte les poignées.
- Si le rechargement échoue, les fichiers sont remis et l'ancien modèle reste affiché.
- Écarté : recharger tout le monde ouvert, qui perdrait les changements non enregistrés.

#### Détenteurs d'un modèle ou de ses données (relevé avant la tâche 3.1, avec Serena et `rg`)

CodeGraph n'a pas d'index dans ce worktree ; il n'a pas été initialisé.

| Détenteur | Ce qu'il tient | Au rechargement |
|---|---|---|
| `StaticModelComponent` (monde, aperçus, maillages des effets de `VisualEffectRuntime`) | poignée `StaticModel`, sous-composants générés, formes de morph (`StaticMorphMeshInstance`, ses tampons) | `InitializeWithWorld` |
| `SkinnedMeshComponent` | poignée `SkinnedMesh`, `SkinnedMeshAnimationRuntime` (tampons de morph), pose de rendu, voix des sons d'événements, flipbooks liés aux maillages | `InitializeWithWorld`, puis la même animation reprise au début |
| `ParticleSystemComponent` | `ParticleMeshResources` par émetteur : poignée `StaticModel` et parties du maillage | recréées |
| `SkinnedMesh` (`.model`) | poignées géométrie, squelette, clips et sons d'événements | instance nouvelle |
| `StaticModelMesh` (`.staticModel`) | poignée `Texture` ; tampons GPU, que `StaticModel.Dispose` ne libère pas | libérés avec l'ancienne instance |
| `Texture` (`.texture`) | poignée `Texture2D`, copie avec mipmaps | instance nouvelle |
| `MaterialCache`, matières résolues des modèles | poignées de textures | cache mis de côté si une texture ou une matière change, puis les modèles gardés résolvent leurs matières ; anciennes poignées rendues au `CollectUnreferenced` suivant |
| `AssetPreviewPanel` (aperçu `.glb`), `ModelPreviewViewport` | `RiggedModel` lu du fichier, à lui | relu |
| `StaticModelAssetDocumentPanel` | sa propre copie du `.staticModel` | `ReloadFromDisk`, sauf si non enregistré |
| `AnimationClipPreviewPanel` | poignées `SkinnedMesh` et clips, assignées sans identifiant d'asset | reprises |
| File de rendu, ombres, paquets de particules | références le temps d'une image | rien : le rechargement a lieu entre deux images |

Sans donnée de modèle gardée d'une image à l'autre : collisions et corps physiques (aucun n'est construit à partir d'un modèle), `BoneAttachmentComponent` (indice d'os relu de la pose), vignettes (mondes jetables), outils de débogage.

Une ancienne instance est retirée du cache avec son compte de poignées à elle (`AssetContentManager.Replace` partagerait ce compte avec la nouvelle et ne libérerait jamais l'ancienne). Elle est libérée quand ce compte tombe à zéro ; un détenteur oublié la garde donc vivante au lieu de dessiner des tampons libérés.

### D7. Refus

- **Pendant le Play** : refusé, menu et commande. Le jeu tient les anciens assets.
- **Document touché non enregistré** : refusé, avec les noms des onglets. Un monde non enregistré ne bloque pas, il n'est pas écrit.

### D8. Glisser un fichier du même nom

La question est posée si le dossier contient déjà une source de ce nom et le modèle qui en vient. Boutons : `Replace`, `Keep Both`, `Cancel`. `Keep Both` est le choix par défaut, c'est le comportement actuel. Plusieurs fichiers : une seule question qui liste les conflits ; les autres fichiers sont importés sauf avec `Cancel`. `Replace` est un réimport depuis le fichier glissé, qui devient la source retenue. Un fichier identique suit la même règle. `Import File...` pose la même question.

### D9. Message

Une boîte résume : mis à jour, gardés car retouchés, ajoutés, devenus inutiles, os et clips disparus. Au-delà de dix noms par ligne, le reste va dans le journal. Rien à changer : « Already up to date », sans entrée d'historique.

### D10. Commande `asset.reimport`

- Argument : `asset`. Réponse : les mêmes listes que le message, avec les identifiants, sans le chemin d'origine.
- Elle n'accepte pas de chemin : une commande ne choisit pas un fichier hors du projet. Source inconnue : refus qui dit de passer par l'éditeur.
- `history.undo` et `history.redo` acceptent le contexte `content_browser` ; aujourd'hui, seuls le monde et certains documents y sont (`EditorRemoteEditCommands.cs:328-342`).
- Le serveur MCP construit sa liste d'outils à partir de `commands.list` ; la tâche le vérifie par un test.

### D11. La suite

| Type | Règle | Difficulté |
|---|---|---|
| Image seule | remplacer les octets, garder l'identifiant | recharger textures, sprites et matières |
| Son | remplacer les octets ; `.sound` jamais écrit | arrêter les voix qui lisent l'ancien fichier |
| Carte Tiled | `.tileMap` et images mis à jour ; `.tileset` gardé s'il est retouché, puis signalé | une carte peut avoir changé de numéros de tuiles : si un `.tileset` gardé ne convient plus, refus |

## Risks / Trade-offs

- [Le découpage de l'import change ses résultats] → les tests d'import existants restent verts sans modification.
- [Un détenteur d'ancien modèle est oublié] → liste établie par recherche de `Acquire<` ; test de comptage ; contrôle à l'écran.
- [Une matière gardée ne suit plus la source] → nommée dans le message.
- [Une nouvelle version de l'éditeur écrit autrement une matière] → au pire, une matière non retouchée est gardée ; jamais l'inverse.
- [Deux personnes réimportent en même temps] → `ImportSources.json` se fusionne comme `AssetInfos.json` ; ordre stable par identifiant.
- [Gros modèle] → l'éditeur attend, comme pour un import.

## Migration Plan

Aucune donnée à migrer. Un projet ancien n'a pas de suivi : D1 dit ce qui se passe. Revenir en arrière : supprimer les deux nouveaux fichiers.
