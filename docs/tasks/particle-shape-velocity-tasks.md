# Plan agent IA — Arc, vitesse et amortissement par axe, taille uniforme des particules

Plan pour quatre ajouts au système de particules (ADR-0228), sur la base des assets d'effet d'ADR-0324. L'auteur a choisi le 2026-12-15 d'ajouter ces capacités au moteur plutôt que d'approcher l'effet avec l'existant. **Plan approuvé et lancé par l'auteur le 2026-12-15** (« Approuvé et fait toutes les taches ») : P1, P3 à P6 = (a), P2 = (b). Exécution autonome, tâche par tâche.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Un émetteur doit pouvoir décrire une bouffée de poussière soulevée par un personnage qui court :
- elle part sur un arc horizontal depuis un seul point ;
- elle monte à une vitesse tirée à part ;
- elle ralentit à l'horizontale seulement, la verticale gardant sa vitesse ;
- son quad reste carré.

Le plan ajoute au `.particle` :
- l'arc et l'orientation de la forme `Circle`, avec une direction tirée de l'angle même pour un rayon nul ;
- une vitesse de départ ajoutée par axe, en plage ;
- un amortissement exponentiel par axe, appliqué après le déplacement ;
- une taille de départ uniforme, un seul tirage pour les deux axes.

Tous ces ajouts sont exacts au pas quand l'instance est avancée par son propriétaire (ADR-0324 P9(4)). Ils sont additifs : un `.particle` existant se lit et se réécrit à l'identique, et se joue de la même façon. Ils s'éditent dans l'inspecteur des particules, sont montrés par une démo et documentés.

## État vérifié du dépôt (2026-12-15)

Lu sur `chantier/effect-assets` à `634178259` (base `2dd0bc7e5`, ADR-0324, vérifiée, pas encore fusionnée dans `main`).

- **Forme.** `ParticleShapeModule` (`CasaEngine/Framework/Particles/Authoring/ParticleEmitterDefinition.cs:155-165`) a `ShapeType`, `Size`, `Radius`, `AngleDegrees` et `EmitFromShell`. Il n'a ni arc ni orientation.
- **Échantillonnage du cercle.** `ParticleShapeSampler.SampleCircle` (`Runtime/ParticleShapeSampler.cs:42-49`) tire un angle sur tout le tour, place la naissance dans le plan XY et tire la direction de la position (`NormalizeOrFallback(position, Vector3.UnitY)`, l. 48). `NormalizeOrFallback` rend `UnitY` dès que `|position|² ≤ 1e-6` (`Epsilon`, l. 10 ; l. 123-131), donc pour toute naissance à moins de 0,001 du centre ; un rayon nul est valide (`ParticleEmitterDefinition.cs:175`). Dans le `SampleProject`, seul `SmokePuff_Minimal.particle` a un cercle (rayon 0,35) ; `FireLoop_Minimal` est un point, `SparkBurst_Additive` un cône.
- **Valeurs de départ.** `ParticleInitialModule` (`ParticleEmitterDefinition.cs:193-205`) tire `Speed` (`FloatRange`) et `Size` (`Vector2Range`). `Vector2Range.Sample` tire x et y à part (`Authoring/Vector2Range.cs:25-26`). La vitesse vaut `direction * speed` (`Runtime/ParticleRuntimeModuleInterfaces.cs:44-45`).
- **Intégration.** `Integrate` (`ParticleRuntimeModuleInterfaces.cs:108-120`) ajoute la gravité, applique `Drag` (`v *= max(0, 1 − drag·dt)` sur les trois axes, l. 113-116), puis déplace (l. 120). Le pas de propriétaire appelle `Integrate` avec `dt = 1/c` (`UpdateStep`, l. 88-105).
- **Ordre d'un pas.** `ParticleEmitterRuntime.Step` (`Runtime/ParticleEmitterRuntime.cs:239-268`) vieillit et déplace les particules existantes, puis émet. Une particule née à un pas est dessinée à l'âge 0, à sa position de naissance.
- **Sérialisation.** `ParticleEffectAssetJsonSerializer` écrit toujours `size`, `radius` et `angle_degrees` de la forme (l. 182-188), et `drag` de la simulation (l. 249-255). Les modules ajoutés par ADR-0324 (`flip`) ne s'écrivent que s'ils diffèrent du défaut (l. 94-101).
- **Aléa.** `ParticleRandom.NextFloat` rend `min` sans tirer quand `min == max` (`Authoring/ParticleRandom.cs:43-46`).
- **Tests.** `CasaEngine.Tests/Particles/ParticleShapeSamplerTests.cs`, `ParticleSimulationTests.cs`, `ParticleStepPlaybackTests.cs` (`StepExact_*`), `ParticleEffectAdditionsTests.cs` (dont `Serialization_ExistingParticleFile_IsReadAndWrittenBackIdentically`, l. 312).
- **Édition.** `CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.cs`.
- **Démos.** `CasaEngine.Demos/Demos/ParticleSystemDemo.cs` et `EffectAssetDemo.cs`.
- **Documentation.** `docs/engine/particle-system-features.md`.

