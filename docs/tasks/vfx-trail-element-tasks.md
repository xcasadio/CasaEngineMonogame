# Plan agent IA — Élément de traînée (ruban) dans un `.vfx`

Plan d'exécution d'un nouvel élément `trail` des effets visuels `.vfx` (ADR-0324) : un ruban dessiné entre deux points fixés dans le repère d'un os ou d'une entité, échantillonnés à chaque pas de l'horloge de l'effet. Demande du coordinateur du 2026-12-21 : faire évoluer le moteur d'abord, aucun élément existant ne sachant dessiner ce besoin (diagnostic ci-dessous). ADR réservée : **ADR-0353**, aucune autre.

Ce plan est **à approuver** : aucune ligne de code n'est écrite avant l'accord de l'auteur, et les points ouverts O1 à O9 attendent sa réponse (chaque point porte une recommandation).

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

Livrer un élément générique `trail` dans un `.vfx` :

- **Source** : une cible (nom ou `$rôle`, `child_path` admis), un os facultatif ; deux points `base` et `tip`, en mètres, dans les axes rigides de l'os (ou de la racine de l'entité sans os).
- **Échantillonnage** : à chaque pas de l'horloge de l'effet (ou à chaque avance sur le temps du monde), le runtime lit la pose de l'os (pose logique, ou début de pas avec `bone_pose_sample: step_start`, ADR-0349) et range la paire de points dans un anneau préalloué de `max_samples` échantillons.
- **Dessin** : un quadrilatère entre deux échantillons successifs, tant que le segment n'a pas dépassé `segment_lifetime_seconds` ; texture facultative, sous-rectangle d'UV, mode d'UV le long du ruban, couleur et opacité par pistes de l'effet et dégradé facultatif selon l'âge du segment, mélange `alpha` ou `additive`, test de profondeur sans écriture, tri avec les particules.
- **Horloge** : dessin au temps de rendu de l'horloge de l'effet (ADR-0351), par pas, comme les particules.
- **Éditeur** : ajout, édition, annulation, diagnostic et aperçu avec le clip de remplacement (ADR-0337, ADR-0350).
- **Sérialisation** : `.vfx` version 5, écrite seulement quand un élément `trail` existe ; les `.vfx` existants sont relus et réécrits à l'octet près.
- **Sans allocation** par pas, par commit ni par dessin.

Ce qui n'est pas livré est dans « Hors périmètre ».

## Diagnostic (2026-12-21, `main` `0a7d6145e`)

### Aucune voie existante ne couvre le besoin

- Les éléments d'un `.vfx` sont `Mesh`, `Particles` et `BoundMeshes` (`CasaEngine/Framework/Effects/VisualEffectElements.cs:7-17`). Un `mesh` est un modèle statique placé de façon rigide à l'ancre (`VisualEffectRuntime.cs:1062-1118`, `Place`) ; un `bound_meshes` touche les maillages d'une entité ; une particule a une géométrie fixe, `Billboard`, `Sprite` ou `Mesh` (`Framework/Particles/ParticleEnums.cs`), et le renderer ne construit que des quadrilatères face caméra à partir d'un centre et d'une taille (`ParticleRendererComponent.WriteBillboardVertices`, `CasaEngine/Framework/Application/Components/ParticleRendererComponent.cs:213-235`).
- Aucun code du moteur ne garde l'historique d'un point d'os : `rg -i "trail|ribbon" CasaEngine/Framework --glob "*.cs"` ne trouve que des commentaires sans rapport (`trailing`).
- Voie déjà utilisée par un projet hôte pour une traînée au sol : une particule `Mesh` unique dont le maillage est un quadrilatère aux coins fixes, émise à un point d'os lu au début du pas. Elle dessine une forme figée dans le modèle, pas une bande tirée entre deux poses successives d'un os : elle ne couvre pas ce besoin. L'autre voie, écrire un `mesh` d'une image par segment avec des coins précalculés depuis le clip, ne suivrait plus le clip si on le modifie ; c'est l'imitation d'un résultat, pas la fonction d'un moteur moderne.

### Ce que le moteur fournit déjà et que l'élément réutilise

