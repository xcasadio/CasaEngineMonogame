# Tasks

Changement proposé le 2026-12-23, en attente de l'approbation de l'auteur (points Q1 à Q6 de `proposal.md`). Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Branche dédiée créée depuis `main`. Builds : `dotnet build CasaEngine.MonoGame.sln` et, dès que `CasaEngine.EditorServices` est touché, `dotnet build CasaEngine.Editor.MonoGame.sln`. Tests : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.

## 1. Vérifications et ADR

- [ ] ⏳ 1.1 Lever les questions ouvertes du design : passes de profondeur et d'ombre des modèles à squelette qui échantillonnent la texture ; mécanisme d'enregistrement d'un type de composant (chargement et Inspector) ; tests existants de `SkinnedMeshComponent` et de `RiggedModel`. Validation : constats écrits sous la tâche avec fichier:ligne.
- [ ] ⏳ 1.2 Écrire les ADR des décisions 1 à 5 du design (skill `adr`, modèle `docs/decisions/template.md`, section « How modern engines do it », statut `Proposed`) et mettre à jour `docs/decisions/README.md`. Validation : `bash Tools/check-docs.sh --strict` sans violation.

## 2. Flipbook de région

- [ ] ⏳ 2.1 Données et état : lecture de la clé optionnelle dans `SkinnedMeshComponent.Load`, validation avec contexte, état par composant, avance dans `Update`, API de démarrage, d'arrêt, de remise au début et de lecture de l'image courante ; écriture par `EditorEntityJsonSerializer` seulement si la liste n'est pas vide. Validation : tests couvrant les scénarios de déclaration, d'avance, de fin, d'état par instance et de contrôle de `mesh-texture-flipbook` (monde existant identique, données invalides, texture inconnue, durées par image, cadences 1/30 et 1/144, `Once`, `Loop` avec attente bornée, graine fixée, deux instances, remise au début), aller-retour de sérialisation, aucune allocation dans `Update` ; builds des deux solutions et tests verts.
- [ ] ⏳ 2.2 Rendu : constantes de région posées par maillage dans `RiggedModel`, redirection d'UV bornée d'un demi-texel dans `skinEffect.fx` (diffuse et PBR, et passes recensées en 1.1). Validation : test GPU ou d'image (région montrant l'image courante, reste de la texture inchangé, texture partagée inchangée pour un autre modèle) ; aucune allocation au dessin ; build et tests verts.
- [ ] ⏳ 2.3 Documenter le flipbook dans `docs/engine/skinned-mesh-animation.md` (format, unités, limites : région rectangulaire, images dans la même texture, filtrage) avec un renvoi depuis `docs/engine/material-uv-transform.md`. Validation : `bash Tools/check-docs.sh --strict` sans violation.

## 3. Attache à un os

- [ ] ⏳ 3.1 Composant d'attache : nom de l'os, canaux suivis, résolution de l'os, matrices du monde, avertissement unique sans pose, erreur d'os inconnu ; lecture et écriture des champs (runtime et éditeur). Validation : tests couvrant les scénarios de `bone-attachment` sur le composant (os animé, comparé à la position calculée comme `CutsceneActionCoroutineFactory.cs:1320` ; décalage local ; enfant qui suit ; position seule ; os inconnu ; modèle sans pose ; aucune allocation à la lecture) ; builds des deux solutions et tests verts.
- [ ] ⏳ 3.2 Entité enfant attachée : champ optionnel de l'entité, résolution à l'initialisation, branche dans les trois propriétés de matrice de `SceneComponent`. Validation : tests (entité suiveuse, nom inconnu, entité sans champ inchangée, aucune allocation) ; tests de scène existants verts ; build et tests verts.
- [ ] ⏳ 3.3 Documenter l'attache dans `docs/engine/skinned-mesh-animation.md` (usage, canaux, ordre de mise à jour, décision 6 du design). Validation : `bash Tools/check-docs.sh --strict` sans violation.

## 4. Démo

- [ ] ⏳ 4.1 Démo dans `CasaEngine.Demos/Demos/` (une démo de modèle à squelette existante étendue, ou une nouvelle) : un personnage animé dont une région de texture joue un flipbook avec attente aléatoire, une deuxième instance décalée, un sprite attaché à la main en position seule, une entité enfant attachée qui suit. Validation : démo lancée une fois, observations notées ; reste 🧪 jusqu'à la recette de l'auteur.

## 5. Intégration

- [ ] ⏳ 5.1 Builds complets des deux solutions, suite de tests complète, `openspec validate --all`, revue par l'agent `verifier` (action `independent-review`). Validation : sorties et verdict notés sous la tâche.

## Workflow follow-up

- Recette de l'auteur sur la démo (4.1 en 🧪 jusque-là).
- Passage des ADR de `Proposed` à `Accepted` après la recette.
- `openspec archive add-mesh-texture-flipbook-and-bone-attachment` après la fusion.
