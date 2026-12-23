# Revue du système S34 — Outillage du dépôt

- Date : 2026-12-23
- Commit lu : `04df783fe`
- Objet : audit de revue du système S34, Outillage du dépôt, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 5.2). Revue limitée aux imitations du matériel PSX et aux doublons : ce système ne reçoit pas de guide.
- Méthode : lecture seule par un agent `general-purpose` en opus, à partir de la fiche S34 de [retrodoc-audit-systems.md](retrodoc-audit-systems.md) et des règles d'`AGENTS.md` §9. Le coordinateur a recopié le rapport de l'agent sans en changer le fond. La revue n'a lancé ni build ni test.
- Portée : rien n'est corrigé par ce chantier. Un défaut qui touche un comportement documenté est repris dans les limitations du document concerné, avec un lien vers cet audit. Les imitations PSX et les doublons seront repris dans les deux rapports globaux de fin de chantier. Un défaut trouvé plus tard, pendant la rédaction ou la vérification des documents, est ajouté dans une partie « Défauts ajoutés pendant la vérification des documents » (`design.md`, D26).
- Échelle de gravité : `bloquant` (plantage, perte de données, résultat faux), `majeur` (comportement contraire à une spec, à un ADR ou à une règle d'`AGENTS.md` §9), `mineur` (le reste), `question` (ne se tranche pas par le code).

## Périmètre lu

Lu en entier :
- `Tools/check-docs.sh` (190 lignes).
- `Tools/migrate-sprite-collisions-to-keyframes.py` (467 lignes).

Lu en partie, comme preuve de comparaison :
- `CasaEngine/Framework/Scene/Entities/Components/SpriteCollisionHelper.cs` (lignes 1 à 80).
- `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs` (lignes 236 à 275).
- `CasaEngine.Tests/Physics/RpgDemoCollisionKeyframesTests.cs` (lignes 1 à 160).
- `CasaEngine.Tests/UI/CasaMguiBackendOwnershipTests.cs` (lignes 140 à 189).
- Sorties `rg` sur `CasaEngine/Framework/Assets/Animations/Animation2dData.cs`, `CasaEngine/Framework/Assets/Sprites/SpriteData.cs`, `CasaEngine.Tests/UI/MainMenuScreenTests.cs`.

Racine de `Tools/` (`fd . Tools -d 1`) : `CasaEngine.Editor.Cli/`, `CasaEngine.Editor.Mcp/`, `CasaEngine.Editor.Remote.Protocol/`, `automation-smokes.sh`, `check-docs.sh`, `migrate-sprite-collisions-to-keyframes.py`. Aucun autre script : le périmètre est complet.

## 1. Défauts de code

Revue limitée (tâche 5.2) : les défauts de code de ce système ne sont pas recherchés.

## 2. Imitations du matériel PSX

### 2.1 Établies

Aucune relevée à la lecture. Cherché dans les deux scripts : `psx`, `playstation`, `decompil`, un nom de jeu d'origine, les mots `frame` et les cadences `60` et `30` (`rg -i`, aucune occurrence pertinente). Les seuls temps du script Python sont en secondes (`time_seconds`, `Tools/migrate-sprite-collisions-to-keyframes.py:249` : `time_seconds = float(keyframe["time_seconds"])`). Les unités sont celles de l'asset `.sprite` (pixels relatifs au hotspot), sans conversion vers une unité matérielle (`Tools/migrate-sprite-collisions-to-keyframes.py:179-180`).

### 2.2 Hypothèses, à confirmer par l'auteur

Aucune relevée à la lecture. Rien n'avance par frame ou par appel d'`Update` : les deux scripts sont des outils hors ligne, sans boucle temporelle.

## 3. Doublons

### 3.1 Constatés à la lecture

### X1 — Placement d'un volume de collision recalculé en Python, copie de `SpriteCollisionHelper.UpdateBodyTransformation`

- Fichiers : `Tools/migrate-sprite-collisions-to-keyframes.py`, `CasaEngine/Framework/Scene/Entities/Components/SpriteCollisionHelper.cs`.
- Symboles : `build_fixtures_for_sprite` (Python) ; `SpriteCollisionHelper.UpdateBodyTransformation` et `GetShapeHalfExtents` (C#).
- Preuve : `Tools/migrate-sprite-collisions-to-keyframes.py:179-180` : `local_x = location_x - hotspot_x + w / 2.0` et `local_y = -(location_y - hotspot_y + h / 2.0)` ; cercle `:189-190` avec `radius`. `SpriteCollisionHelper.cs:35-36` : `position.X + (collision2d.LocalPosition.X - origin.X + halfWidth) * scale.X` et `position.Y - (collision2d.LocalPosition.Y - origin.Y + halfHeight) * scale.Y` ; `:54-56` : demi-étendue d'un cercle = `circle.Radius`.
- En commun : même formule (coin haut-gauche moins origine plus demi-taille, Y inversé), même traitement du cercle par son rayon. La docstring le revendique : `:7-8` « reproducing exactly the placement that SpriteCollisionHelper.UpdateBodyTransformation used to compute ».
- Appelants : le script n'a pas d'appelant dans le dépôt (outil ponctuel, cité par `CasaEngine.Tests/Physics/RpgDemoCollisionKeyframesTests.cs:21`) ; `UpdateBodyTransformation` est appelé par `StaticSpriteComponent.cs:336` et `:611` (sortie `rg`).
- Systèmes dépendants : sprites 2D, animation 2D, physique (S34 et les systèmes des sprites et de l'animation 2D).
- Faits : la cohérence est vérifiée par `RpgDemoCollisionKeyframesTests.SwordKeyframe_PlacesTheVolumeLikeTheSpriteHelperDid` (`RpgDemoCollisionKeyframesTests.cs:124-151`), sur les assets déjà migrés, pas sur le script.
- Piste : doublon assumé d'une migration ponctuelle ; à garder tel quel ou à retirer si la migration est close (question à l'auteur).

### X2 — Écriture de `collision_keyframes` en texte Python, à côté du sérialiseur de l'éditeur

- Fichiers : `Tools/migrate-sprite-collisions-to-keyframes.py`, `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs`.
- Symboles : `build_fixtures_for_sprite`, `build_collision_keyframes_block`, `insert_collision_keyframes` (Python) ; `EditorAssetJsonSerializer.SaveAnimation2dCollisionKeyframeData` et `EditorEntityJsonSerializer.SaveColliderFixture` (C#).
- Preuve : Python construit le JSON à la main, `:205-226` (`"shape"`, `"local_position"`, `"local_rotation"`, `"collision_profile"`, `"tag"`) et `:277-282` (`"time_seconds"`, `"fixtures"`), puis l'insère par recherche de texte (`:292-375`). C# : `EditorAssetJsonSerializer.cs:247` `node.Add("collision_keyframes", collisionKeyframesArrayNode);`, `:257` `EditorEntityJsonSerializer.SaveColliderFixture(fixture, fixtureNode);`, `:263-264` `["time_seconds"]`, `["fixtures"]`.
- En commun : les deux produisent le tableau `collision_keyframes` d'un `.anim2d`. Le script imite aussi le formatage des nombres du writer du moteur (`:64-66` « Render a number the way the engine's JSON writer does »).
- Appelants : le script, aucun ; `SaveAnimation2dCollisionKeyframeData` est appelé dans `EditorAssetJsonSerializer.cs:244`. Le chargement des deux sorties passe par `Animation2dData.Load` (`Animation2dData.cs:274-284`, sortie `rg`).
- Systèmes dépendants : animation 2D (format `.anim2d`), éditeur (sauvegarde des assets).
- Faits : je n'ai pas lu `SaveColliderFixture` ; l'identité clé par clé des deux sorties n'est pas vérifiée.
- Piste : toute évolution du format de fixture doit toucher les deux ; à signaler si le script reste en service.

### X3 — Lecture de `.sprite` (`hotspot`, `collisions`) refaite en Python

- Fichiers : `Tools/migrate-sprite-collisions-to-keyframes.py`, `CasaEngine/Framework/Assets/Sprites/SpriteData.cs`.
- Symboles : `load_sprites` (Python) ; chargement de `SpriteData` (C#, méthode non lue en entier).
- Preuve : `Tools/migrate-sprite-collisions-to-keyframes.py:140-141` : `hotspot=data.get("hotspot") or {"x": 0, "y": 0}`, `collisions=data.get("collisions") or []`. `SpriteData.cs:59` : `Origin = element["hotspot"].GetPoint();`, `:62` : `if (element.TryGetValue("collisions", out var collisionsElement))`.
- En commun : lecture des mêmes champs. Différence relevée : le script remplace un `hotspot` absent par (0, 0) ; `SpriteData.cs:59` l'indexe directement (comportement sur absence non vérifié).
- Appelants : le script, aucun ; `SpriteData` est le chargeur du moteur.
- Systèmes dépendants : sprites 2D.
- Piste : même remarque que X1 et X2, doublon lié au caractère ponctuel du script.

### X4 — Deux blocs de `check-docs.sh` répètent le même parcours d'en-tête

- Fichier : `Tools/check-docs.sh`.
- Symboles : bloc « header block » et bloc « verification line ».
- Preuve : `Tools/check-docs.sh:158-162` et `:172-176` sont identiques (`while IFS= read -r f`, filtre `docs/engine/*|docs/editor/*|docs/architecture/*|docs/tutorials/*`, exclusion de `README.md`, `in_scope`, `top="$(head -n 12 "$f")"`) ; seuls le motif (`:164` `*"Status:"*"Verified against:"*` contre `:178` `*"**Verification:**"*`) et le type de violation diffèrent.
- En commun : même liste de dossiers de documents, codée deux fois ; la même liste apparaît une troisième fois dans le motif `rg` de `:147` (`docs/(engine|editor|architecture|tutorials)/`).
- Appelants : le script entier, lancé à la main ou par les agents (`AGENTS.md`, `openspec/config.yaml` le citent, sortie `rg -l "check-docs"`).
- Systèmes dépendants : documentation du dépôt.
- Piste : un ajout de dossier de documents demande trois modifications dans le même script.

### 3.2 Candidats

### C1 — Tests qui lisent des documents de `docs/`, contrôle voisin de `check-docs.sh`

- Fichiers : `CasaEngine.Tests/UI/CasaMguiBackendOwnershipTests.cs`, `Tools/check-docs.sh`.
- Symboles : `BackendParityDocument_Lists_MainRendererResponsibilities`, `ExtensibilityArchitectureDocument_Lists_TargetLayers_And_ValidationMatrix`.
- Preuve : `CasaMguiBackendOwnershipTests.cs:149` `File.ReadAllText(Path.Combine(RepoRoot, "docs", "engine", "casaengine-mgui-backend.md"))`, `:166` `Assert.Contains(row, documentation, ...)`.
- Faits : ces tests vérifient le contenu de deux documents (lignes et fragments attendus) ; `check-docs.sh` vérifie la disposition (index, liens, en-têtes, chemins cités). Aucun recouvrement de contrôle constaté ; seul point commun, une rupture de ces deux fichiers est vue par les deux outils sous des angles différents.
- Appelants : `dotnet test` ; `check-docs.sh` à la main.
- Piste : écarté comme doublon de contrôle ; laissé en candidat pour que l'auteur tranche.

Écartés après recherche :
- `openspec validate` : il porte sur `openspec/` (AGENTS.md §11 : « Contrôle : `openspec validate --all` » pour `openspec/`), `check-docs.sh` sur `docs/` seulement (`Tools/check-docs.sh:56` `[ -d docs ] && roots+=(docs)`). Pas de recouvrement de périmètre.
- `CasaEngine.Tests/UI/MainMenuScreenTests.cs` : il cite `docs/engine/full.md` (`:125`, `:135`) comme donnée de test ; `check-docs.sh:148` l'exclut explicitement du contrôle MISSING-DOC. Pas un contrôle de documents.
- `rg -l "docs/" CasaEngine.Tests --glob "*.cs" | head` : les autres résultats (tests de caméra, d'animation, de sérialisation) citent `docs/` en commentaire ou en donnée ; aucun ne contrôle des liens ou un index (lecture limitée aux noms de fichiers et aux lignes `rg` ".md\"|README.md").
- `Tools/automation-smokes.sh` et les projets Cli, Mcp, Remote.Protocol (S32) : aucun ne lit `docs/` ni `.sprite`/`.anim2d` d'après leur fonction décrite dans la fiche ; non lus, pas de doublon constaté.

## 4. Réponses aux points de la fiche S34

1. Types d'entrée, `check-docs.sh` : confirmé et complété. L'usage réel ajoute `--require-verification` (`Tools/check-docs.sh:4`, `:8-9`) ; les dossiers contrôlés sont `docs/engine`, `docs/editor`, `docs/architecture`, `docs/tutorials` (`:22`, `:159`), pas seulement engine et editor ; violations supplémentaires `MISSING-DOC` et `NO-VERIFICATION` (`:17`, `:19-20`), informations `INFO-LINK`, `INFO-OUTSIDE` et `SIZE` non comptées (`:25-27`, `:93`).
2. Types d'entrée, script Python : confirmé (`:11`, `:16-18`, `:23`). Le script réécrit aussi les `.sprite` quand `--swap-profiles` change une valeur (`:132-133`).
3. « Fonctionnalité partielle : aucun vu » : sans objet dans cette revue limitée (partie 1 non faite).
4. Mentions PSX ou décompilation établies : confirmé, aucune (voir 2.1).
5. Soupçons d'imitation PSX : confirmé, aucun (voir 2.2).
6. Doublons candidats « aucun relevé » : infirmé. Trois doublons constatés côté script Python (X1, X2, X3), un doublon interne à `check-docs.sh` (X4), un candidat (C1).
7. Limites de lecture de la fiche : levées, les deux scripts sont lus en entier. L'extension `.anim2d` est confirmée par le script (`:14`, `:395` `root.rglob("*.anim2d")`) ; l'écart avec `.animation2d` d'E5 n'est pas tranché ici (route de l'éditeur non lue).

## 5. Rattachements (P21)

Rien à signaler. Le script Python touche les formats des sprites et de l'animation 2D, mais c'est un outil de dépôt ; son rattachement à S34 est cohérent avec la fiche.

## 6. Limites de lecture

- `EditorEntityJsonSerializer.SaveColliderFixture` et `Animation2dCollisionKeyframeData.Load` non lus : l'égalité exacte des clés entre X2 Python et C# n'est pas prouvée.
- `SpriteData` lu par deux lignes `rg` seulement.
- Aucun défaut bloquant évident vu à la lecture. Une remarque d'une ligne : avec `--swap-profiles`, `load_sprites` réécrit les `.sprite` (`Tools/migrate-sprite-collisions-to-keyframes.py:132-133`) avant que les erreurs des `.anim2d` soient connues (`:409-432`), donc une exécution en échec laisse les sprites modifiés ; pas de perte de données, la valeur échangée est restaurable.
- Rien n'a été exécuté (ni le script bash, ni le script Python).

## 7. Décompte

- D : non recherchés (revue limitée)
- P : 0
- H : 0
- X : 4
- C : 1