- **Format** (`Serialization/VisualEffectAssetJsonSerializer.cs:18-138`) : la sauvegarde écrit la plus petite version que le contenu demande (1, 2 pour l'ancre étendue, 3 pour `velocity_frame`, 4 pour `bone_pose_sample`), `schema_version` égal à `version` ; le chargement refuse une version plus récente que `CurrentVersion` (4, `VisualEffectAsset.cs:14-19`) et signale une clé employée sous une version trop ancienne. Un élément `trail` ajoute la version 5 sur la même règle : un fichier sans `trail` garde sa version et ses octets.
- **Ancre** (`EffectAnchorData`, `VisualEffectElements.cs` ; `AnchorState`, `VisualEffectRuntime.cs:1454-1572`) : résolution d'une cible, d'un `child_path` et d'un os (`CutsceneActionCoroutineFactory.TryGetJointSource`), lecture d'une pose rigide (`TryReadRigidJoint`, `:1597-1609`, qui retire l'échelle et le cisaillement), pose de début de pas (`ReadBonePose`, `:1558-1568`, ADR-0349) avec un repli signalé une fois.
- **Pistes** (`EffectTrack`, `VisualEffectProperties.IsAllowed`, `VisualEffectElements.cs:129-138`) : `color`, `opacity`, `blend`, `visible` sont évaluées au pas ou au temps (`Evaluate`, `VisualEffectRuntime.cs:948-949`).
- **Horloge de rendu** (`EffectElementRenderState`, ADR-0351) : un état P et L par pas, capturé au commit, sélectionné par `Alpha`, libération deux commits après la fin de la logique.
- **Renderer de particules** : file de paquets triés par file de rendu, couche et distance (`ParticleRenderPacketSorter.cs:81-106`), réservation de capacité par composant (`ReserveCapacity`, `ParticleRendererComponent.cs:136-145`), états GPU restaurés (`DrawPackets`), shader `TexturedPrimitive`, textures résolues par identifiant d'asset. `ParticleRenderPacket` porte déjà un champ `internal` (`MeshResources`).

### Écarts à corriger en passant

Plusieurs `switch` sur le type d'élément traitent tout ce qui n'est ni `mesh` ni `particles` comme `bound_meshes` : `DescribeElement` (`VisualEffectRuntime.cs:333-342`), `UpdateElement` (`:1015-1026`, `default: ApplyBound`), `SaveElementType` (`VisualEffectAssetJsonSerializer.cs:297-304`), et le nom du type dans l'inspecteur (`VisualEffectAssetInspectorPanel.cs:2242-2244`). Un nouveau type doit avoir sa branche dans chacun ; T1.1 et T2.1 les listent par `rg "VisualEffectElementType\." --glob "*.cs"`.

## Équivalent moderne

État des connaissances au moment du plan : **de mémoire, non revérifié contre la documentation officielle dans cette session**. T0.1 cite les URL officielles avant l'ADR ; tout écart trouvé alors remonte en point ouvert.

| Moteur | Outil | Ce qui est connu | Ce qui ne l'est pas |
|---|---|---|---|
| Unity | `TrailRenderer` | Un point par déplacement minimal (`minVertexDistance`), durée de vie d'un point en secondes (`time`), largeur et dégradé de couleur le long du ruban, `textureMode` (Stretch, Tile, DistributePerSegment, RepeatPerSegment), orientation face caméra ou selon l'axe Z de l'objet. Il ne tire pas une bande entre deux points d'un os : une traînée d'arme y est d'habitude un script qui écrit un maillage entre deux points, ou une bande de VFX Graph. | La forme exacte des API de VFX Graph pour les bandes (strips). |
| Unity | `LineRenderer` | Une ligne par liste de points écrite par le code, mêmes modes de texture. | — |
| Unreal | Niagara, rendu ruban | Ruban formé par les particules d'un même identifiant de ruban, largeur, mode d'orientation, modes d'UV le long du ruban. | Le détail des modes d'UV et de tessellation. |
| Unreal | Notify d'animation de traînée (hérité de Cascade) | Une traînée entre deux sockets d'un maillage à squelette, pendant la fenêtre d'un notify d'état : c'est le modèle le plus proche du besoin (deux points d'un os, fenêtre de début et de fin). | Son état dans les versions récentes. |
| Godot 4 | `GPUParticles3D` avec traînée, `RibbonTrailMesh`, `TubeTrailMesh` | Traînée calculée sur l'historique d'une particule, durée en secondes. Pas de nœud `Trail3D` natif connu (greffons). | La disponibilité d'un nœud natif dans les versions récentes. |

Conclusion de conception : un composant de rendu de traînée générique, alimenté par deux points d'un os, avec une durée de vie en secondes et un mode d'UV du type de Unity, dessiné dans la file des transparents avec les particules. Écarts assumés, à justifier dans l'ADR : un échantillon par pas de l'horloge de l'effet plutôt qu'un échantillon par distance minimale (le pas est la cadence de la logique, ADR-0351) ; une bande entre deux points plutôt qu'une ligne avec une largeur (la largeur est la distance base-pointe) ; pas de lissage ni de subdivision entre deux échantillons (O6).

## Format proposé (`.vfx` version 5)

```json
{
  "type": "trail",
  "name": "Hand trail",
  "start_seconds": 0.1,
  "end_seconds": 0.8,
  "anchor": { "target": "$actor", "child_path": "Rig/Body", "bone": "RightHand", "bone_pose_sample": "step_start" },
  "base": { "x": 0, "y": 0, "z": 0 },
  "tip": { "x": 0, "y": 0, "z": -0.6 },
  "texture": "00000000-0000-0000-0000-000000000000",
  "uv_rect": { "u0": 0.5, "v0": 0, "u1": 0.75, "v1": 0.3125 },
  "texture_mode": "stretch",
  "segment_lifetime_seconds": 0.0666667,
  "max_samples": 16,
  "blend": "additive",
  "age_color": { "start": { "r": 1, "g": 1, "b": 1, "a": 1 }, "end": { "r": 1, "g": 1, "b": 1, "a": 0 } },
  "tracks": { "opacity": { "keys": [ { "t": 0.1, "v": 1 }, { "t": 0.8, "v": 0 } ] } }
}
```

- `anchor` : seules les clés `target`, `child_path`, `bone` et `bone_pose_sample` sont admises ; `position`, `targets`, `offset` et ses paramètres, `inherit_bone_rotation`, `offset_in_bone_space`, `ground_height` et `follow: false` sont refusés par le validateur avec un message qui le dit (O2). Pas d'ancre héritée de l'action : un `trail` sans ancre est refusé.
- `base`, `tip` : requis, en mètres, dans les axes rigides de l'os (ou de la racine sans os), comme `offset_in_bone_space` (O3). Ils ne peuvent pas être égaux.
- `texture` : facultatif, identifiant d'un asset texture ; absent, une texture blanche.
- `uv_rect` : facultatif, défaut `0, 0, 1, 1` ; u le long du ruban (u0 au segment le plus récent), v de la base (v0) à la pointe (v1) ; u0 > u1 ou v0 > v1 retourne l'image (O4).
- `texture_mode` : `stretch` (défaut : u0 à l'échantillon le plus récent, u1 au plus ancien encore vivant) ou `repeat_per_segment` (chaque segment reçoit tout le rectangle) (O4).
- `segment_lifetime_seconds` : requis, strictement positif ; un segment est dessiné tant que l'âge de son échantillon le plus récent est inférieur à la durée de vie, à `EffectTrack.StepSnapSeconds` près (O5).
- `max_samples` : entier de 2 à 256 (borne à confirmer, O7), défaut 16 ; l'anneau garde les `max_samples` derniers échantillons, donc au plus `max_samples - 1` segments.
- `blend` : `alpha` (défaut) ou `additive` ; `subtractive` est refusé pour un `trail`, y compris dans une piste `blend` (O8).
- `age_color` : facultatif, dégradé linéaire rgba de l'âge 0 à la durée de vie, multiplié par les pistes `color` et `opacity` ; absent, blanc opaque.
- Pistes admises : `color`, `opacity`, `blend`, `visible`. Refusées : `scale`, `tint_color`, `tint_amount`, `layering`.

## Décisions verrouillées

Aucune pour l'instant : le plan n'est pas approuvé. À l'approbation, les réponses de l'auteur aux points O1 à O9 sont recopiées ici (D1 à Dn), et l'ADR-0353 les enregistre.

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/vfx-trail-element`**, créée depuis `main` `0a7d6145e`, worktree `D:/development/repo/CasaEngineMonogame-vfx-trail`. Ne jamais committer sur `main`. Si `main` a bougé avant le premier commit de code, s'arrêter et demander la base.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`, terminé par la ligne `Co-Authored-By` demandée par la session.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL). Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** avant de passer une tâche en ✅ dès que du code est touché (`dotnet build CasaEngine.MonoGame.sln`, et `dotnet build CasaEngine.Editor.MonoGame.sln` dès que l'éditeur ou ses services sont touchés) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` dès qu'une tâche touche du code testé. Si le build est impossible, la tâche reste 🧪 avec la raison écrite.
- **Verrou partagé** : avant tout build, test ou lancement, le fichier de verrou de la machine désigné par le coordinateur ne doit pas exister ; sinon attendre. Fermer tout ce qui est lancé.
- Si le code est écrit mais qu'une vérification visuelle ou manuelle manque, utiliser `🧪 Needs testing` et noter précisément ce qui manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier, jamais `git add -A` ni `git add .`.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- **Dépôt public** : aucun fichier, commit, nom d'asset ni capture ne nomme un jeu, une décompilation, un projet hôte, ni leurs techniques, personnages ou fichiers. Avant chaque commit : `git show HEAD | grep -niE` avec la liste de noms fournie par le coordinateur = 0.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds ; restaurer tout état GPU modifié ; le runtime ne dépend pas de l'éditeur ; sérialisation additive.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur, pas d'avertissement nouveau dans les fichiers touchés.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous les tests verts, dont les tests de base inchangés `VisualEffectLegacyBaselineTests`, `VisualEffectRenderClockBaselineTests`, `ParticleRenderClockBaselineTests`, `SkinnedMaterialRenderClockBaselineTests`.
- **Défaut bit pour bit** : chaque `.vfx` de `Projects/` (`fd -e vfx .`, huit fichiers de `Projects/SkinnedAnimationSample/Effects/` au 2026-12-21) relu puis réécrit donne les mêmes octets ; les paquets des particules existantes sont identiques champ par champ.
- `bash Tools/check-docs.sh --strict` : 0 erreur.
- Smoke : `EffectAssetDemo` avec l'échantillon de traînée (T4.1), et l'éditeur sur le `.vfx` d'exemple avec un clip d'aperçu (T3.3) ; ce qu'il faut regarder est écrit dans la tâche.

---

## Phase 0 — Décision

### ⏳ T0.1 — Équivalent moderne cité et ADR-0353

- Objectif : remplacer les lignes « de mémoire » du tableau « Équivalent moderne » par des faits cités (URL officielles de Unity, Unreal et Godot), recopier les réponses de l'auteur aux points ouverts dans « Décisions verrouillées », et écrire l'ADR-0353 `Proposed`.
- Fichiers : ce plan ; `docs/decisions/0353-visual-effect-trail-element.md` ; `docs/decisions/README.md`.
- Étapes :
  1. Lire les pages officielles de `TrailRenderer`, `LineRenderer` (Unity), du rendu ruban de Niagara et du notify de traînée (Unreal), de `GPUParticles3D` et `RibbonTrailMesh` (Godot) ; corriger le tableau ; un écart avec le format proposé devient un point ouvert et arrête la tâche.
  2. Écrire l'ADR avec le skill `adr` : contexte (aucun élément ne dessine un ruban), décision (élément `trail`, format v5, échantillonnage par pas, dessin par le renderer de particules, horloge de rendu), conséquences, écarts assumés.
  3. Ajouter la ligne de l'ADR à l'index.
- Validation : `bash Tools/check-docs.sh --strict` ; relecture D-23 du diff.
- Commit : `docs(decisions): record the visual effect trail element`

---

## Phase 1 — Format

### ⏳ T1.1 — Modèle, sérialisation v5 et validation de l'élément `trail`

- Objectif : le type `VisualEffectElementType.Trail` (ajouté **en dernier** dans l'énumération), la classe `VisualEffectTrailElement`, sa lecture et son écriture en version 5, et ses règles de validation ; aucun changement pour un fichier sans `trail`.
- Fichiers : `CasaEngine/Framework/Effects/VisualEffectElements.cs`, `VisualEffectAsset.cs` (`CurrentVersion = 5`, `TrailVersion = 5`), `Serialization/VisualEffectAssetJsonSerializer.cs`, `VisualEffectValidator.cs` ; `CasaEngine.Tests/Effects/VisualEffectAssetSerializationTests.cs`, nouveau `CasaEngine.Tests/Effects/VisualEffectTrailFormatTests.cs`.
- Étapes :
  1. `VisualEffectTrailElement` : `Anchor`, `Base`, `Tip`, `TextureAssetId`, `UvRect`, `TextureMode`, `SegmentLifetimeSeconds`, `MaxSamples`, `Blend`, `AgeColorStart`, `AgeColorEnd` (les noms C# suivent ceux du format) ; une petite énumération `VisualEffectTrailTextureMode`.
  2. `VisualEffectProperties.IsAllowed` : `Trail` admet `color`, `opacity`, `blend`, `visible`.
  3. Sérialisation : `SaveElementType` et `LoadElement` reçoivent `trail` explicitement (plus de `default` qui vaut `bound_meshes`) ; la sauvegarde écrit `version = 5` seulement si un `trail` existe, sinon la règle actuelle ; un `trail` lu sous une version inférieure à 5 donne l'erreur « requires visual effect version 5 » ; `bone_pose_sample` devient admis dans l'ancre d'un `trail` (`ValidateBonePoseSampleKeys`) ; clés par défaut omises à l'écriture (`uv_rect` plein, `texture_mode: stretch`, `max_samples: 16`, `blend: alpha`, pas de `age_color`).
  4. Validation : ancre à une seule cible, clés d'ancre refusées (O2), `base != tip`, valeurs finies, durée de vie > 0, `max_samples` dans ses bornes, `subtractive` refusé (valeur et clés de la piste `blend`), texture non vide si présente.
  5. Messages de chargement avec le chemin de la clé, comme les autres éléments.
- Validation : build des deux solutions ; tests : aller-retour d'un `trail` complet et d'un `trail` minimal (octets stables à la seconde écriture), refus sous la version 4, refus de chaque clé interdite, défauts ; **chaque `.vfx` de `Projects/` réécrit à l'octet près** (test qui énumère les fichiers) ; `VisualEffectLegacyBaselineTests` vert.
- Commit : `feat(effects): add the trail element to the visual effect format`

---

## Phase 2 — Runtime

### ⏳ T2.1 — Échantillonnage de la traînée au pas de l'effet

- Objectif : le runtime construit un `trail` au démarrage de l'effet, puis, à chaque pas actif, lit la pose rigide de l'os (ou de la racine) et ajoute la paire `base`/`tip` transformée à un anneau préalloué ; les segments vieillissent selon le temps de l'effet. Rien n'est encore dessiné.
- Fichiers : `CasaEngine/Framework/Effects/VisualEffectRuntime.cs` ; nouveau `CasaEngine/Framework/Effects/EffectTrailSamples.cs` (anneau : positions de base et de pointe, temps de l'effet de chaque échantillon, tête et nombre) ; `CasaEngine.Tests/Effects/VisualEffectRuntimeTests.cs` ou nouveau `VisualEffectTrailRuntimeTests.cs`.
- Étapes :
  1. `Build` : branche `VisualEffectTrailElement` ; résolution de l'ancre par `BuildAnchor` restreint (pas de décalage) ; anneau de `MaxSamples` alloué ici, jamais ensuite.
  2. `UpdateElement` : branche `Trail` explicite (plus de `default: ApplyBound`) ; au pas k actif, lecture par `TryReadRigidJoint` sur la pose choisie (`ReadBonePose`, repli signalé une fois) ou par la matrice rigide de la racine ; ajout de l'échantillon (temps k / c sur une horloge à pas, temps écoulé sinon).
  3. Premier pas actif : un seul échantillon, aucun segment.
  4. Ancre illisible : aucun échantillon ajouté, les segments existants continuent de vieillir, un avertissement une fois (comme `LostWarned`).
  5. Fin de l'élément : l'anneau est vidé ; un redémarrage de l'effet repart vide.
  6. Accès interne en lecture (nombre de segments vivants, coins d'un segment, âge) pour les tests et T2.2.
- Validation : build ; tests : un os qui tourne d'un angle connu par pas donne les coins attendus à 1e-5 près ; durée de vie d'un pas : au pas k seul le segment (k-1, k) est vivant ; durée de vie de trois pas ; anneau plein qui écrase le plus ancien ; `step_start` lit la pose du début du pas (montage d'ADR-0349) ; repli signalé une fois ; ancre perdue ; **aucune allocation** pendant 100 pas (`AllocationWindow`) ; un effet sans `trail` inchangé (tests existants verts).
- Commit : `feat(effects): sample trail elements at each effect step`

### ⏳ T2.2 — Dessin du ruban par le renderer de particules

- Objectif : les segments vivants sont dessinés comme des quadrilatères aux quatre coins donnés, dans la file des particules, triés avec elles, avec texture, UV, couleur, opacité, dégradé d'âge et mélange.
- Fichiers : `CasaEngine/Framework/Particles/Rendering/ParticleRenderPacket.cs` (champ `internal` d'un quadrilatère explicite, faux par défaut), `CasaEngine/Framework/Application/Components/ParticleRendererComponent.cs` (tampon des coins et UV des quadrilatères explicites, écrit avec les billboards) ; nouveau composant d'exécution `CasaEngine/Framework/Effects/EffectTrailComponent.cs` (racine de l'entité de l'élément, non sérialisé) ; `VisualEffectRuntime.cs` (`ApplyTrail` : pistes, mélange) ; tests `CasaEngine.Tests/Effects/VisualEffectTrailDrawTests.cs`, et un test sur appareil réel sur le modèle de `Rendering/StaticModelEffectGpuTests`.
- Étapes :
  1. Vérifier comment `StaticModelComponent` et `ParticleSystemComponent` sont créés hors registre par le runtime des effets, et faire de même pour `EffectTrailComponent` ; s'il faut une entrée de registre ou un identifiant de type, s'arrêter (O1).
  2. `EffectTrailComponent.Draw` : un paquet par segment vivant, position = centre du quadrilatère (tri par distance), couleur = `age_color` à l'âge × piste `color` × piste `opacity` ; capacité réservée au renderer à la construction (`ReserveCapacity`), rendue à la libération.
  3. Renderer : un paquet à quadrilatère explicite écrit ses quatre coins et ses UV au lieu du billboard ; tout autre paquet suit exactement le chemin actuel. Mélange : `alpha` → `ParticleBlendMode.Alpha`, `additive` → `Additive`. Profondeur : test sans écriture. Culling : aucun (double face).
  4. UV : `stretch` répartit u0..u1 selon l'âge des échantillons sur la durée de vie ; `repeat_per_segment` met tout le rectangle sur chaque segment.
  5. Boîte englobante de l'élément : celle des échantillons vivants, calculée sans allocation.
- Validation : build ; tests : coins et UV écrits pour les deux modes (fonction statique, sans appareil) ; paquets des particules existantes inchangés (`ParticleRenderClockBaselineTests` et un test qui compare les sommets d'un billboard avant et après) ; pixels d'un ruban additif sur fond noir sur un appareil réel ; aucune allocation au dessin ; états GPU restaurés (test existant du renderer vert).
- Commit : `feat(effects): draw trail segments with the particle renderer`

### ⏳ T2.3 — Traînée au temps de rendu de son horloge (ADR-0351)

- Objectif : un `trail` d'un effet sur une horloge du jeu dont l'ancre résout une horloge de rendu est dessiné par pas, comme les particules : à l'état P avant `Alpha = 1`, à l'état L ensuite ; sa libération attend le dessin de son dernier pas.
- Fichiers : `CasaEngine/Framework/Effects/EffectElementRenderState.cs` (pour un `trail` : nombre d'échantillons et tête de l'anneau, valeurs de couleur, d'opacité et de mélange à P et L, sans copie de l'anneau), `VisualEffectRuntime.cs` (`DrawOnRenderClock` pour le `trail`), `EffectTrailComponent.cs` ; tests `CasaEngine.Tests/Effects/VisualEffectRenderClockTests.cs`.
- Étapes :
  1. L'anneau garde au moins un échantillon de plus que les segments vivants, pour que l'état P (un pas plus tôt) reste dessinable ; sa capacité interne est `MaxSamples + 1`.
  2. Capture au commit : tête et nombre à L, P prend l'ancien L, même règle d'instant que les particules.
  3. Dessin par pas : les échantillons de l'état choisi, l'âge calculé au temps de cet état ; pas d'interpolation entre deux échantillons (O6).
  4. Fin : l'élément vit un commit de plus, comme les autres (`MarkEnded`, `IsDrawnToItsEnd`).
- Validation : build ; tests : au commit k, avant `Alpha = 1`, le segment dessiné est (k-2, k-1), ensuite (k-1, k) ; naissance au pas de départ sans segment ; disparition un commit après la fin ; sans horloge, le dessin est celui de la logique (`VisualEffectRenderClockBaselineTests` vert) ; aucune allocation au commit ni au dessin.
- Commit : `feat(effects): draw trail elements at the render time of their clock`

---

## Phase 3 — Éditeur

### ⏳ T3.1 — Services d'édition et diagnostic de l'aperçu

- Objectif : créer, modifier et supprimer un `trail` par `VisualEffectAssetEditing`, chaque modification annulable ; diagnostic de l'aperçu pour un `trail`.
- Fichiers : `CasaEngine.EditorServices/Effects/VisualEffectAssetEditing.cs`, `VisualEffectPreviewAssessment.cs` ; `CasaEngine.Tests/EditorServices/Effects/VisualEffectAssetEditingTests.cs`.
- Étapes :
  1. `AddElement(Trail)` : ancre sur `$actor` sans os, `base` (0, 0, 0), `tip` (0, 1, 0), durée de vie d'un dixième de seconde, valeurs par défaut du format.
  2. Opérations : cible, `child_path`, os, `bone_pose_sample`, `base`, `tip`, texture, `uv_rect`, `texture_mode`, durée de vie, `max_samples`, mélange, `age_color` (activer, couleurs) ; une modification refusée par le format laisse l'effet inchangé et rend la raison.
  3. Diagnostic : un `trail` sans os sur une cible sans maillage à squelette reste valide (racine) ; un os absent de l'entité d'aperçu bloque l'aperçu de l'élément avec la raison, sans placement neutre (la position neutre n'a pas de sens pour un ruban).
- Validation : build de l'éditeur ; tests d'édition, d'annulation et de refus.
- Commit : `feat(editor): edit trail elements of visual effects`

### ⏳ T3.2 — Inspecteur, timeline et graphe

- Objectif : bouton « Add trail », catégories de l'élément dans l'inspecteur, barre de vie dans l'Effect Timeline, nœud dans System Overview.
- Fichiers : `CasaEngine.Editor/Controls/VisualEffectAssetInspectorPanel.cs` (et les fichiers de timeline et de graphe que `rg "VisualEffectElementType\." CasaEngine.Editor --glob "*.cs"` désigne) ; `CasaEngine.Tests/Editor/Inspector/VisualEffectAssetInspectorPanelTests.cs`.
- Étapes :
  1. Bouton « Add trail » à côté des trois autres (`VisualEffectAssetInspectorPanel.cs:1280-1282`) ; nom de type `trail` dans `DescribeType`.
  2. Catégories : Binding (cible, child path, os, bone pose sample), Ribbon (base, tip, durée de vie, max samples), Appearance (texture, rectangle d'UV, mode d'UV, mélange, dégradé d'âge), Tracks (les quatre propriétés admises).
  3. La timeline et le graphe suivent le cas générique ; vérifier qu'aucun `switch` ne range le `trail` sous `bound_meshes`.
- Validation : build de l'éditeur ; tests du panneau : ajout, édition d'une ligne de chaque catégorie, annulation, propriété refusée absente du menu des pistes.
- Commit : `feat(editor): show trail elements in the visual effect inspector`

### ⏳ T3.3 — Aperçu avec le clip de remplacement

- Objectif : le ruban apparaît dans l'aperçu `.vfx`, échantillonné sur le clip de l'entité d'aperçu (ADR-0350), identique joué, pas à pas ou atteint par un déplacement de la tête de lecture.
- Fichiers : `CasaEngine.EditorServices/Effects/VisualEffectPreviewPlayback.cs` si besoin, `CasaEngine.Editor/Controls/VisualEffectPreviewViewport.cs` si besoin ; `CasaEngine.Tests/EditorServices/Effects/VisualEffectPreviewPlaybackTests.cs`.
- Étapes :
  1. Vérifier que la vue d'aperçu dessine par le même `ParticleRendererComponent` que le jeu ; sinon, s'arrêter et décrire l'écart.
  2. Vérifier que chaque redémarrage, recherche et boucle repart d'un anneau vide (l'effet est rejoué depuis le pas 0).
  3. Cadrage « Frame effect » : la boîte englobante du ruban compte.
- Validation : build de l'éditeur ; test : mêmes coins de segment au pas n atteint en lecture et par recherche ; 🧪 regard de l'auteur sur l'aperçu (ruban à la main de l'entité d'aperçu pendant un clip de course).
- Commit : `feat(editor): preview trail elements with the stand-in clip`

---

## Phase 4 — Échantillon, documentation, recette

### ⏳ T4.1 — Échantillon, démo et documentation

- Objectif : un `.vfx` d'exemple de traînée sur une main de l'entité d'exemple, joué par `EffectAssetDemo` et ouvrable dans l'éditeur ; documentation à jour.
- Fichiers : `Projects/SkinnedAnimationSample/Effects/HandTrail.vfx`, une texture de dégradé générique créée pour l'échantillon et son entrée de catalogue ; `CasaEngine.Demos/Demos/EffectAssetDemo.cs` (échantillon facultatif par variable d'environnement, comme les autres, `CASAENGINE_VFX_TRAIL_SAMPLE`) ; `docs/engine/visual-effects.md` (Elements, nouvelle section Trail, Editor, Demo and tests, Limits), `docs/engine/demos-check-notes.md`.
- Étapes :
  1. Écrire l'échantillon avec l'éditeur ou à la main, puis le relire et le réécrire : mêmes octets.
  2. Démo : le ruban suit la main pendant le clip de course à 15 pas par seconde, puis à 30 ; un mode additif et un mode alpha avec dégradé d'âge.
  3. Captures : trois images de la démo (premier pas sans segment, ruban d'un pas, ruban de plusieurs pas en `stretch`) et une de l'aperçu de l'éditeur, rangées hors du dépôt à l'emplacement donné par le coordinateur, citées dans la note de validation.
- Validation : build ; démo lancée et fermée ; `bash Tools/check-docs.sh --strict` ; 🧪 recette de l'auteur sur les captures.
- Commit : `docs(effects): document and demonstrate trail elements`

### ⏳ T4.2 — Vérification indépendante

- Objectif : un vérificateur relit le chantier contre ce plan et l'ADR-0353 : défaut bit pour bit, absence d'allocation, états GPU, horloge de rendu, D-23.
- Fichiers : ce plan (note de validation).
- Étapes :
  1. Lancer le vérificateur sur le diff `main..chantier/vfx-trail-element`.
  2. Corriger dans une tâche suivante tout écart confirmé.
- Validation : verdict CONFIRMED écrit sous la tâche.
- Commit : `docs(tasks): record trail element verification`

---

## Points ouverts

À trancher par l'auteur avant l'approbation. Chaque point porte une recommandation.

| Réf | Sujet | Recommandation | Tâche concernée |
|---|---|---|---|
| O1 | Où dessiner le ruban : (a) paquets à quadrilatère explicite dans le renderer de particules (champ `internal`, faux par défaut) ; (b) un nouveau renderer ajouté à la liste du pipeline de rendu ; (c) un modèle dynamique dessiné par le renderer des maillages statiques. | **(a)** : tri commun avec les particules transparentes, même shader et mêmes états GPU, aucun changement du pipeline ni d'API publique ; (b) touche l'architecture du pipeline, (c) un tampon de sommets par élément et pas de tri avec les particules. | T2.2 |
| O2 | Clés d'ancre admises pour un `trail`. | Seulement `target`, `child_path`, `bone`, `bone_pose_sample`. Une position fixe ou un centre de plusieurs entités ne bouge pas avec un os ; `offset` ferait double emploi avec `base` et `tip` ; `follow: false` donnerait un seul échantillon. | T1.1 |
| O3 | Repère de `base` et `tip` : axes rigides de l'os (sans échelle) ou matrice complète de l'os (avec l'échelle du maillage et de l'entité). | **Axes rigides, en mètres**, comme `offset_in_bone_space` (`TryReadRigidJoint`) : une entité mise à l'échelle ne change pas la longueur du ruban. À revoir si un besoin réel suit l'échelle. | T1.1, T2.1 |
| O4 | UV : sens de u et v, modes. | u le long du ruban (u0 au plus récent), v de la base à la pointe ; `stretch` par défaut (défaut de Unity) et `repeat_per_segment` ; rectangle inversable. Si un besoin a l'image tournée d'un quart, ajouter un booléen `uv_swap` dans T1.1 plutôt qu'un format à quatre coins. | T1.1, T2.2 |
| O5 | Unité de la durée de vie : secondes ou pas. | **Secondes**, comme tout le `.vfx` ; sur une horloge à pas, `1 / c` vaut exactement un pas grâce à la tolérance `StepSnapSeconds`. | T1.1, T2.1 |
| O6 | Tête du ruban : collée au dernier échantillon (par pas) ou suivant l'os interpolé à chaque image, avec lissage ou subdivision entre échantillons. | **Par pas, sans lissage**, comme les particules d'ADR-0351 ; une tête vivante et une subdivision (Catmull-Rom) sont hors périmètre, à ajouter en option si la recette montre un décalage visible avec la lame dessinée. | T2.3 |
| O7 | Borne de `max_samples`. | 2 à 256, défaut 16 ; la capacité réservée au renderer est `max_samples - 1` quadrilatères par élément. | T1.1 |
| O8 | Mélange `subtractive` et `multiply`. | Refuser `subtractive` pour un `trail` (le renderer de particules n'a pas cet état) ; ne pas exposer `multiply` (la piste `blend` est typée sur les modes des maillages). L'un ou l'autre s'ajoute plus tard sans changer le format existant. | T1.1, T2.2 |
| O9 | Largeur et couleur le long du ruban (courbe de largeur, dégradé sur la longueur). | Hors périmètre : la largeur est la distance base-pointe ; le dégradé d'âge `age_color` suffit au besoin de départ. | — |

## Hors périmètre

- Ruban porté par des particules (ruban de Niagara, traînée de particules de Godot) : une traînée par particule demande un historique par particule dans le système de particules.
- Courbe de largeur, dégradé sur la longueur, orientation face caméra d'une ligne, tube.
- Lissage, subdivision ou tête interpolée entre deux échantillons (O6).
- Échantillonnage par distance minimale (`minVertexDistance` de Unity).
- Mélange `subtractive` et `multiply` pour un `trail` (O8).
- Toute conversion d'asset par un projet hôte : ce plan livre le moyen générique du moteur.