## Décisions verrouillées (P1 à P6, approuvées le 2026-12-15)

| Réf | Proposition (a, recommandée) | Autre choix (b) |
|---|---|---|
| P1. Arc | `arc_degrees` sur la forme, défaut 360, borné à ]0, 360]. Pour `Circle`, l'angle est tiré dans [0, arc[. | Un angle de départ et un angle de fin. |
| P2. Direction du cercle (ici, b est recommandé) | La direction est toujours celle de l'angle tiré, `(cos a, sin a, 0)`, et non plus celle de la position. Pour un rayon nul, la particule part selon l'angle. Le changement porte sur les fichiers existants : un cercle de rayon ≤ 0,001, et toute naissance à moins de 0,001 du centre, partaient vers `UnitY` ; ailleurs les directions ne sont égales qu'à l'arrondi près. | **Recommandé** : un drapeau `direction_from_angle`, faux par défaut. Sans lui, le chemin actuel reste identique au bit près pour tout fichier existant. |
| P3. Orientation de la forme | `rotation_degrees` (Vector3, en degrés, ordre lacet-tangage-roulis du moteur), défaut zéro. Elle tourne la position et la direction de naissance avant la matrice de l'entité. Elle sert à toutes les formes. | Pour le seul cercle, le choix du plan (XY, XZ, YZ). |
| P4. Vitesse ajoutée | `initial.velocity_add` : une plage par axe (`min` et `max`, Vector3), défaut zéro. Elle est tirée dans les axes de l'émetteur, puis ajoutée après le calcul actuel, inchangé (`normalize(TransformNormal(direction)) * speed` en espace `World`). En espace `World`, elle est tournée par la rotation de l'entité, sans son échelle, comme la direction qui est renormalisée. Quand la plage est nulle, le tirage, la rotation et l'addition sont sautés. | Une plage dans les axes du monde. |
| P5. Amortissement par axe | `simulation.damping` (Vector3, en 1/s), défaut zéro, appliqué après le déplacement : `p += v·s·dt`, puis `v *= exp(−k·dt)` axe par axe, dans les axes de la simulation. Au pas c, c'est un facteur exact `exp(−k/c)` par pas. `drag` reste tel quel. | Remplacer `drag`. Écarté : cela changerait les fichiers existants. |
| P6. Taille uniforme | `initial.uniform_size` (booléen), faux par défaut. Vrai : un seul tirage t dans [0, 1[ donne `lerp(min, max, t)` sur les deux axes. | Une `FloatRange` de taille à part, qui remplace `size`. |

P1, P3 à P6 en (a), P2 en (b). Tous les nouveaux champs ne s'écrivent que s'ils diffèrent de leur défaut ; à leurs défauts, le chemin de lecture et de simulation est identique au bit près à celui d'aujourd'hui (aucun tirage en plus, aucun calcul changé). Le numéro de format (`CurrentVersion = 2`) ne change pas.

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/particle-shape-velocity`**, créée depuis `chantier/effect-assets` à `634178259` (accord du coordinateur du 2026-12-15). Si `chantier/effect-assets` change avant d'entrer dans `main`, la branche est rebasée sur sa nouvelle tête. À la fusion, `chantier/effect-assets` passe d'abord. Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge reste une décision humaine.
- **Ne rien inventer.** Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** (`dotnet build CasaEngine.MonoGame.sln`, et `CasaEngine.Editor.MonoGame.sln` pour T2.1) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` à chaque tâche de code.
- **Particules :** les règles d'ADR-0324 tiennent :
  - les fichiers existants se relisent à l'identique ;
  - les tests `StepExact_*` passent, et les nouveaux sont exacts au pas : le temps et l'âge sont des comptes de pas entiers ;
  - aucune allocation, LINQ ni closure dans la mise à jour des particules.
- `git add` fichier par fichier. Code, commits, `docs/` et ADR en anglais ; ce plan en français.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tout passe, dont les `StepExact_*`, la relecture à l'identique des `.particle` du `SampleProject`, et les nouveaux tests de ce plan.
- Smoke : la démo des particules montre l'émetteur « traînée de poussière » (arc horizontal depuis un point, montée, ralentissement horizontal, quads carrés). L'inspecteur des particules édite les nouveaux champs.

---

## Phase 0 — Décision

### ✅ T0.1 — ADR-0329 et index

- Objectif : enregistrer P1 à P6 tels que l'auteur les aura confirmés.
- Fichiers : `docs/decisions/0329-particle-arc-axis-velocity-damping-uniform-size.md` (`Proposed`), `docs/decisions/README.md`, `docs/tasks/README.md` (ligne de ce plan).
- Validation : relecture ; aucun code.
- Note de validation (2026-12-15) : ADR-0329 écrite (`Proposed`, P1 à P7) et ajoutée à l'index de `docs/decisions/README.md` ; la ligne du plan dans `docs/tasks/README.md` existait déjà. Relue, aucun nom de jeu ni de projet client.
- Commit : `docs(particles): record the arc, per-axis velocity and damping and uniform size decision (ADR-0329)`

## Phase 1 — Runtime et format

### ✅ T1.1 — Arc, orientation et direction de la forme

- Objectif : P1, P2 et P3.
- Fichiers : `Authoring/ParticleEmitterDefinition.cs` (`ArcDegrees`, `RotationDegrees`, validation), `Runtime/ParticleShapeSampler.cs`, `Serialization/ParticleEffectAssetJsonSerializer.cs`, `CasaEngine.Tests/Particles/ParticleShapeSamplerTests.cs`.
- Étapes :
  0. Avant tout changement du runtime : ajouter un accesseur interne `ParticleEmitterRuntime.RandomState` (lecture de `_random.State`, sans effet sur le comportement ; `InternalsVisibleTo("CasaEngine.Tests")` existe), puis un test d'identité de lecture (`ParticlePlaybackIdentityTests`) qui joue en mode propriétaire, graine fixe, 60 pas, les trois `.particle` du `SampleProject` et un émetteur `Circle` aux champs par défaut, chacun deux fois : avec la matrice identité et avec une matrice d'entité fixe non triviale (rotation, échelle 2,5, translation), et compare chaque particule (position, vitesse, taille, âge, image) et `ParticleRandom.State` à une référence capturée sur le code d'avant le changement et enregistrée dans les données du test. Tolérance nulle. Il est relancé à chaque tâche de la phase 1.
  1. Ajouter les champs (`ArcDegrees`, `RotationDegrees`, `DirectionFromAngle`), leur validation et leur sérialisation. Le défaut ne s'écrit pas.
  2. Tirer l'angle du cercle dans [0, arc[ (à 360, le même calcul qu'aujourd'hui) ; si `DirectionFromAngle`, prendre la direction de l'angle ; appliquer la rotation de la forme à la position et à la direction seulement si elle n'est pas nulle.
  3. Tests :
     - un cercle de rayon nul, d'arc 180° et `direction_from_angle` : 10 000 tirages, aucune direction verticale, tous les angles dans [0°, 180°[, les deux moitiés de l'arc couvertes ;
     - la même chose tournée de 90° en tangage : l'arc est dans le plan horizontal ;
     - un cercle aux champs par défaut tire les mêmes positions et les mêmes directions qu'avant, comparées au bit près, à graine égale (dont le test d'identité de l'étape 0).
- Validation : build, tests.
- Note de validation (2026-12-15) : l'étape 0 est dans le commit précédent (`test(particles): capture the particle playback read identity...`, référence capturée sur le runtime d'avant tout changement : trois `.particle` du `SampleProject` et trois cercles par défaut (rayon 1, rayon 0, espace local), matrice identité et matrice d'entité, 60 pas, graine fixe, hachage FNV-1a des bits de chaque champ de chaque particule à chaque pas, tolérance nulle). `ParticlePlaybackIdentityTests` (12) passe après le changement. Nouveaux tests : arc 180° à rayon nul (10 000 tirages), tangage 90°, arc 90°, rotation de toutes les formes, cercle par défaut au bit près contre l'ancienne formule, arc 360 = défaut, validation, sérialisation (champs écrits seulement hors défaut). Build `CasaEngine.MonoGame.sln` : 0 erreur. `dotnet test` : 12 852 réussis ; un échec, `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate` (physique, sans rapport), qui passe seul et relancé.
- Commit : `feat(particles): add an arc and an orientation to the emitter shape`

### ✅ T1.2 — Vitesse de départ ajoutée par axe

- Objectif : P4.
- Fichiers : `Authoring/ParticleEmitterDefinition.cs` (`VelocityAdd`, type de plage Vector3 s'il n'existe pas), `Runtime/ParticleRuntimeModuleInterfaces.cs` (`Initialize`), sérialiseur, tests.
- Étapes :
  1. Ajouter la plage, sa validation et sa sérialisation. Le défaut ne s'écrit pas.
  2. Après la ligne actuelle `particle.InitialVelocity = direction * speed` (laissée telle quelle), si la plage n'est pas nulle : tirer la vitesse ajoutée, la tourner par la rotation de l'entité sans son échelle en espace `World`, et l'ajouter.
  3. Tests :
     - les bornes par axe sur 10 000 tirages ;
     - une plage nulle donne une suite aléatoire identique à celle d'avant, à graine égale : aucun tirage en plus ;
     - en espace `World`, la composante est tournée par la rotation de l'entité, et son module ne dépend pas de l'échelle de l'entité ;
     - le test d'identité de T1.1 (dont la matrice mise à l'échelle) passe, tolérance nulle.
- Validation : build, tests.
- Note de validation (2026-12-15) : nouveau type `Vector3Range` (`Authoring/Vector3Range.cs`). La vitesse ajoutée est tirée **en dernier** dans `Initialize` (après la forme, la durée de vie, la vitesse, la taille, la rotation, la vitesse angulaire, l'image de départ et les miroirs) : une plage nulle ne tire rien, et une plage non nulle laisse intactes les autres valeurs de la première particule. En espace `World`, la rotation de l'entité est extraite en normalisant les trois lignes du bloc 3x3 de la matrice (sans `Decompose`, sans allocation). Tests (`ParticleStartVelocityTests`) : bornes par axe sur 10 000 tirages, somme avec `direction * speed`, plage nulle = aucun tirage (état aléatoire rejoué à la main), rotation et module indépendant de l'échelle en `World`, aucune rotation en `Local`, sérialisation. `ParticlePlaybackIdentityTests` passe, tolérance nulle (matrice mise à l'échelle comprise). Build `CasaEngine.MonoGame.sln` : 0 erreur. `dotnet test` : 12 860 réussis, 1 échec : `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate` (physique, sans rapport : n'utilise pas `AllocationWindow`, passe seul et avec sa classe).
- Commit : `feat(particles): add a per-axis start velocity range`

### ✅ T1.3 — Amortissement exponentiel par axe après le déplacement

- Objectif : P5.
- Fichiers : `Authoring/ParticleEmitterDefinition.cs` (`Damping`), `Runtime/ParticleRuntimeModuleInterfaces.cs` (`Integrate`), sérialiseur, `ParticleSimulationTests.cs`, `ParticleStepPlaybackTests.cs`.
- Étapes :
  1. Ajouter le champ, sa validation (composantes finies, ≥ 0) et sa sérialisation.
  2. Dans `Integrate`, après le déplacement, multiplier chaque composante de la vitesse par `exp(−k·dt)`, sauf si l'amortissement est nul.
  3. Tests :
     - `StepExact_` au pas 15, `damping = (2,0030, 0, 2,0030)` (−15·ln(7/8)), vitesse de départ fixée : la position après n pas vaut Σ_{i<n} v₀·(7/8)^i·(1/15) à 1e-5 près, la vitesse verticale reste constante ;
     - un amortissement nul ne change rien aux tests existants.
- Validation : build, tests.
- Note de validation (2026-12-15) : `Integrate` applique `v.axe *= MathF.Exp(-k.axe * dt)` après le déplacement, seulement pour les axes à `k > 0` (aucun calcul si `damping` est nul, aucune allocation). Tests : `StepExact_DampingPerAxis_PositionIsTheGeometricSumAndTheVerticalSpeedIsKept` (pas 15, k = -15·ln(7/8), 40 pas, position = Σ v₀·(7/8)^i/15 à 1e-5, vitesse verticale constante), `StepExact_DampingZero_ChangesNothing`, chemin `Update` au temps (`Update_Damping_IsAppliedAfterTheMoveOnEachAxis`), validation, sérialisation. `ParticlePlaybackIdentityTests` passe. Build : 0 erreur. `dotnet test` complet : 12 863 réussis ; 3 tests d'allocation sans rapport échouent par intermittence sous la charge parallèle (ils n'utilisent pas `AllocationWindow`) et passent isolés ; une exécution filtrée sur les seuls tests d'allocation échoue pour trois autres tests sans rapport : l'intermittence existe sans les tests de particules.
- Commit : `feat(particles): add per-axis exponential damping applied after the move`

### ✅ T1.4 — Taille de départ uniforme

- Objectif : P6.
- Fichiers : `Authoring/ParticleEmitterDefinition.cs` (`UniformSize`), `Runtime/ParticleRuntimeModuleInterfaces.cs`, sérialiseur, tests.
- Étapes :
  1. Ajouter le drapeau, sa sérialisation (écrit seulement à vrai) et le tirage unique.
  2. Tests :
     - à vrai, largeur / hauteur égale à min.x / min.y pour toutes les particules d'une plage proportionnelle (pour une plage carrée : quad carré), sur 10 000 tirages ;
     - à faux, la suite aléatoire est inchangée.
- Validation : build, tests.
- Note de validation (2026-12-15) : à vrai, `Initialize` tire un seul `t = NextFloat01()` et prend `Vector2.Lerp(min, max, t)` (le tirage a lieu même pour une plage constante, contrairement à `NextFloat`) ; à faux, le code d'avant. Tests (`ParticleStartVelocityTests`) : plage carrée = quads exactement carrés et bornes atteintes sur 10 000 tirages, plage proportionnelle (x2) = rapport 2 à 1e-3, un seul tirage par particule rejoué à la main (deux à faux), sérialisation (écrit seulement à vrai). `ParticlePlaybackIdentityTests` passe. Build : 0 erreur. `dotnet test` complet : 12 869 réussis, 0 échec.
- Commit : `feat(particles): draw a uniform start size on demand`

### ✅ T1.5 — Fichiers existants et allocation

- Objectif : prouver l'additivité et l'absence d'allocation.
- Fichiers : `ParticleEffectAdditionsTests.cs`.
- Étapes :
  1. Vérifier que `Serialization_ExistingParticleFile_IsReadAndWrittenBackIdentically` passe sur les `.particle` du `SampleProject`, et que le test d'identité de lecture de T1.1 passe toujours, tolérance nulle.
  2. Ajouter un aller-retour d'un fichier qui porte les quatre ajouts.
  3. Ajouter une mesure de `GC.GetAllocatedBytesForCurrentThread()` autour de 100 pas d'un émetteur qui les utilise tous : 0 octet après le premier pas.
- Validation : tests.
- Note de validation (2026-12-15) : `Serialization_ExistingParticleFile_IsReadAndWrittenBackIdentically` (trois fichiers du `SampleProject`) passe et vérifie en plus qu'aucune des six clés d'ADR-0329 n'apparaît dans l'écriture ; `ParticlePlaybackIdentityTests` passe, tolérance nulle. Ajouts : `Serialization_FileWithTheShapeAndVelocityAdditions_IsReadAndWrittenBackIdentically` (fichier JSON portant les quatre ajouts, valeurs relues, écriture stable) et `Step_UsingTheShapeAndVelocityAdditions_AllocatesNothing` (cercle à arc, rotation, direction de l'angle, vitesse ajoutée, taille uniforme, amortissement, espace `World` avec matrice d'entité ; 40 pas d'échauffement pour le JIT, puis 0 octet sur 100 pas via `AllocationWindow`). Build : 0 erreur. `dotnet test` complet : 12 870 réussis, 1 échec : `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate` (physique, intermittent, sans rapport ; passe isolé).
- Suite (2026-12-21) : les échecs intermittents des tests d'allocation cités dans ces notes sont expliqués et corrigés dans [alloc-test-stability-tasks.md](alloc-test-stability-tasks.md).
- Commit : `test(particles): cover the shape and velocity additions round trip and allocations`

## Phase 2 — Éditeur, démo, documentation

### ✅ T2.1 — Inspecteur des particules

- Objectif : éditer `arc_degrees`, `rotation_degrees`, `velocity_add`, `damping` et `uniform_size`.
- Fichiers : `CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.cs`, ses tests (`ParticleAssetInspectorPanelTests.cs`).
- Validation : build de l'éditeur, tests, ouverture du `.particle` de la démo dans l'éditeur (capture).
- Note de validation (2026-12-15) : sept lignes ajoutées à chaque émetteur de `ParticleAssetInspectorPanel` (`shapearc` borné à [0,01 ; 360], `shaperotation` (Vector3, degrés), `directionfromangle`, `velocityaddmin` et `velocityaddmax` (Vector3), `damping` (Vector3 borné à 0 au moins), `uniformsize`), nouvel assistant `CreateVector3` ; chaque écriture passe par `ApplyChange` (une entrée d'historique, annulable). Test `The_Shape_Velocity_Damping_And_Uniform_Size_Rows_Edit_The_Asset_Through_The_History` (défauts, bornes, 8 entrées d'historique, annulation complète). Les clés d'automatisation (`TryApplyAutomationProperty`) et la liste fermée de `EditorRemoteParticleCommands` ne sont pas étendues, comme pour `Flip X Probability` et `Camera Offset` d'ADR-0324 (surface distante revue pour la sécurité : à décider à part). Build `CasaEngine.Editor.MonoGame.sln` et `CasaEngine.MonoGame.sln` : 0 erreur. `dotnet test` : 12 871 réussis, 1 échec : `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate` (physique, intermittent, sans rapport). Capture faite à T2.2 : `--open-asset Particles/DustTrail_Minimal.particle --screenshot-out` ouvre le `.particle` de la démo dans l'éditeur (1600x900) ; l'Inspecteur affiche l'en-tête de l'asset, `Emitters (1)` et l'émetteur « Dust Trail », l'aperçu joue l'effet (11 vivantes) et le gizmo de forme montre l'arc orienté. Limite : aucune option d'automatisation ne fait défiler l'Inspecteur, donc les sept lignes ne sont pas visibles sur la capture (1600x900) ; elles se vérifient par le test du panneau.
- Commit : `feat(editor): edit the particle shape arc, start velocity, damping and uniform size`

### ✅ T2.2 — Démo et documentation

- Objectif : un émetteur « Dust Trail » sur une entité qui se déplace, et la documentation des champs.
- Fichiers :
  - un `.particle` de démo dans `Projects/SampleProject/Particles/` (nouveau fichier, les anciens ne changent pas) ;
  - `CasaEngine.Demos/Demos/ParticleSystemDemo.cs` ;
  - `docs/engine/particle-system-features.md`.
- Validation : la démo se lance et montre l'arc, la montée, le ralentissement horizontal et des quads carrés ; capture.
- Commit : `docs(particles): document and demonstrate the shape and velocity additions`
- Note de validation (2026-12-15) : `Projects/SampleProject/Particles/DustTrail_Minimal.particle` (nouveau, version 2, id `11a55cb0-7f63-4399-bd84-cc4369bfec80`, entrée ajoutée à `AssetInfos.json` ; les trois fichiers existants sont inchangés, vérifié par `ParticlePlaybackIdentityTests`). Émetteur « Dust Trail » : cercle de rayon 0, `arc_degrees` 140, `rotation_degrees` (90, 180, -70), `direction_from_angle`, `velocity_add` de (0, 0,6, 0) à (0, 1, 0), `damping` (3, 0, 3), `uniform_size`, espace monde, 16 par seconde. `ParticleSystemDemo` ajoute le même effet construit en code sur une entité qui va de x = -3 à x = 3 en 3 s puis recommence (`UpdateRunner`, avant le retour anticipé du minuteur de rafales). Capture de la démo (`CASAENGINE_START_DEMO`, `CASAENGINE_CAPTURE_SCREENSHOT_PATH`, 2,4 s) : une traînée de bouffées derrière l'émetteur, plus grosses (donc plus âgées) vers la gauche, étalées en arc au sol, toutes carrées ; la montée et le ralentissement horizontal se lisent sur trois captures à 0,6 s, 2,4 s et 4,6 s. Un cube « coureur » a été essayé puis retiré : un `StaticModelComponent` sans passage par `Initialize` ne suit pas son `LocalPosition` dans cette démo. Test `ParticleSampleDustTrailTests` (4 : le fichier charge et se valide, aller-retour, arc horizontal et montée avec `StartSize` carrée, amortissement horizontal seul). `docs/engine/particle-system-features.md` : modules, `Vector3Range`, ordre du tirage, clés JSON, Inspecteur, démo. `bash Tools/check-docs.sh --strict` : 0 violation. Remarque hors tâche : les chevauchements de bouffées en mélange `Alpha` saturent en blanc dans la démo, comme déjà pour la fumée (couleur non prémultipliée avec `BlendState.AlphaBlend`), sans rapport avec ces ajouts.

## Phase 3 — Vérification

### 🧪 T3.1 — Vérification indépendante et recette

- Objectif : un vérificateur indépendant relit le diff contre les points suivants, puis l'auteur fait la recette.
  - P1 à P6 tels qu'arrêtés ;
  - l'exactitude au pas ;
  - l'additivité ;
  - l'absence d'allocation.
- Validation : verdict CONFIRMED ; recette de l'auteur (démo et inspecteur).
- Résultat (2026-12-15) : vérificateur indépendant **CONFIRMED** sur `cfd2ffa6b..87fb54fb5`. Il a refait les deux builds, 0 erreur, puis la suite complète : 12 875 sur 12 876 ; l'échec est un test d'allocation de la physique, instable et sans rapport avec ce diff (il passe seul, et aussi sur la base). Il a aussi refait le contrôle à la loi réelle sur un arc de rayon nul. P1 à P6 sont conformes, l'exactitude au pas et l'additivité aussi ; aucun nom interdit dans le diff ni dans les messages.
- Écarts mineurs :
  - la documentation disait `[0, ArcDegrees]` : elle dit maintenant `[0, ArcDegrees[`, corrigé dans ce commit ;
  - le hachage de référence de `ParticlePlaybackIdentityTests` contient un fragment hexadécimal que le contrôle des noms d'avant un push signale ; ce n'est pas un nom.
- Reste : la recette de l'auteur (démo « Dust Trail » et inspecteur). Captures de l'exécutant, non commitées : `demo-final.png` et `editor-dust-final.png`.
- Commit : `docs(plan): record the verification of the particle shape and velocity additions`

---

## Hors périmètre

- Aucun changement de `drag` : il reste tel quel, avant le déplacement.
- Aucun changement des ancres ni des éléments d'ADR-0324 (`.vfx`, rotation d'un élément `particles`) : O1 se lit, il ne se construit pas ici.
- L'arc ne vaut que pour la forme `Circle` ; les autres formes gardent leur échantillonnage (la rotation P3 vaut pour toutes).
- Pas de changement de `CurrentVersion` ni des `.particle` existants.
- Pas de particules sur le GPU, de collisions ni de sous-émetteurs.

## Points ouverts

- **O1** (lecture seulement, voir « Hors périmètre »). L'entité d'un élément `particles` d'un `.vfx` porte-t-elle une rotation venue de l'ancre ? ADR-0324 P6 donne au `mesh` une rotation propre, pas aux particules. Si non, `rotation_degrees` (P3) suffit à orienter l'arc. À lire en T1.1, avant d'écrire la démo. **Lu le 2026-12-15 (T1.1) : non.** `VisualEffectRuntime.Place` ne pose que `LocalPosition` sur l'entité d'un élément `particles` (`VisualEffectRuntime.cs:672-691`), sans rotation venue de l'ancre : `rotation_degrees` (P3) suffit à orienter l'arc.
