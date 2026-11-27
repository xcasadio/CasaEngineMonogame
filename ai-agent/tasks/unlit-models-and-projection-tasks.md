# Plan agent IA — Modèles animés sans éclairage et projection à pixels non carrés

Plan d'un chantier demandé par l'auteur à partir des besoins d'un jeu converti, reformulés ici de façon générique : (a) dessiner un modèle animé « sans éclairage », chaque pixel valant le texel de sa texture ; (b) projeter avec des pixels non carrés, la focale verticale étant une fraction de la focale horizontale (jusqu'à 25,6 pixels d'écart vertical mesurés sur un écran de 224 lignes avec la caméra perspective actuelle).
L'auteur a approuvé et lancé le chantier ; il est absent et a donné consigne de ne réaliser dans le moteur que ce qui manque réellement, après diagnostic. Les décisions D1 → D4 ont été prises par l'agent en son absence, sur cette consigne ; D3 est reprise dans un ADR.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Établir, par la lecture du code et par un essai réel, ce qui manque au moteur pour les deux besoins, puis n'ajouter que cela, sans changer le comportement par défaut.

## État vérifié du dépôt (2026-11-27, `main` = `d971302c`)

| Sujet | Constat |
|---|---|
| Modèle animé sans normales | `GltfRiggedModelReader.BuildMesh` génère des normales lissées quand l'attribut `NORMAL` manque (`GenerateSmoothNormals`) et le signale au niveau Info ; la couleur de sommet vaut blanc sans `COLOR_0`. |
| Ombrage du modèle animé | `skinEffect.fx`, technique `RiggedModelDraw` : couleur = texel × (diffuse directe + ambiante × `MatAmbient` × `MatDiffuse`) + émissive. Matériau par défaut de `SkinnedMeshRendererComponent` : diffuse blanche, ambiante (1, 1, 1), émissive 0. |
| Ambiante d'un monde sans lumière | `EnvironmentResolver` : sans `ambient_color` dans l'environnement du monde, l'ambiante « legacy » vaut 0,05 ; avec la clé (ADR-0154), la valeur donnée. Pipeline de couleur par défaut Legacy : décodage identité. |
| Caméra perspective | `PerspectiveCameraComponent` : `FieldOfView` vertical, rapport de la fenêtre, `PictureOffset` (ADR-0147). Aucune échelle par axe de l'image : les pixels sont toujours carrés. Une transformation du monde ne peut pas la remplacer (il faudrait un cisaillement selon l'orientation de la caméra, que position, rotation et échelle ne représentent pas). |
| ADR | Dernier numéro sur `main` : 0168 ; aucun 0169 ni 017x sur une autre branche (`git log --all`). |

## Diagnostic (T0.1)

- Essai réel, hors de ce dépôt, avec le launcher de `main` : un monde sans lumière ni `ambient_color` dessine un modèle animé texturé, sans normales dans son fichier glTF, presque noir (ambiante 0,05). Le même monde, avec la seule clé `"ambient_color": { "x": 1, "y": 1, "z": 1 }` ajoutée à son environnement, dessine le modèle avec exactement les couleurs de ses texels : 1005 échantillons sur 1488 de la boîte du modèle ont une couleur de texel du fichier, contre 10 sur 1488 avant ; les autres échantillons tombent sur le décor et sur les lignes de debug.
- Conclusion : l'absence de normales n'est pas en cause (elles sont générées) et un mode « sans éclairage » n'est pas manquant. Un monde sans lumière et d'ambiante blanche le donne déjà, au texel près, en pipeline Legacy : texel × (0 + 1 × 1 × 1) + 0. Le besoin (a) relève des données du monde ; aucun code moteur n'est ajouté pour lui (D1).
- Le besoin (b) est réellement manquant : `PictureScale` (D2, D3).

## Décisions

