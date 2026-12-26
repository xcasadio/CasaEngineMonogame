# Plan agent IA — Élément de traînée (ruban) dans un `.vfx`

Plan d'exécution d'un nouvel élément `trail` des effets visuels `.vfx` (ADR-0351) : un ruban dessiné entre deux points fixés dans le repère d'un os ou d'une entité, échantillonnés à chaque pas de l'horloge de l'effet. Demande du coordinateur du 2026-12-21 : faire évoluer le moteur d'abord, aucun élément existant ne sachant dessiner ce besoin (diagnostic ci-dessous). ADR réservée : **ADR-0380**, aucune autre.

Ce plan est **approuvé** le 2026-12-21 (voir « Décisions verrouillées »). Révision 1 du 2026-12-21 après la vérification indépendante (verdict REVISE, corrections C1 à C7 appliquées) ; les points ouverts O1 à O10 portent la recommandation du vérificateur. L'approbation est donnée par le coordinateur, sur délégation de l'auteur, après la revue de clôture.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

Livrer un élément générique `trail` dans un `.vfx` :

- **Source** : une cible (nom ou `$rôle`, `child_path` admis), un os facultatif ; deux points `base` et `tip`, en mètres, dans les axes rigides de l'os (ou de la racine de l'entité sans os).
- **Échantillonnage** : à chaque pas de l'horloge de l'effet (ou à chaque avance sur le temps du monde), le runtime lit la pose de l'os (pose logique, ou début de pas avec `bone_pose_sample: step_start`, ADR-0376) et range la paire de points dans un anneau préalloué de `max_samples` échantillons.
- **Dessin** : un quadrilatère entre deux échantillons successifs, tant que le segment n'a pas dépassé `segment_lifetime_seconds` ; coins en coordonnées du monde ; texture facultative, sous-rectangle d'UV, mode d'UV le long du ruban, couleur et opacité par pistes de l'effet et dégradé facultatif selon l'âge, **par sommet** (chaque coin à l'âge de son échantillon) ; mélange `alpha` ou `additive` ; file de rendu, calque, tri et profondeur fixes (C4) ; trié avec les particules.
- **Horloge** : dessin au temps de rendu de l'horloge de l'effet (ADR-0378), par pas, comme les particules.
- **Éditeur** : ajout, édition, annulation, diagnostic et aperçu avec le clip de remplacement (ADR-0364, ADR-0377).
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
- **Ancre** (`EffectAnchorData`, `VisualEffectElements.cs` ; `AnchorState`, `VisualEffectRuntime.cs:1454-1572`) : résolution d'une cible, d'un `child_path` et d'un os (`CutsceneActionCoroutineFactory.TryGetJointSource`), lecture d'une pose rigide (`TryReadRigidJoint`, `:1597-1609`, qui retire l'échelle et le cisaillement), pose de début de pas (`ReadBonePose`, `:1558-1568`, ADR-0376) avec un repli signalé une fois.
- **Pistes** (`EffectTrack`, `VisualEffectProperties.IsAllowed`, `VisualEffectElements.cs:129-138`) : `color`, `opacity`, `blend`, `visible` sont évaluées au pas ou au temps (`Evaluate`, `VisualEffectRuntime.cs:948-949`).
- **Horloge de rendu** (`EffectElementRenderState`, ADR-0378) : un état P et L par pas, capturé au commit, sélectionné par `Alpha`, libération deux commits après la fin de la logique.
- **Renderer de particules** : file de paquets triés par file de rendu, couche et distance (`ParticleRenderPacketSorter.cs:81-106`), réservation de capacité par composant (`ReserveCapacity`, `ParticleRendererComponent.cs:136-145`), états GPU restaurés (`DrawPackets`), shader `TexturedPrimitive`, textures résolues par identifiant d'asset. `ParticleRenderPacket` porte déjà un champ `internal` (`MeshResources`).

### Écarts à corriger en passant

Plusieurs `switch` sur le type d'élément traitent tout ce qui n'est ni `mesh` ni `particles` comme `bound_meshes` : `DescribeElement` (`VisualEffectRuntime.cs:333-342`), `UpdateElement` (`:1015-1026`, `default: ApplyBound`), `SaveElementType` (`VisualEffectAssetJsonSerializer.cs:297-304`), et le nom du type dans l'inspecteur (`VisualEffectAssetInspectorPanel.cs:2240-2245`) ; s'y ajoutent `VisualEffectValidator.cs:457` et `VisualEffectAssetEditing.cs:29-31`. Un nouveau type doit avoir sa branche dans chacun ; T1.1 et T2.1 les listent par `rg "VisualEffectElementType\." --glob "*.cs"`.

## Équivalent moderne

Faits vérifiés en T0.1 le 2026-12-21 sur les pages officielles citées ; ce qui n'y est pas trouvé est écrit comme inconnu.

| Moteur | Outil | Ce qui est vérifié | Inconnu |
|---|---|---|---|
| Unity | `TrailRenderer` | Un point ajouté quand l'objet a parcouru `minVertexDistance` ; `emitting` suspend et reprend l'ajout de points ; `Clear()` retire tous les points, « useful for restarting a trail from a new position » ; `textureMode` du type `LineTextureMode`. Sources : [TrailRenderer](https://docs.unity3d.com/ScriptReference/TrailRenderer.html), [minVertexDistance](https://docs.unity3d.com/ScriptReference/TrailRenderer-minVertexDistance.html), [Clear](https://docs.unity3d.com/ScriptReference/TrailRenderer.Clear.html), [manuel](https://docs.unity3d.com/Manual/class-TrailRenderer.html). | La page de classe récente dit que `Clear()` empêche aussi l'ajout de nouveaux points, la page de la méthode ne le dit pas : sans effet ici (pas de `Clear`, O10). |
| Unity | `LineTextureMode` | `Stretch` (une fois sur toute la longueur), `Tile` (selon la longueur en unités du monde), `DistributePerSegment` (une fois sur la ligne, sommets supposés réguliers), `RepeatPerSegment` (une fois par segment), `Static` (les UV des points existants ne bougent pas quand des points s'ajoutent ou se retirent ; comportement de traînée). Source : [LineTextureMode](https://docs.unity3d.com/ScriptReference/LineTextureMode.html). | — |
| Unity | VFX Graph, Particle Strips | Le contexte Initialize choisit `Particle Strip` comme type de données, avec un nombre fixe de particules par bande ; la sortie ParticleStrip a un mode de tuilage `Stretch`, `Repeat Per Segment` ou `Custom`. Sources : [Initialize](https://docs.unity3d.com/Packages/com.unity.visualeffectgraph@12.0/manual/Context-Initialize.html), [Output ParticleStrip](https://docs.unity3d.com/Packages/com.unity.visualeffectgraph@17.0/manual/Context-OutputShaderGraphStrip.html). | — |
| Unreal | Notify d'état `Trail` | Notify d'état d'animation employé surtout avec les particules AnimTrail de Cascade ; un modèle de système de particules, un premier et un second nom de socket qui fixent les deux bouts de la traînée, une échelle de largeur. C'est le modèle le plus proche du besoin. Source : [Animation Notifies](https://dev.epicgames.com/documentation/unreal-engine/animation-notifies-in-unreal-engine). | Son pendant sous Niagara : la page ne cite que les notifies `Timed Niagara Effect` et `Advanced Timed Niagara Effect` ; aucune page officielle trouvée ne décrit une voie Niagara pour une traînée tirée entre deux sockets. |
| Unreal | Niagara, Ribbon Renderer | Les particules d'un ruban sont reliées dans l'ordre de leur âge ; mode d'orientation, réglages d'UV, tessellation, liaison des attributs position, largeur, couleur. Sources : [Render Module Reference](https://dev.epicgames.com/documentation/unreal-engine/render-module-reference-for-niagara-effects-in-unreal-engine), [UNiagaraRibbonRendererProperties](https://dev.epicgames.com/documentation/unreal-engine/API/Plugins/Niagara/UNiagaraRibbonRendererProperties?lang=en-US). | Le détail des modes d'UV. |
| Godot 4 | `GPUParticles3D` | `trail_enabled` active les traînées de particules par un système de skinning, prévu pour `RibbonTrailMesh` et `TubeTrailMesh` ; `trail_lifetime`, en secondes, défaut 0.3 ; le nombre de sections est réglé sur le maillage. Sources : [GPUParticles3D](https://docs.godotengine.org/en/stable/classes/class_gpuparticles3d.html), [3D Particle trails](https://docs.godotengine.org/en/stable/tutorials/3d/particles/trails.html). | — |
| Godot (latest) | `Trail3D` | **Correction du plan** : la documentation `latest` décrit un nœud natif `Trail3D` (dérivé de `Line3D`), arrivé en Godot 4.8, pour les effets autonomes comme un coup d'épée ; limite par temps (`Lifetime`) ou par longueur (`Max Length`) ; tuilage `Unit` (UV étiré sur toute la traînée) ou `Length` (taille d'UV fixe dans le monde) ; détail réglé par `Min Section Length`. Source : [Using Trail3D](https://docs.godotengine.org/en/latest/tutorials/3d/using_trail_3d.html). | La page de référence de la classe et la largeur ou les deux points du ruban : la page lue ne dit pas si la bande est tirée entre deux points du nœud. |

Aucun de ces faits ne s'écarte du format proposé : la durée de vie en secondes (O5) suit `TrailRenderer`, `trail_lifetime` et le mode `Time` de `Trail3D` ; `stretch` et `repeat_per_segment` (O4) sont `Stretch` et `RepeatPerSegment` de Unity, et les deux premiers modes de la sortie ParticleStrip ; la bande entre deux points d'un os suit le notify `Trail` d'Unreal. La correction sur `Trail3D` change le tableau, pas la conception.

Conclusion de conception : un composant de rendu de traînée générique, alimenté par deux points d'un os, avec une durée de vie en secondes et un mode d'UV du type de Unity, dessiné dans la file des transparents avec les particules. Écarts assumés, à justifier dans l'ADR : un échantillon par pas de l'horloge de l'effet plutôt qu'un échantillon par distance minimale (le pas est la cadence de la logique, ADR-0378) ; une bande entre deux points plutôt qu'une ligne avec une largeur (la largeur est la distance base-pointe) ; pas de lissage ni de subdivision entre deux échantillons (O6) ; pas d'équivalent de `Clear()` pour l'instant (O10).

## Limite : saut de l'ancre (C1, O10)

Un ruban relie chaque échantillon au précédent : un échantillon faux ne donne pas un point faux, comme pour une particule, mais un ou deux quadrilatères géants.

- **(a) Pose de début de pas et placement compensé.** Avec `bone_pose_sample: step_start`, la pose de début de pas est composée avec la matrice **courante** du maillage (`ReadBonePose`, `VisualEffectRuntime.cs:1558-1568`, puis `source.Mesh.WorldMatrixWithScale` dans `TryReadRigidJoint`, `:1606`, chemin que la traînée emprunte, et dans `TryReadPosition`, `:1540` ; ADR-0376). Au pas où la racine est replacée tout en étant compensée par la pose, l'échantillon combine la pose d'avant et la racine d'après : il est décalé de tout le saut, et la traînée dessine un segment de l'ancienne place à la place décalée, puis un autre au retour.
- **(b) Saut non compensé.** Une téléportation de l'ancre, ou un geste de durée nulle, donne un segment de l'ancienne place à la nouvelle, en logique.
- **Décision proposée (O10).** Limite écrite dans l'ADR-0380 et dans `docs/engine/visual-effects.md` (Limits), sans code, et un test qui fixe le comportement de (a) et de (b) (T2.1). La traînée n'est pas couplée au chantier du placement compensé (ADR-0379) : elle lit la pose de logique ou de début de pas, jamais le joint dessiné, et se dessine par pas. Une méthode publique `ClearTrail` ou une distance maximale entre deux échantillons ne s'ajoute que si un besoin réel suit.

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
- `texture_mode` : `stretch` (défaut : u de chaque échantillon réparti de u0 à u1 selon son âge rapporté à la durée de vie, u0 à l'âge 0, u1 à la durée de vie ; correction du 2026-12-21 après TRAIL-V, alignée sur le code, l'ADR-0380 et la doc) ou `repeat_per_segment` (chaque segment reçoit tout le rectangle) (O4).
- `segment_lifetime_seconds` : requis, strictement positif ; un segment est dessiné tant que l'âge de son échantillon le plus récent est inférieur à la durée de vie, à `EffectTrack.StepSnapSeconds` près (O5).
- `max_samples` : entier de 2 à 256 (borne à confirmer, O7), défaut 16 ; l'anneau garde les `max_samples` derniers échantillons, donc au plus `max_samples - 1` segments.
- `blend` : `alpha` (défaut) ou `additive` ; `subtractive` est refusé pour un `trail`, y compris dans une piste `blend` (O8).
- `age_color` : facultatif, dégradé linéaire rgba de l'âge 0 à la durée de vie, multiplié par les pistes `color` et `opacity` ; absent, blanc opaque. Il est évalué **par sommet** : les deux coins d'un échantillon prennent la couleur à l'âge de cet échantillon, donc le dégradé est continu le long du ruban, sans marches par segment (C5).
- Pistes admises : `color`, `opacity`, `blend`, `visible`. Refusées : `scale`, `tint_color`, `tint_amount`, `layering`.
- **Valeurs fixes, sans clé (C4)** : file de rendu 3000 et calque 0, défauts d'un renderer de `.particle` (`ParticleEmitterDefinition.cs:520-522`) ; tri `Distance` (le défaut d'un `.particle` est `None`, `:514`) ; test de profondeur sans écriture (`:516-518`). Les clés `render_queue`, `layer` et `sort_mode` d'un `.particle` (`ParticleEffectAssetJsonSerializer.cs:732-736`) ne s'ajoutent à un `trail` que si un besoin suit.
- **Repère (C2)** : les échantillons sont en coordonnées du monde. L'entité de l'élément reste à l'identité, et le dessin n'applique ni sa racine ni la racine interpolée par l'horloge de rendu (ADR-0378 : « placed by the drawn root » vaut pour les particules, pas pour la traînée).

## Décisions verrouillées

**Approbation** : le coordinateur approuve ce plan le 2026-12-21 sur délégation explicite de l'auteur (« Approuvé les plan de manière autonome »), après la revue de clôture (verdict APPROVE), et lance l'exécution. Les choix D1 à D10 reprennent les recommandations du vérificateur pour O1 à O10 (source : délégation de l'auteur, recommandations du vérificateur).

- **D1 (O1)** : le ruban est dessiné par le renderer de particules, en paquets à quadrilatère explicite (C4 à C6) : valeurs de tri fixes, couleur par coin, un indice `internal` vers un tampon à part.
- **D2 (O2)** : l'ancre d'un `trail` n'admet que `target`, `child_path`, `bone` et `bone_pose_sample`.
- **D3 (O3)** : `base` et `tip` sont en mètres dans les axes rigides de l'os, comme `offset_in_bone_space`.
- **D4 (O4)** : u le long du ruban (u0 au plus récent), v de la base à la pointe ; `stretch` par défaut et `repeat_per_segment` ; rectangle inversable ; pas de `uv_swap` sauf si la recette le demande.
- **D5 (O5)** : la durée de vie se compte en secondes, à `StepSnapSeconds` près.
- **D6 (O6)** : dessin par pas, sans lissage ni tête interpolée.
- **D7 (O7)** : `max_samples` de 2 à 256, défaut 16 ; anneau interne de `max_samples + 1` ; capacité réservée au renderer de `max_samples` paquets et quadrilatères.
- **D8 (O8)** : mélanges `alpha` et `additive` seulement.
- **D9 (O9)** : largeur et couleur le long du ruban hors périmètre.
- **D10 (O10)** : le saut de l'ancre est une limite écrite (ADR-0380, `visual-effects.md`) et fixée par deux tests `_IsAKnownLimit` ; aucun couplage au placement compensé.
- **R1 (revue de clôture)** : le paquet d'une traînée ne passe pas par `ParticleRenderPacketExtractor`, seul à calculer `DistanceToCameraSquared` (`ParticleRenderPacketExtractor.cs:97`) ; `EffectTrailComponent` calcule lui-même la distance au carré entre le centre du quadrilatère et la caméra (T2.2).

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
- `python -I Tools/check_docs.py --strict` : 0 erreur.
- Smoke : `EffectAssetDemo` avec l'échantillon de traînée (T4.1), et l'éditeur sur le `.vfx` d'exemple avec un clip d'aperçu (T3.3) ; ce qu'il faut regarder est écrit dans la tâche.

---

## Phase 0 — Décision

### ✅ T0.1 — Équivalent moderne cité et ADR-0380

- Objectif : remplacer les lignes « de mémoire » du tableau « Équivalent moderne » par des faits cités (URL officielles de Unity, Unreal et Godot), recopier les réponses de l'auteur aux points ouverts dans « Décisions verrouillées », et écrire l'ADR-0380 `Proposed`.
- Fichiers : ce plan ; `docs/decisions/0380-visual-effect-trail-element.md` ; `docs/decisions/README.md`.
- Étapes :
  1. Lire les pages officielles de `TrailRenderer`, `LineRenderer` (Unity), du rendu ruban de Niagara et du notify de traînée (Unreal), de `GPUParticles3D` et `RibbonTrailMesh` (Godot) ; corriger le tableau ; un écart avec le format proposé devient un point ouvert et arrête la tâche. Points à vérifier un par un (C7) :
     - Unity : la liste de `LineTextureMode` (dont `Static` dans les versions récentes) ; `TrailRenderer.emitting` et `TrailRenderer.Clear()` ;
     - Unity : la forme de l'API des « Particle Strips » de VFX Graph ;
     - Unreal : `AnimNotifyState_Trail` comme émetteur de Cascade, son état sous Niagara, et la voie Niagara recommandée pour une traînée d'arme alimentée par deux sockets ;
     - Godot 4 : `GPUParticles3D.trail_enabled` et `trail_lifetime` avec `RibbonTrailMesh` et `TubeTrailMesh` ; l'absence d'un nœud `Trail3D` natif.
  2. Écrire l'ADR avec le skill `adr` : contexte (aucun élément ne dessine un ruban), décision (élément `trail`, format v5, échantillonnage par pas, coins en coordonnées du monde, dessin par le renderer de particules avec valeurs de tri fixes et couleur par sommet, horloge de rendu), conséquences, écarts assumés, limite du saut de l'ancre (O10).
  3. Ajouter la ligne de l'ADR à l'index.
- Validation : `bash Tools/check-docs.sh --strict` ; relecture D-23 du diff.
- Commit : `docs(decisions): record the visual effect trail element`
- Note de validation (2026-12-21) : pages officielles lues et citées dans « Équivalent moderne » ; une correction (le nœud `Trail3D` de Godot 4.8, documentation `latest`) change le tableau sans s'écarter du format ; l'ADR-0380 `Proposed` et sa ligne d'index sont écrites ; `check-docs --strict` sans erreur ; D-23 : 0 ligne.

---

## Phase 1 — Format

### ✅ T1.1 — Modèle, sérialisation v5 et validation de l'élément `trail`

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
- Note de validation (2026-12-21) : build de `CasaEngine.sln` et `CasaEngine.Editor.sln` sans erreur ; `CasaEngine.Tests` : 13 546 réussis sur 13 547, le seul échec (`OpenAlCallbackDeviceLossTests`, attente de 37 ms) passe relancé seul ; 43 tests dans `VisualEffectTrailFormatTests.cs` (le fichier de sérialisation existant n'a pas eu à changer). Les huit `.vfx` de `Projects/` sont écrits à la main : la sortie du sérialiseur n'est pas égale à leurs octets, même au commit de base. Le test épingle donc l'empreinte SHA-256 de la sortie du sérialiseur au commit de base `0a7d6145e`, mesurée sur un build de ce commit et égale à celle de la branche pour les huit fichiers. Il vérifie aussi que la version ne change pas et que deux écritures donnent les mêmes octets. Jusqu'à T2.1, un effet qui contient un `trail` refuse de démarrer (« unknown element type »). Les sous-modules `MGUI` et `NvgSharp` ont été initialisés dans le worktree, à leurs pointeurs, sans changement.

---

## Phase 2 — Runtime

### ✅ T2.1 — Échantillonnage de la traînée au pas de l'effet

- Objectif : le runtime construit un `trail` au démarrage de l'effet, puis, à chaque pas actif, lit la pose rigide de l'os (ou de la racine) et ajoute la paire `base`/`tip` transformée à un anneau préalloué ; les segments vieillissent selon le temps de l'effet. Rien n'est encore dessiné.
- Fichiers : `CasaEngine/Framework/Effects/VisualEffectRuntime.cs` ; nouveau `CasaEngine/Framework/Effects/EffectTrailSamples.cs` (anneau : positions de base et de pointe, temps de l'effet de chaque échantillon, tête et nombre) ; `CasaEngine.Tests/Effects/VisualEffectRuntimeTests.cs` ou nouveau `VisualEffectTrailRuntimeTests.cs`.
- Étapes :
  1. `Build` : branche `VisualEffectTrailElement` ; résolution de l'ancre par `BuildAnchor` restreint (pas de décalage) ; anneau de `MaxSamples` alloué ici, jamais ensuite.
  2. `UpdateElement` : branche `Trail` explicite (plus de `default: ApplyBound`) ; au pas k actif, lecture par `TryReadRigidJoint` sur la pose choisie (`ReadBonePose`, repli signalé une fois) ou par la matrice rigide de la racine ; ajout de l'échantillon (temps k / c sur une horloge à pas, temps écoulé sinon).
  3. Premier pas actif : un seul échantillon, aucun segment.
  4. Ancre illisible : aucun échantillon ajouté, les segments existants continuent de vieillir, un avertissement une fois (comme `LostWarned`).
  5. Fin de la logique de l'élément (C3) : plus aucun échantillon n'est ajouté, mais l'anneau garde ses données ; il n'est vidé qu'à la libération de l'élément (immédiate sans horloge, différée sous horloge, T2.3) ou au redémarrage de l'effet, qui repart vide. Sinon l'état P du dernier commit n'aurait plus de données à dessiner.
  6. Accès interne en lecture (nombre de segments vivants, coins d'un segment, âge) pour les tests et T2.2.
  7. Saut de l'ancre (C1, O10) : aucun traitement ; le comportement est fixé par des tests et écrit comme limite.
- Validation : build ; tests : un os qui tourne d'un angle connu par pas donne les coins attendus à 1e-5 près ; durée de vie d'un pas : au pas k seul le segment (k-1, k) est vivant ; durée de vie de trois pas ; anneau plein qui écrase le plus ancien ; `step_start` lit la pose du début du pas (montage d'ADR-0376) ; repli signalé une fois ; ancre perdue ; après la fin de la logique, l'anneau garde ses échantillons jusqu'à la libération (C3) ; **limite C1** : (a) au pas où la racine du maillage saute de d en étant compensée par la pose de début de pas, l'échantillon `step_start` est décalé de d et le segment qui le touche relie l'ancienne et la nouvelle place, (b) une téléportation de l'ancre donne un segment entre les deux places ; le nom des deux tests dit qu'ils fixent une limite connue (suffixe `_IsAKnownLimit`) et leur commentaire cite ADR-0380 ; **aucune allocation** pendant 100 pas (`AllocationWindow`) ; un effet sans `trail` inchangé (tests existants verts).
- Commit : `feat(effects): sample trail elements at each effect step`
- Note de validation (2026-12-21) : build de `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` sans erreur ; `CasaEngine.Tests` : 13 559 sur 13 559. Les 12 nouveaux tests sont dans `VisualEffectTrailRuntimeTests.cs`, partie de `VisualEffectRuntimeTests`, devenue `partial`, pour réutiliser son montage. Les deux tests `_IsAKnownLimit` citent ADR-0380. Le runtime expose `GetTrailSamples` et le directeur `FindEffect`, tous deux `internal`, pour les tests. C3 (l'anneau gardé après la fin de la logique jusqu'à la libération) n'existe qu'avec une horloge de rendu : sans horloge, l'élément est libéré à sa fin et l'anneau vidé (testé ici). Le cas avec horloge est testé en T2.3. Un test pose l'os par une seule pose locale réutilisée : une pose neuve de même version est ignorée par `SkeletonPoseModel.UpdateFromLocalPose`.

### ✅ T2.2 — Dessin du ruban par le renderer de particules

- Objectif : les segments vivants sont dessinés comme des quadrilatères aux quatre coins donnés, dans la file des particules, triés avec elles, avec texture, UV, couleur, opacité, dégradé d'âge et mélange.
- Fichiers : `CasaEngine/Framework/Particles/Rendering/ParticleRenderPacket.cs` (un seul champ `internal`, l'indice d'un quadrilatère explicite, −1 par défaut), `CasaEngine/Framework/Application/Components/ParticleRendererComponent.cs` (tampon à part des coins, UV et couleurs par coin des quadrilatères explicites, réservé par `ReserveCapacity`, lu à l'écriture des sommets) ; nouveau composant d'exécution `CasaEngine/Framework/Effects/EffectTrailComponent.cs` (racine de l'entité de l'élément, non sérialisé) ; `VisualEffectRuntime.cs` (`ApplyTrail` : pistes, mélange) ; tests `CasaEngine.Tests/Effects/VisualEffectTrailDrawTests.cs`, et un test sur appareil réel sur le modèle de `Rendering/StaticModelEffectGpuTests`.
- Étapes :
  1. Vérifier comment `StaticModelComponent` et `ParticleSystemComponent` sont créés hors registre par le runtime des effets, et faire de même pour `EffectTrailComponent` ; s'il faut une entrée de registre ou un identifiant de type, s'arrêter (O1).
  2. `EffectTrailComponent.Draw` : un paquet par segment vivant ; position = centre du quadrilatère (tri par distance) ; quatre coins en coordonnées du monde, sans la matrice de la racine (C2) ; couleur de chaque coin = `age_color` à l'âge de son échantillon × piste `color` × piste `opacity` (C5), écrite avec les coins et les UV dans le tampon à part du renderer ; le paquet ne porte que l'indice de son quadrilatère (C6). Valeurs fixes du paquet (C4) : `RenderQueue = 3000`, `Layer = 0`, `SortMode = Distance`, `DepthTest = true`, `DepthWrite = false`, comme les défauts d'un renderer de `.particle` (`ParticleEmitterDefinition.cs:514-522`) sauf le tri. Capacité réservée au renderer à la construction (`ReserveCapacity`) : `MaxSamples` paquets et quadrilatères, ce qui couvre aussi l'état P de T2.3 ; rendue à la libération.
  3. Renderer : un paquet dont l'indice de quadrilatère n'est pas −1 écrit les quatre sommets lus dans le tampon à part au lieu du billboard ; tout autre paquet suit exactement le chemin actuel. `ParticleRenderPacket` est une `struct` publique copiée par le tri : il gagne un `int`, pas quatre `Vector3`, quatre `Vector2` et quatre couleurs. Mélange : `alpha` → `ParticleBlendMode.Alpha`, `additive` → `Additive`. Culling : aucun (`CullNone` déjà posé par `DrawPackets`, double face).
  4. UV : `stretch` répartit u0..u1 selon l'âge des échantillons sur la durée de vie ; `repeat_per_segment` met tout le rectangle sur chaque segment.
  5. Boîte englobante de l'élément : celle des échantillons vivants, calculée sans allocation.
- Validation : build ; tests : coins, UV et couleurs par coin écrits pour les deux modes (fonction statique, sans appareil), dégradé d'âge continu d'un segment au suivant (même couleur au coin partagé) ; valeurs fixes de file, calque, tri et profondeur des paquets ; un ruban trié entre deux particules selon la distance ; paquets des particules existantes inchangés, indice −1 (`ParticleRenderClockBaselineTests` et un test qui compare les sommets d'un billboard avant et après) ; pixels d'un ruban additif sur fond noir sur un appareil réel ; aucune allocation au dessin ; états GPU restaurés (test existant du renderer vert).
- Commit : `feat(effects): draw trail segments with the particle renderer`
- Note de validation (2026-12-21) : build de `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` sans erreur. `CasaEngine.Tests` : 13 571 sur 13 572 ; le seul échec, `CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate` (allocations, instable), passe relancé seul. Une première série avait aussi `MoveRelativeCutsceneActionTests.AMissingTarget…` et `CharacterControllerSolidTests…DoesNotAllocate` en échec : les deux passent seuls et dans la seconde série. Les tests de dessin sont dans `VisualEffectTrailDrawTests.cs` (10, dont 2 sur appareil réel) : coins, UV et couleurs par coin des deux modes, rectangle inversé, dégradé continu au coin partagé, indice −1 d'un paquet de particule, ruban trié entre deux particules. Les deux tests sur appareil vérifient un ruban additif sur fond noir, et les pixels d'un billboard, identiques avec et sans quadrilatère explicite dans le même `Flush`. Trois autres tests sont dans `VisualEffectTrailRuntimeTests.cs` : valeurs fixes des paquets, distance calculée par le composant (R1), pistes `color`, `opacity`, `blend` et `visible`, capacité rendue à la sortie de l'entité, aucune allocation sur cinq dessins. `ParticleRenderClockBaselineTests` et les tests du renderer restent verts. Écart de forme : une `struct` vaut 0 par défaut. Le champ interne `ExplicitQuad` vaut donc 0 pour un billboard ou un maillage, et n + 1 pour le quadrilatère n. `ExplicitQuadIndex` rend −1 hors ruban : c'est l'indice du plan et de l'ADR-0380. Un quadrilatère explicite sans texture est dessiné avec une texture blanche 1×1 ; un billboard sans texture garde le damier de repli. Les deux ne sont pas dans le même lot. `EffectTrailComponent.Clone` rend une copie sans échantillons, qui ne dessine rien, au lieu de lever une exception : une entité se copie avec sa racine. Aucun registre n'est nécessaire (étape 1) : le runtime crée le composant et son entité comme ceux d'un `mesh` (`CreateEntity`).

### ✅ T2.3 — Traînée au temps de rendu de son horloge (ADR-0378)

- Objectif : un `trail` d'un effet sur une horloge du jeu dont l'ancre résout une horloge de rendu est dessiné par pas, comme les particules : à l'état P avant `Alpha = 1`, à l'état L ensuite ; sa libération attend le dessin de son dernier pas.
- Fichiers : `CasaEngine/Framework/Effects/EffectElementRenderState.cs` (pour un `trail` : nombre d'échantillons et tête de l'anneau, valeurs de couleur, d'opacité et de mélange à P et L, sans copie de l'anneau), `VisualEffectRuntime.cs` (`DrawOnRenderClock` pour le `trail`), `EffectTrailComponent.cs` ; tests `CasaEngine.Tests/Effects/VisualEffectRenderClockTests.cs`.
- Étapes :
  1. L'anneau garde au moins un échantillon de plus que les segments vivants, pour que l'état P (un pas plus tôt) reste dessinable ; sa capacité interne est `MaxSamples + 1`.
  2. Capture au commit : tête et nombre à L, P prend l'ancien L, même règle d'instant que les particules.
  3. Dessin par pas : les échantillons de l'état choisi, l'âge calculé au temps de cet état ; pas d'interpolation entre deux échantillons (O6).
  4. Repère (C2) : `DrawOnRenderClock` attache la racine de l'élément à l'horloge (`state.Root.AttachRenderInterpolation(clock)`, `VisualEffectRuntime.cs:553`) comme pour les autres éléments, mais le dessin de la traînée n'utilise ni la transformée logique ni la transformée dessinée de cette racine : les coins sont en coordonnées du monde.
  5. Fin : l'élément vit un commit de plus, comme les autres (`MarkEnded`, `IsDrawnToItsEnd`) ; l'anneau gardé à la fin de la logique (T2.1 étape 5) fournit l'état P de ce dernier commit, et n'est vidé qu'à `Release`.
- Validation : build ; tests : au commit k, avant `Alpha = 1`, le segment dessiné est (k-2, k-1), ensuite (k-1, k) ; naissance au pas de départ sans segment ; le dernier pas est dessiné après la fin de la logique, puis plus rien après la libération (C3) ; une racine d'élément posée ailleurs, en logique ou par l'horloge, ne déplace pas le ruban (C2) ; sans horloge, le dessin est celui de la logique (`VisualEffectRenderClockBaselineTests` vert) ; aucune allocation au commit ni au dessin.
- Commit : `feat(effects): draw trail elements at the render time of their clock`
- Note de validation (2026-12-21) : build de `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` sans erreur. `CasaEngine.Tests` : 13 577 sur 13 578 ; le seul échec, `TriangleMeshCollisionFieldSamplingTests.Sampling_allocates_nothing` (allocations, instable), passe relancé seul. Cinq tests dans `VisualEffectRenderClockTests.cs` (section « Trail ») : au commit k, les segments jusqu'à (k-2, k-1) avant `Alpha = 1`, puis jusqu'à (k-1, k) ; naissance sans segment ; dernier pas dessiné après la fin de la logique, puis entité retirée et anneau vidé à la libération (C3) ; racine déplacée et tournée sans effet sur le ruban, dans la portée et hors d'elle (C2) ; sans horloge, le dessin de la logique ; aucune allocation sur deux commits et quatre dessins. `VisualEffectRenderClockBaselineTests` reste vert. `EffectElementRenderState` reçoit le composant du ruban et garde, à P et L, un `EffectTrailDrawnState` : la vue de l'anneau, le temps de l'effet, la couleur, l'opacité et le mélange. L'anneau n'est pas copié. Ajout hors étapes : la vue porte le nombre d'échantillons reçus par l'anneau, et `EffectTrailSamples.Readable` retire d'une vue ceux écrasés ou oubliés depuis qu'elle a été prise. Si le directeur fait plusieurs pas entre deux commits, l'état P perd ses plus vieux segments au lieu de lire des échantillons écrasés. Un test de `VisualEffectTrailDrawTests.cs` le vérifie.

---

## Phase 3 — Éditeur

### ✅ T3.1 — Services d'édition et diagnostic de l'aperçu

- Objectif : créer, modifier et supprimer un `trail` par `VisualEffectAssetEditing`, chaque modification annulable ; diagnostic de l'aperçu pour un `trail`.
- Fichiers : `CasaEngine.EditorServices/Effects/VisualEffectAssetEditing.cs`, `VisualEffectPreviewAssessment.cs` ; `CasaEngine.Tests/EditorServices/Effects/VisualEffectAssetEditingTests.cs`.
- Étapes :
  1. `AddElement(Trail)` : ancre sur `$actor` sans os, `base` (0, 0, 0), `tip` (0, 1, 0), durée de vie d'un dixième de seconde, valeurs par défaut du format.
  2. Opérations : cible, `child_path`, os, `bone_pose_sample`, `base`, `tip`, texture, `uv_rect`, `texture_mode`, durée de vie, `max_samples`, mélange, `age_color` (activer, couleurs) ; une modification refusée par le format laisse l'effet inchangé et rend la raison.
  3. Diagnostic : un `trail` sans os sur une cible sans maillage à squelette reste valide (racine) ; un os absent de l'entité d'aperçu bloque l'aperçu de l'élément avec la raison, sans placement neutre (la position neutre n'a pas de sens pour un ruban).
- Validation : build de l'éditeur ; tests d'édition, d'annulation et de refus.
- Commit : `feat(editor): edit trail elements of visual effects`
- Note de validation (2026-12-21) : build de `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` sans erreur. `CasaEngine.Tests` : 13 598 sur 13 599 ; le seul échec, `CharacterControllerSolidTests…DoesNotAllocate` (allocations, instable), passe relancé seul. Les opérations de l'étape 2 passent par une seule méthode, `VisualEffectAssetEditing.TryEditTrail(asset, index, change, out error)`. Elle fait la modification sur une copie de l'élément et valide l'effet avec cette copie. Elle refuse la modification si la validation ajoute un problème sous le chemin de l'élément, et rend ce problème avec son chemin. Les règles sont donc celles du format, sans seconde liste ; un problème que l'élément avait déjà ne refuse pas une modification. `CollectRoles` lit l'ancre d'un `trail`. Le diagnostic de l'aperçu connaît l'ancre d'un `trail` : message `step_start`, description de l'élément. Il l'exclut du repli à la position neutre. Tests : 20 dans `VisualEffectAssetEditingTests.cs` (défauts, chaque modification admise, 14 refus, problème déjà présent, place sans `trail`, annulation par l'instantané), et 2 dans `VisualEffectPreviewPlaybackTests.cs` (`trail` sans os sur une entité sans maillage à squelette : prêt ; os absent : bloqué, sans position neutre). Incident : un build et une courte série de tests ont été lancés pendant qu'une autre tâche tenait `redux.lock`. Les deux ont été refaits après la libération du verrou ; ce sont ces résultats qui figurent ici.

### ✅ T3.2 — Inspecteur, timeline et graphe

- Objectif : bouton « Add trail », catégories de l'élément dans l'inspecteur, barre de vie dans l'Effect Timeline, nœud dans System Overview.
- Fichiers : `CasaEngine.Editor/Controls/VisualEffectAssetInspectorPanel.cs` (et les fichiers de timeline et de graphe que `rg "VisualEffectElementType\." CasaEngine.Editor --glob "*.cs"` désigne) ; `CasaEngine.Tests/Editor/Inspector/VisualEffectAssetInspectorPanelTests.cs`.
- Étapes :
  1. Bouton « Add trail » à côté des trois autres (`VisualEffectAssetInspectorPanel.cs:1280-1282`) ; nom de type `trail` dans `DescribeType`.
  2. Catégories : Binding (cible, child path, os, bone pose sample), Ribbon (base, tip, durée de vie, max samples), Appearance (texture, rectangle d'UV, mode d'UV, mélange, dégradé d'âge), Tracks (les quatre propriétés admises).
  3. La timeline et le graphe suivent le cas générique ; vérifier qu'aucun `switch` ne range le `trail` sous `bound_meshes`.
- Validation : build de l'éditeur ; tests du panneau : ajout, édition d'une ligne de chaque catégorie, annulation, propriété refusée absente du menu des pistes.
- Commit : `feat(editor): show trail elements in the visual effect inspector`
- Note de validation (2026-12-21) : build de `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` sans erreur. `CasaEngine.Tests` : 13 602 sur 13 603 ; le seul échec, `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate` (allocations, instable), passe relancé seul. `bash Tools/check-docs.sh --strict` : 0 violation. Le bouton « Add trail » suit les trois autres. Un `trail` a dans System Overview les nœuds Binding, Ribbon, Appearance et Tracks, et l'inspecteur les mêmes catégories : Binding (cible, child path, os, et bone pose sample quand l'ancre a une source de pose d'os, comme pour les autres éléments), Ribbon (base, tip, durée de vie, max samples), Appearance (texture par un sélecteur d'asset `texture`, rectangle d'UV en `Vector4`, mode d'UV, mélange, dégradé d'âge ; les deux couleurs n'apparaissent que si le dégradé est actif). Chaque ligne modifie l'élément par `VisualEffectAssetEditing.TryEditTrail` (T3.1) : une valeur que le format refuse laisse l'effet inchangé, sans entrée d'historique, et la raison s'affiche sur la ligne. `DescribeType` nomme désormais chaque type explicitement (`bound meshes` n'est plus le cas par défaut). La timeline (`VisualEffectTimelineProjection`) ne distingue aucun type : la barre de vie d'un `trail` est celle du cas générique ; `rg` ne trouve aucun `switch` qui range le `trail` sous `bound_meshes`. Tests : 4 dans `VisualEffectAssetInspectorPanelTests.cs` (ajout et ses nœuds, une ligne de chaque catégorie modifiée puis annulée, trois valeurs refusées sans changement ni historique, menu des pistes limité aux quatre propriétés admises).

### ✅ T3.3 — Aperçu avec le clip de remplacement

- Objectif : le ruban apparaît dans l'aperçu `.vfx`, échantillonné sur le clip de l'entité d'aperçu (ADR-0377), identique joué, pas à pas ou atteint par un déplacement de la tête de lecture.
- Fichiers : `CasaEngine.EditorServices/Effects/VisualEffectPreviewPlayback.cs` si besoin, `CasaEngine.Editor/Controls/VisualEffectPreviewViewport.cs` si besoin ; `CasaEngine.Tests/EditorServices/Effects/VisualEffectPreviewPlaybackTests.cs`.
- Étapes :
  1. Vérifier que la vue d'aperçu dessine par le même `ParticleRendererComponent` que le jeu ; sinon, s'arrêter et décrire l'écart.
  2. Vérifier que chaque redémarrage, recherche et boucle repart d'un anneau vide (l'effet est rejoué depuis le pas 0).
  3. Cadrage « Frame effect » : la boîte englobante du ruban compte.
- Validation : build de l'éditeur ; test : mêmes coins de segment au pas n atteint en lecture et par recherche ; 🧪 regard de l'auteur sur l'aperçu (ruban à la main de l'entité d'aperçu pendant un clip de course).
- Commit : `feat(editor): preview trail elements with the stand-in clip`
- Note de validation (2026-12-21) : build de `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` sans erreur. `CasaEngine.Tests` : 13 604 sur 13 606 ; les deux échecs, `CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate` (allocations) et `OpenAlCallbackDeviceLossTests` (temps), instables, passent relancés seuls. `bash Tools/check-docs.sh --strict` : 0 violation. Étape 1, lue dans le code : l'aperçu joue l'effet par le même `VisualEffectRuntime` que le jeu, dans un monde dont le jeu est l'hôte de l'éditeur ; `EffectTrailComponent` y prend le `ParticleRendererComponent` du jeu par `World.Game.GetGameComponent`, comme `ParticleSystemComponent`. Aucun écart. Étape 2 : un redémarrage (`Start`), la boucle propre à la lecture et une recherche repartent du pas 0 : `Start` arrête l'effet, dont l'entité du `trail` est retirée, et le rejoue ; le nouvel élément a un anneau neuf. La vue redémarre l'effet avant toute recherche en arrière (`VisualEffectPreviewViewport.Update`). Étape 3 : `EffectTrailComponent.TryGetLivingBounds` rend la boîte des segments vivants au dernier pas de la logique, et `GetBoundingBox` s'en sert ; `VisualEffectPreviewPlayback.TryGetTrailBounds(entity, out bounds)`, public, l'expose à l'éditeur, qui n'a pas accès aux types internes du moteur. « Frame effect » (`TryGetEffectBounds`) compte cette boîte ; un `trail` sans segment ne compte pas. Tests : 3 dans `VisualEffectPreviewPlaybackTests.cs` : mêmes bases et pointes des segments vivants au pas 5, joué pas à pas, en lecture continue et atteint par une recherche, avec le clip `Reach` qui déplace la main ; redémarrage et boucle repartent d'un anneau d'un seul échantillon, et le redémarrage redonne les mêmes coins au pas 3 ; boîte du ruban qui contient chaque coin, aucune boîte sans segment ni pour une autre entité. 🧪 Reste le regard de l'auteur sur l'aperçu dans l'éditeur (ruban à la main de l'entité d'aperçu pendant un clip de course) ; la capture de l'aperçu est prévue en T4.1.
- Recette de l'auteur du 2026-12-21, faite sur les captures du vérificateur (`D:/development/r7-runs/vfx-trail-20261221/verify/`) et de l'aperçu (`D:/development/r7-runs/vfx-trail-20261221/preview/`, rapport TRAIL-PREVIEW-CAPS), citée mot pour mot : « Recette OK, fusionne — J'intègre main afb2c59a5 dans la branche (le seul conflit est dans l'index des décisions), je relance les tests, puis je fusionne dans main du moteur, en local, sans pousser. » Les captures de l'aperçu montrent, pilotés dans l'éditeur avec `AnchorPoseRig`, 15 pas/s et `Soldier_Run` en boucle : aucun ruban au pas 0, les deux rubans en lecture, pas à pas, après Restart (traînée vidée) et après une recherche en avant puis en arrière, et Frame effect.

---

## Phase 4 — Échantillon, documentation, recette

### ✅ T4.1 — Échantillon, démo et documentation

- Objectif : un `.vfx` d'exemple de traînée sur une main de l'entité d'exemple, joué par `EffectAssetDemo` et ouvrable dans l'éditeur ; documentation à jour.
- Fichiers : `Projects/SkinnedAnimationSample/Effects/HandTrail.vfx`, une texture de dégradé générique créée pour l'échantillon et son entrée de catalogue ; `CasaEngine.Demos/Demos/EffectAssetDemo.cs` (échantillon facultatif par variable d'environnement, comme les autres, `CASAENGINE_VFX_TRAIL_SAMPLE`) ; `docs/engine/visual-effects.md` (Elements, nouvelle section Trail, Editor, Demo and tests, Limits avec le saut de l'ancre d'O10), `docs/engine/demos-check-notes.md`.
- Étapes :
  1. Écrire l'échantillon avec l'éditeur ou à la main, puis le relire et le réécrire : mêmes octets.
  2. Démo : le ruban suit la main pendant le clip de course à 15 pas par seconde, puis à 30 ; un mode additif et un mode alpha avec dégradé d'âge.
  3. Captures : trois images de la démo (premier pas sans segment, ruban d'un pas, ruban de plusieurs pas en `stretch`) et une de l'aperçu de l'éditeur, rangées hors du dépôt à l'emplacement donné par le coordinateur, citées dans la note de validation.
- Validation : build ; démo lancée et fermée ; `bash Tools/check-docs.sh --strict` ; 🧪 recette de l'auteur sur les captures.
- Commit : `docs(effects): document and demonstrate trail elements`
- Note de validation (2026-12-21) : build de `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` sans erreur. `CasaEngine.Tests` : 13 605 sur 13 606 ; le seul échec, `OpenAlCallbackDeviceLossTests` (temps, instable), passe relancé seul. `bash Tools/check-docs.sh --strict` : 0 violation. Étape 1 : `HandTrail.vfx` est écrit par le sérialiseur de l'éditeur (`EditorAssetJsonSerializer`, texte indenté, comme `EditorAssetWriterService.SaveDocument`). Deux `trail` sur `$actor` : main gauche additive avec `trail_gradient.texture` étirée et un `age_color` orange, main droite alpha sans texture avec un `age_color` cyan vers le noir transparent (le rgb s'éteint avec l'alpha, voir « Hors périmètre »). `ProjectEffects_AreWrittenBackWithTheBytesOfTheBaseCommit` connaît désormais l'échantillon : relu et réécrit, il donne la version 5 et le texte du fichier, aux fins de ligne près ; les huit autres `.vfx` gardent leurs empreintes de la base. La texture (64 × 16, blanche, alpha décroissant le long de u et adouci sur les deux bords en v) est faite pour le dépôt, sous sa licence MIT ; trois entrées de catalogue (texture, PNG, effet). Le README de l'échantillon décrit le contenu et la recette dans l'éditeur, ce que le plan ne listait pas parmi les fichiers : la documentation de l'échantillon suit son contenu. Étape 2 : variante `CASAENGINE_VFX_TRAIL_SAMPLE` de `EffectAssetDemo`, entité `AnchorPoseRig`, `Soldier_Run` en boucle par un directeur de clip qui échantillonne les poses de début de pas, avancé avant l'effet à chaque pas (ADR-0376). La cadence est 15 pas par seconde, ou 30 avec `CASAENGINE_VFX_TRAIL_STEPS_PER_SECOND=30` : une variable plutôt qu'un changement de cadence en cours de démo, pour des captures reproductibles. Constat : `PlayClip` avec `loop` et `wait: end` est refusé par le validateur des cutscenes, sans message dans le journal de la démo ; la démo enchaîne donc `PlayClip` (`wait: none`) et une attente plus longue que l'effet, comme l'aperçu de l'éditeur. Démo lancée et fermée à chaque fois (capture automatique) : pas 0 sans segment, pas 1 et 8 à 15, pas 16 à 30 ; lectures complètes aux deux cadences, chaque passe après la première finit par `same trace as the first play` ; la démo sans variable finit toujours par `same sparks as the first play`. Étape 3 : captures dans `D:/development/r7-runs/vfx-trail-20261221/` avec un `README.md` d'une phrase par image : `demo-15-step0.png`, `demo-15-step1.png`, `demo-15-step8.png`, `demo-30-step16.png` et `editor-handtrail-no-standin.png`. Écart : la capture de l'éditeur montre `HandTrail.vfx` ouvert sans entité d'aperçu (lignes de l'inspecteur, nœuds de System Overview, aperçu bloqué qui nomme `$actor`, sans position neutre). Le choix de l'entité d'aperçu et du clip se fait à la main ; l'éditeur n'a ni option d'automatisation ni commande à distance pour un `.vfx`, et en ajouter sortait de la tâche. Le ruban dans l'aperçu reste au regard de l'auteur (T3.3, 🧪). 🧪 Recette de l'auteur sur les captures.
- Recette de l'auteur du 2026-12-21, faite sur les captures du vérificateur (`D:/development/r7-runs/vfx-trail-20261221/verify/`) et de l'aperçu (`D:/development/r7-runs/vfx-trail-20261221/preview/`, rapport TRAIL-PREVIEW-CAPS), citée mot pour mot : « Recette OK, fusionne — J'intègre main afb2c59a5 dans la branche (le seul conflit est dans l'index des décisions), je relance les tests, puis je fusionne dans main du moteur, en local, sans pousser. »

### ✅ T4.2 — Vérification indépendante

- Objectif : un vérificateur relit le chantier contre ce plan et l'ADR-0380 : défaut bit pour bit, absence d'allocation, états GPU, horloge de rendu, D-23.
- Fichiers : ce plan (note de validation).
- Étapes :
  1. Lancer le vérificateur sur le diff `main..chantier/vfx-trail-element`.
  2. Corriger dans une tâche suivante tout écart confirmé.
- Validation : verdict CONFIRMED écrit sous la tâche.
- Commit : `docs(tasks): record trail element verification`
- Note de validation (2026-12-21) : vérification indépendante TRAIL-V sur `0a7d6145e..58bbbf2b4`, verdict **CONFIRMED avec réserves** (rapport `trail-v.md` du coordinateur). Plan, ADR-0380 et code concordent ; les huit `.vfx` existants donnent, relus et réécrits, les mêmes octets sur un build de la base et de la branche ; aucune allocation (échantillonnage, dessin, commits sur horloge) ; états GPU restaurés par `DrawPackets` ; horloge de rendu P puis L ; dix mutations, toutes tuées ; suite complète 13 606 sur 13 606 ; `check-docs --strict` 0 violation ; D-23 : seul le fragment de hash de l'empreinte de `SoldierFade.vfx`, faux positif. Réserves : un incident de verrou du vérificateur (lancements pendant qu'A2-EXEC-1 tenait `redux.lock`) ; un conflit textuel attendu avec `main` `afb2c59a5` dans `docs/decisions/README.md` (garder les lignes de `main`, ajouter ADR-0380 après) ; nits sans effet sur le verdict : cinq avertissements CS8632 de plus dans des fichiers touchés, de même nature que les existants ; la définition de `stretch` du « Format proposé » de ce plan, corrigée ci-dessus ; pas de test dédié de restauration des états GPU avec un quadrilatère explicite ; le diagnostic de l'aperçu qui dit « element 0 » (antérieur). Aucun écart confirmé ne demande de tâche corrective. Recette de l'auteur du 2026-12-21, faite sur les captures du vérificateur (`D:/development/r7-runs/vfx-trail-20261221/verify/`) et de l'aperçu (`D:/development/r7-runs/vfx-trail-20261221/preview/`, rapport TRAIL-PREVIEW-CAPS), citée mot pour mot : « Recette OK, fusionne — J'intègre main afb2c59a5 dans la branche (le seul conflit est dans l'index des décisions), je relance les tests, puis je fusionne dans main du moteur, en local, sans pousser. »

---

## Points ouverts

Tranchés le 2026-12-21 par le coordinateur sur délégation de l'auteur, selon la recommandation de chaque ligne (D1 à D10).

| Réf | Sujet | Options | Recommandation | Tâche concernée |
|---|---|---|---|---|
| O1 | Qui dessine le ruban ? | (a) paquets à quadrilatère explicite du renderer de particules ; (b) nouveau renderer ajouté au pipeline de rendu ; (c) modèle dynamique du renderer des maillages statiques | **(a)**, avec les précisions C4 à C6 (valeurs de tri fixes, couleur par coin, indice `internal` vers un tampon à part) : tri commun avec les particules, même shader, mêmes états GPU, aucun changement du pipeline ni d'API publique ; (b) change le pipeline, (c) ne trie pas avec les particules. | T2.2 |
| O2 | Quelles clés d'ancre un `trail` admet-il ? | toutes ; seulement `target`, `child_path`, `bone`, `bone_pose_sample` | **Les quatre seules.** Une position fixe ou un centre de plusieurs entités ne suit pas un os ; `offset` ferait double emploi avec `base` et `tip` ; `follow: false` donnerait un seul échantillon. | T1.1 |
| O3 | `base` et `tip` suivent-ils l'échelle de l'os ? | axes rigides en mètres ; matrice complète avec l'échelle | **Axes rigides, en mètres**, comme `offset_in_bone_space` (`TryReadRigidJoint`). | T1.1, T2.1 |
| O4 | Comment poser les UV ? | sens de u et v ; `stretch`, `repeat_per_segment`, rectangle inversable ; `uv_swap` | **u le long du ruban (u0 au plus récent), v de la base à la pointe, `stretch` par défaut et `repeat_per_segment`, rectangle inversable** ; `uv_swap` seulement si la recette montre l'image tournée d'un quart. | T1.1, T2.2 |
| O5 | La durée de vie se compte-t-elle en secondes ou en pas ? | secondes ; pas | **Secondes**, comme tout le `.vfx` ; `1 / c` tombe exactement sur un pas grâce à `StepSnapSeconds`. | T1.1, T2.1 |
| O6 | La tête du ruban suit-elle l'os à chaque image ? | par pas sans lissage ; tête vivante ; subdivision | **Par pas, sans lissage**, comme les particules d'ADR-0378. | T2.3 |
| O7 | Combien d'échantillons au plus ? | 2 à 256, défaut 16 ; autre borne | **2 à 256, défaut 16** ; anneau interne de `max_samples + 1` échantillons, capacité réservée au renderer de `max_samples` paquets et quadrilatères (C6). | T1.1, T2.2 |
| O8 | Quels mélanges ? | `alpha`, `additive` ; plus `subtractive` ; plus `multiply` | **`alpha` et `additive`.** Le renderer n'a pas de soustractif (`ParticleBlendMode` = Alpha, Additive, Multiply), et la piste `blend` est typée sur `RiggedMaterialBlendMode` (Alpha, Additive, Subtractive) : `multiply` n'y passe pas sans changer le format des pistes. | T1.1, T2.2 |
| O9 | Largeur ou couleur variable le long du ruban ? | hors périmètre ; courbe de largeur ; dégradé de longueur | **Hors périmètre** : la largeur est la distance base-pointe, et `age_color` par sommet suffit au besoin de départ. | — |
| O10 | Que fait le ruban quand l'ancre saute (pose de début de pas à un placement compensé, téléportation, geste de durée nulle) ? | (i) limite écrite et testée ; (ii) anneau vidé quand la racine de l'ancre est remise au pas (`ResetInterpolation`), seulement avec une horloge ; (iii) méthode publique `ClearTrail`, comme `TrailRenderer.Clear()` ; (iv) distance maximale entre deux échantillons | **(i)** : limite dans l'ADR-0380 et `visual-effects.md`, tests de T2.1 ; pas de couplage à ADR-0379 ; (iii) ou (iv) seulement si un besoin réel suit. | T0.1, T2.1, T4.1 |

## Hors périmètre

- Ruban porté par des particules (ruban de Niagara, traînée de particules de Godot) : une traînée par particule demande un historique par particule dans le système de particules.
- Courbe de largeur, dégradé sur la longueur, orientation face caméra d'une ligne, tube.
- Lissage, subdivision ou tête interpolée entre deux échantillons (O6).
- Échantillonnage par distance minimale (`minVertexDistance` de Unity).
- Mélange `subtractive` et `multiply` pour un `trail` (O8).
- Remise à zéro du ruban au saut de l'ancre : méthode `ClearTrail`, vidage à la remise de la racine, distance maximale entre deux échantillons (O10).
- Comparaison non transitive du tri mixte `Distance` / `None` (R2 de la revue de clôture) : `ParticleRenderPacketSorter.Compare` (`:81-106`) compare deux paquets par distance dès que l'un des deux est en `Distance` ; un ruban parmi des particules en `None` les réordonne face à lui. Défaut antérieur, commun à tout `.particle` en `Distance` ; suite possible : un tri par groupe de mode.
- Mélange `alpha` du renderer de particules : le shader écrit `texel × couleur` sans prémultiplier (`TexturedPrimitive.fx:68`), et le renderer dessine `alpha` avec `BlendState.AlphaBlend` (`ParticleRendererComponent.GetBlendState`). Or le moteur traite cet état comme prémultiplié (le shader des modèles à squelette prémultiplie pour lui, `mesh-material-blend-modes-tasks.md`). Une particule, ou un ruban, dont l'alpha baisse garde donc sa couleur ajoutée au fond. Défaut antérieur ; le ruban suit ce chemin sans le changer (O1). Suite possible : prémultiplier la couleur des sommets en `alpha`, pour les particules et le ruban ensemble.
- Toute conversion d'asset par un projet hôte : ce plan livre le moyen générique du moteur.