| Réf | Décision |
|---|---|
| D1 | (agent) Pas de mode « unlit » dans le moteur : le diagnostic montre qu'un monde sans lumière, d'ambiante (1, 1, 1), dessine le texel exact. Ajouter un mode dupliquerait cette voie. |
| D2 | (agent) L'échelle de l'image est une propriété de `PerspectiveCameraComponent`, à côté de `PictureOffset` : `PictureScale` (`Vector2`, défaut (1, 1)), clé additive `picture_scale` lue et écrite par `[SerializedProperty]` (ADR-0118). |
| D3 | (agent, ADR-0169) Sens : l'image est mise à l'échelle autour du point où l'axe de la caméra est dessiné, avant le décalage : la projection multiplie les coordonnées x et y de l'espace vue par l'échelle. Le champ de vision reste vertical et s'applique avant l'échelle. Une composante nulle, négative ou non finie est refusée (`ArgumentOutOfRangeException`). Avec (1, 1) la projection est inchangée au bit près. |
| D4 | (agent) Le sample `Projects/PerspectiveCameraSample` reçoit deux touches pour l'échelle verticale (règle §6 : feature visible). |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/unlit-models-and-projection`**, créée depuis `main` (`d971302c`), dans un worktree séparé. Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`, `git add` fichier par fichier.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée.
- **Build obligatoire** avant ✅ dès que du code est touché ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous les tests passent.
- Sample `Projects/PerspectiveCameraSample` lancé une fois, échelle verticale changée au clavier.

## Phase 0 — Diagnostic et plan

### ✅ T0.1 — Diagnostiquer, écrire le plan

- Lire le chargement glTF des modèles animés, `skinEffect.fx`, le matériau par défaut et la résolution de l'ambiante ; essai réel avec et sans ambiante blanche ; lire la caméra perspective et ses tests.
- Validation : ce plan ; ligne dans `ai-agent/README.md`.
- Note : diagnostic ci-dessus ; base `d971302c`, build de `CasaEngine.MonoGame.sln` à 0 erreur avant tout changement.

## Phase 1 — Échelle de l'image

### ✅ T1.1 — `PerspectiveCameraComponent.PictureScale`

- Propriété, validation, constructeur de copie, projection (chemin centré inchangé pour (1, 1) sans décalage), ADR-0169, tests : défaut au bit près ; un point à n pixels de l'axe est dessiné à n × échelle pixels, à plusieurs profondeurs, avec et sans décalage ; le décalage n'est pas mis à l'échelle ; frustum ; vue inchangée ; aller-retour de l'écrivain de l'éditeur ; clé absente = (1, 1) ; ordre des clés ; clone ; refus des valeurs invalides.
- Validation : build, `dotnet test` complet.
- Note : `dotnet build CasaEngine.MonoGame.sln` 0 erreur ; `dotnet test` 8963 tests sur 8963 (dont 52 de la caméra perspective). Avec (1, 1) la matrice est égale au bit près, avec et sans décalage (comparaison exacte des matrices).

### ✅ T1.2 — Documentation et sample

- `docs/engine/perspective-camera-component.md` ; touches du sample et son `README.md`.
- Validation : build des deux solutions, `dotnet test` complet, sample lancé.
- Note : `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` 0 erreur ; `dotnet test` 8963 tests sur 8963. Sample lancé par le launcher en 960x720 : sans touche, image identique à la description du README (deux colonnes du fond, la boîte sur le carré jaune) ; après Page Down tenue 0,9 s, le fond occupe environ 394 lignes sur 720, centré verticalement, bandes sombres au-dessus et au-dessous ; la boîte est écrasée verticalement, garde sa largeur et reste sur le carré jaune. Captures hors dépôt.

## Résultat

- Le moteur dessinait déjà un modèle animé « sans éclairage » : aucun code ajouté pour cela (D1) ; un jeu l'obtient par un monde sans lumière d'ambiante (1, 1, 1).
- `PictureScale` (ADR-0169) donne des pixels non carrés à la caméra perspective, sans changer les fichiers ni les projections existants.
- Non poussé, non fusionné : la fusion dans `main` et l'acceptation d'ADR-0169 (`Proposed`) restent à l'auteur.
