# Plan agent IA — Effets dessinés au temps de rendu de l'horloge des corps

Choix de l'auteur du 2026-12-20. **Plan révisé après la vérification indépendante du 2026-12-20 (corrections C1 à C8). Réponses de l'auteur du 2026-12-20 sur O1 à O3 inscrites (D9 à D11) et accord de lancement donné ; l'exécution suit la vérification de la nouvelle tâche T3.** Décision à écrire : ADR-0351 (réservée).

## Objectif

Un modèle à squelette piloté par une logique à pas fixe et rattaché à une `RenderInterpolationClock` est dessiné un pas en arrière, entre ses deux derniers pas validés (ADR-0323). Un effet `.vfx` lancé par un directeur à pas fixe est en revanche dessiné à son dernier état de logique. Un effet ancré sur un tel corps apparaît donc un pas avant la pose dont il vient. Deux cas génériques ont été mesurés : un impact ancré sur la cible apparaît à 33 px du corps, encore dessiné dans sa pose précédente, alors que la réaction démarre au même pas ; une bouffée prise sous un pied surgit jusqu'à 49 px devant le pied dessiné.

Ce chantier dessine les éléments `mesh` et `particles` d'un tel effet au temps de rendu de la même horloge. Il fait de même pour les valeurs qu'un élément `bound_meshes` pose sur le corps rattaché (D9). Leur date de logique, leurs événements, leurs traces et les formats ne changent pas.

## Modern equivalent

- **Unity.** L'[interpolation d'un Rigidbody](https://docs.unity3d.com/Manual/rigidbody-interpolation.html) dessine le corps entre deux mises à jour physiques, avec un retard d'une mise à jour. La [référence](https://docs.unity.com/en-us/engine/6000.5/script-reference/unityengine/rigidbodyinterpolation.md) la recommande pour les corps suivis par la caméra. Les pas fixes sont décrits dans [Fixed updates](https://docs.unity.com/en-us/engine/current/manual/scripting/managing-time-and-frame-rate/fixed-updates). **Inconnues** : je n'ai pas trouvé de documentation qui aligne un `ParticleSystem` sur un Rigidbody interpolé, ni qui décrive l'effet du mode d'update physique de l'`Animator` sur l'interpolation.
- **Unreal.** L'ordre se règle par les [groupes de tick et leurs prérequis](https://dev.epicgames.com/documentation/en-us/unreal-engine/actor-ticking-in-unreal-engine). [`ENiagaraTickBehavior`](https://dev.epicgames.com/documentation/unreal-engine/API/Plugins/Niagara/ENiagaraTickBehavior) fait passer un système Niagara après ses attaches (`UsePrereqs`) ou le force en premier ou en dernier. Un système peut avoir un [pas fixe](https://dev.epicgames.com/documentation/en-us/unreal-engine/setting-your-display-rate). **Inconnue** : je n'ai trouvé aucun mode documenté qui dessine un système Niagara à pas fixe entre deux ticks, ni qui le retarde sur un corps interpolé.
- **Godot.** L'[interpolation physique](https://docs.godotengine.org/en/stable/tutorials/physics/interpolation/physics_interpolation_introduction.html) dessine les nœuds de la scène entre deux ticks, au prix d'un retard ; `reset_physics_interpolation` coupe un saut. La prise en charge des particules est partielle : la documentation 2D ne couvre que `CPUParticles2D`, et l'[issue #92006](https://github.com/godotengine/godot/issues/92006) montre des `GPUParticles2D` mal dessinées sous interpolation. **Inconnue** : le comportement actuel de `GPUParticles3D` (`interpolate`, `fixed_fps`) sous interpolation physique.

**Conclusion pour CasaEngine.** Aucune des trois sources ne fournit de règle documentée pour un effet porté par un corps interpolé. Nous appliquons la règle de fond d'ADR-0323 : ce que pilote la logique est dessiné au temps de rendu de son horloge. Cela vaut maintenant aussi pour les effets, sans les simuler une seconde fois et sans les extrapoler.

## État vérifié du dépôt (2026-12-20)

- Base `main` `d5288dd3c`, MGUI `eef1f783`. Branche `chantier/vfx-render-clock`, worktree `D:/development/repo/CasaEngineMonogame-vfx-render-clock`.
- **Le comportement n'existe pas.** `rg RenderInterpolation` ne trouve rien sous `CasaEngine/Framework/Effects/`, `CasaEngine/Framework/Particles/`, `ParticleSystemComponent.cs` ni `StaticModelComponent.cs`. ADR-0323 (Consequences) : « Particles are emitted at the logic position ». [visual-effects.md](../engine/visual-effects.md) : « The effect holds that position between updates, so it may not line up exactly with an interpolated child between logic steps. »
- `VisualEffectRuntime` construit une entité par élément `mesh` ou `particles` (`CreateEntity`), désactivée et cachée. À la naissance (`UpdateElement`), il l'active, la rend visible et place sa racine (`Place`). Il écrit les pistes dans `StaticModelEffectDraw` (`ApplyMesh`) et sur `Entity.IsVisible` (`ApplyVisible`). Il avance les particules par `StepByOwner` (`ApplyParticles`). À la fin, `EndElement` détruit l'entité et libère le `.particle`.
- `CutsceneDirector.Step` : coroutines, caméras, puis `AdvanceEffects`. Un effet lancé pendant les coroutines du pas saute sa première avance (`SkipNextAdvance`). Pour un directeur avancé par le monde, l'effet avance au temps du monde (`Advance(delta)`).
- `CutsceneDirector.RenderInterpolationClock` n'existe que sur un directeur à horloge pilotée par le jeu. Il rattache les racines que le directeur pose (`AttachForRendering`). Un hôte peut aussi rattacher lui-même ses corps à une horloge et laisser ses directeurs sans horloge : c'est le cas mesuré. Le directeur de l'effet n'a alors pas d'horloge. Seule l'entité ancrée en a une.
- `ParticleSystemComponent.Draw` extrait les paquets à chaque dessin, depuis l'état vivant de l'instance (`ParticleRenderPacketExtractor.Extract`), et réécrit `_runtimeInstance.WorldMatrix` avec `WorldMatrixWithScale`. `Particle` est une struct. `ParticleEmitterRuntime.Particles` a une capacité fixe (`Capacity`).
- `RenderInterpolationClock.Commit` appelle `IRenderInterpolated.CaptureStep(keepPrevious, fromAlpha)` sur ses cibles. `Alpha` vaut 1 sans commit, horloge désactivée ou logique en retard. Le chemin de dessin d'une source par horloge existe déjà pour les caméras (`SharesRenderClock`, `CutsceneActionCoroutineFactory.cs`).
- L'aperçu de l'éditeur (`VisualEffectPreviewPlayback`) crée ses directeurs sans horloge de rendu. Son entité de substitution n'en a pas non plus.
- Toute fin de lecture, `Completed` compris, appelle `StopPlayEffects()`, qui détruit aussitôt les effets de la lecture (`CutsceneDirector.cs:744`). Pour les corps, en revanche, le directeur garde les racines rattachées jusqu'au `Step` suivant, pour que le dernier pas soit encore dessiné (`_renderDetachPending`). `ReleaseCutsceneDirector` appelle `Stop`, `StopEffects` et `DetachRenderAttachedRoots` (`WorldRuntimeSystems.cs:82`). `ReleaseRenderInterpolationClock` ferme le scope, mais ne détache aucune cible.
- `BuildAnchor` accepte une entité (avec `child_path` et `bone`), une position fixe (`anchor.Position`) ou le centre de plusieurs entités (`anchor.Targets`). Un `velocity_frame` peut lire une autre entité que l'ancre.
- **Option écartée : lire le joint dessiné (ADR-0342, `TryGetDrawnJoint`).** Une ancre `follow: false` est figée à la naissance, à la pose de logique. La lire au temps de rendu déplacerait l'effet sans le retarder : il apparaîtrait toujours un pas trop tôt. Ce qu'il faut, c'est dessiner l'état de l'effet au même commit que le corps.

## Décisions verrouillées

D1, D9, D10 et D11 sont des choix de l'auteur. D2 à D7 et D12 sont des propositions du rédacteur, revues par le vérificateur ; l'accord de lancement de l'auteur les verrouille, sous réserve de la vérification de T3 pour D12.

| Réf | Décision |
|---|---|
| D1 | Choix de l'auteur : un effet lancé par un directeur dont les corps sont interpolés est dessiné au même temps de rendu qu'eux. Sa date de logique, ses événements et ses traces ne changent pas. Seule l'option A du diagnostic est retenue : aucune horloge n'est donnée aux directeurs de l'hôte. |
| D2 | *Proposée.* **Horloge suivie**, résolue une fois par élément `mesh` ou `particles`, à la construction de l'effet. Elle n'existe que si le directeur a une horloge pilotée par le jeu (`IsManualClock`). Seule l'ancre effective de l'élément décide ; un `velocity_frame` ne compte pas. **Une entité** (avec ou sans `child_path`) : l'horloge de sa racine, sinon la première trouvée en remontant les entités parentes (règle de `SharesRenderClock`), sinon celle du directeur. **Une position fixe** : l'horloge du directeur. **Plusieurs cibles** : leur horloge commune si toutes la partagent ; sinon celle du directeur, avec un seul avertissement par élément et par instance. Sans horloge trouvée, l'élément est dessiné comme aujourd'hui. La résolution ne se refait pas : une horloge rattachée par l'hôte après le départ de l'effet n'est pas reprise. Un effet d'un directeur avancé par le monde ne change jamais. |
| D3 | *Proposée.* **Règle de dessin.** **Interpolé** : la transformation de la racine (position, orientation, échelle), par le mécanisme d'ADR-0323 (`LocalTransformRenderState`), comme celle des corps ; `fromAlpha` ne s'applique qu'à elle. **Par pas** : la visibilité (naissance, fin, piste `visible`), les valeurs de `StaticModelEffectDraw` et les particules. Il n'y a pas d'interpolation par particule. Chaque élément suivi garde deux états par pas, P et L. À tout commit qui n'est pas au même instant que le précédent, P prend l'ancien L, **quel que soit `fromAlpha`**, et L prend l'état courant. Un état par pas avance donc d'un pas à chaque commit et ne recule jamais, même quand l'intervalle raccourcit (gigue d'image, `Commit()` sans `lateSeconds`, 144 Hz pour 15 pas/s). Avec `keepPrevious` (commit au même instant), P est conservé et seul L change. Hors du scope de rendu, rien ne change. Dans le scope, on dessine L si `Alpha >= 1`, P sinon. |
| D4 | *Proposée.* **Apparition.** Un élément né au pas k est dessiné à partir du commit qui suit, ou dès `Alpha >= 1` après le commit de k. Il apparaît donc avec la pose k du corps. Sa racine est remise à zéro à la naissance, sans glissade depuis la construction. **Disparition.** Une fin de logique au pas e reste dessinée jusqu'au commit qui suit e : l'entité vit un commit de plus, sans logique. Un élément d'un seul pas est donc dessiné un intervalle entier. **Fin de lecture `Completed`** : ses éléments suivis passent par la même libération différée, comme les corps (`_renderDetachPending`). C'est le cas même si un gestionnaire `Ended` démarre aussitôt une autre lecture : la fin reste `Completed`. Le « remplacement » ne vise qu'un `Play` appelé pendant une lecture en cours. **Immédiats, comme aujourd'hui** : `Stop`, `StopEffect(s)`, une lecture `Stopped` ou `Failed`, le remplacement d'une lecture, `ReleaseCutsceneDirector` et `World.Clear`. **Mécanique** : les éléments en attente vivent dans une liste du directeur séparée de `_effects`, à capacité préallouée. `EffectCount`, `IsEffectPlaying` et `IsEnded` ne les voient pas. Chaque élément note le `CommitCount` de son horloge à sa fin. Le directeur le libère au premier `Step` où ce compte a augmenté d'au moins deux (au premier commit, L est « fini » ; au second, P l'est aussi), ou dès que l'horloge n'est plus dans `RenderInterpolationClocks` du monde. Ce test est en O(n), sans allocation. Si l'hôte n'avance plus le directeur, l'élément reste jusqu'à l'une des libérations immédiates : c'est une limite écrite dans l'ADR. |
| D5 | *Proposée.* **Particules nées dans le pas, sous-émetteurs.** Elles appartiennent à l'état du pas : les enfants d'événements (ADR-0344) nés dans la même avance sont capturés avec leurs parents. Émission, collisions, événements, graines et compteurs restent ceux de la logique. |
| D6 | *Proposée.* **Coût.** Les états P et L (deux tampons `Particle[Capacity]` par émetteur, les valeurs de dessin, la visibilité) sont alloués à la construction de l'élément. Commit, avance et dessin n'allouent rien. La copie n'a lieu qu'au commit et ne porte que sur les particules vivantes. |
| D7 | *Proposée.* Non concernés, bit pour bit : les effets sans horloge résolue, les effets des directeurs avancés par le monde et l'aperçu de l'éditeur. Les éléments `bound_meshes` suivent D9 et D12. Formats `.vfx`, `.particle` et `.cutscene` inchangés. Les dates de logique, les événements, `StepIndex`, `ElapsedSeconds`, `IsEnded`, `EffectCount` et `IsEffectPlaying` ne changent pas. **Effet observable**, à écrire dans l'ADR : pour un élément suivi, `Entity.IsVisible` reste vrai de la naissance à la libération, et ne reflète plus la visibilité de logique, qui passe par l'état de l'élément. L'entité « Effect '…' element n » reste dans `World.Entities` jusqu'à sa libération (O3). |
| D9 | Réponse de l'auteur à O1 (2026-12-20) : « Dans le plan ». L'état que posent les éléments `bound_meshes` est gardé par commit dans le modèle à squelette : opacité, teinte (couleur et quantité), mélange, superposition, ainsi que la visibilité de la cible. Il est dessiné selon la même règle que D3 et C8, sans allocation par pas, avec ses tests. Hors horloge, le défaut reste bit pour bit (tâche T3). |
| D10 | Réponse de l'auteur à O2 (2026-12-20) : « Non, toujours actif ». Aucune option par directeur : le dessin au temps de rendu s'applique toujours dès qu'une horloge est résolue (D2). La preuve de non-régression vaut pour les effets sans horloge. La comparaison avant/après de la démo se fait contre `d5288dd3c` (T4). |
| D11 | Réponse de l'auteur à O3 (2026-12-20) : « Accepter ». L'entité d'un élément fini vit un commit de plus (D4) et reste dans `World.Entities` jusqu'à sa libération. C'est écrit dans l'ADR-0351. |
| D12 | *Proposée.* **Portée de D9.** La capture appartient au modèle, pas à l'effet. Un `SkinnedMeshComponent` dessiné sur une horloge (il a une pose de rendu rattachée, ADR-0323) garde, à chaque commit, P et L de `Opacity`, `BaseTintColor`, `BaseTintAmount`, `BlendOverride` et `BlendLayering`. Il les dessine selon D3 dans le scope, et selon la logique hors du scope (C8). L'entité dont la racine est rattachée à une horloge garde de même P et L de sa visibilité. Ses enfants suivent son état dessiné par la hiérarchie. La règle vaut donc pour tout écrivain de ces valeurs sur un corps rattaché, l'apparition, la disparition et le fondu d'une cutscene (ADR-0319) compris, que son directeur soit à pas fixe ou avancé par le monde. C'est la règle de fond d'ADR-0323 (ce que pilote la logique est dessiné au temps de rendu de son horloge) ; on évite ainsi deux temps de dessin pour une même valeur selon qui l'écrit. Un modèle ou une entité sans horloge ne change pas. |
| D8 | Revue indépendante du plan, puis accord de lancement ; recette de l'auteur avant toute fusion. Ni le plan, ni l'ADR, ni le code, ni les commits ne nomment un jeu ou un projet utilisateur. |

## Règles d'exécution pour l'agent

- Travailler sur `chantier/vfx-render-clock`, jamais sur `main`, sans push ni fusion. Une tâche et un commit atomique à la fois, avec indexation fichier par fichier. Passer à 🚧 au départ, puis noter le résultat et le statut dans le même commit. Ne laisser aucun 🚧 en fin de session. En cas d'inconnue bloquante : ⚠️, question dans « Points ouverts », arrêt.
- Suivre `AGENTS.md` : pas d'allocation, de LINQ ni de closure dans les chemins chauds ; runtime indépendant de l'éditeur. Build des deux solutions avant ✅. Un contrôle manuel manquant laisse la tâche en 🧪. Documentation moteur, ADR et commits en anglais.

## Légende des statuts

⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

## Validation globale

`dotnet build CasaEngine.MonoGame.sln`, `dotnet build CasaEngine.Editor.MonoGame.sln`, `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` et `bash Tools/check-docs.sh --strict`, sans nouvelle erreur. Lancer la démo de T4 avant de soumettre la recette. Avant chaque commit, contrôle de noms : aucun nom de jeu, de projet utilisateur, d'attaque, d'acteur ou d'effet propre à un hôte dans le diff.

## Phase 1 — Runtime, démo

### ⏳ T1 — Horloge suivie et dessin des éléments `mesh`

- Objectif : D2, D3 et D4 pour les éléments `mesh`, ainsi que le cycle de vie commun aux deux types (résolution, rattachement, libération différée). Pour rester atomique, T1 place aussi le filtrage de visibilité dessinée dans `ParticleSystemComponent.Draw` pour un élément suivi (C5). Sans cela, une piste `visible` à 0 sur un élément `particles` suivi ne masquerait plus rien entre T1 et T2. Les particules restent dessinées depuis l'état vivant jusqu'à T2.
- Fichiers : `VisualEffectRuntime.cs`, `CutsceneDirector.cs` (liste d'attente préallouée, libération différée dans le passage des effets, fin `Completed`, vidage immédiat dans `StopEffect(s)` et dans la libération du directeur), `WorldRuntimeSystems.cs` si `ReleaseCutsceneDirector` doit vider la liste, `StaticModelEffectDraw.cs` et son lecteur de dessin, `ParticleSystemComponent.cs` (visibilité seule), un état de rendu interne d'élément (`IRenderInterpolated`), tests sous `CasaEngine.Tests/Effects/` ; ADR-0351 `Proposed`, son index, [visual-effects.md](../engine/visual-effects.md) et [render-interpolation.md](../engine/render-interpolation.md).
- Étapes :
  1. Résoudre l'horloge selon D2 dans `BuildMesh` et `BuildParticles`, en réutilisant la règle de remontée de `SharesRenderClock`. Rattacher la racine de l'élément et son état de rendu à cette horloge. Les détacher à la libération : la destruction de l'entité détache déjà sa racine (`SceneComponent.Detach`). Rien n'est ajouté quand le monde libère l'horloge : son scope n'est plus ouvert, et le dessin hors scope lit l'état de logique de l'élément (étape 2).
  2. Pour un élément suivi, écrire la visibilité (naissance et piste `visible`) dans l'état de logique de l'élément, pas sur `Entity.IsVisible` : l'entité reste active et visible de la naissance jusqu'à sa libération. Pour un élément suivi, le dessin du modèle et celui des particules lisent **toujours** l'état de l'élément, jamais `Entity.IsVisible`. Hors du scope, c'est l'état de logique : visibilité de logique, « fini » vaut caché, valeurs de logique de `StaticModelEffectDraw`. Dans le scope, c'est l'état choisi par D3. Jusqu'à T2, le dessin des particules n'en lit que la visibilité. Remettre l'interpolation de la racine à zéro à la naissance (`ResetTransformInterpolation`).
  3. À la fin de logique d'un élément suivi, ou à la fin `Completed` de sa lecture, ne plus avancer ni écrire l'élément. Garder l'entité et le `.particle`, le placer dans la liste d'attente avec le `CommitCount` noté, puis le libérer selon D4. `Stop`, `Discard`, `StopEffect(s)`, `Stopped`, `Failed`, le remplacement, la libération du directeur et `World.Clear` vident la liste aussitôt.
  4. ADR-0351 : règle, résolution de l'horloge, contrat de l'hôte (commit après les pas et les lancements d'effets de l'image ; un effet lancé après le commit apparaît un commit plus tard), limites (échelle interpolée, particules par pas, directeur qui n'avance plus), option écartée (ADR-0342), effet observable sur `Entity.IsVisible` et `World.Entities` (D11), absence d'option par directeur (D10). Remplacer dans la doc la phrase « may not line up exactly ».
- Validation :
  - **Non-régression, méthode.** Écrire d'abord les scénarios de non-régression : sans horloge résolue, et pour un directeur avancé par le monde dont l'ancre est sur un corps rattaché. Les lancer sur `d5288dd3c`, dans une worktree jetable, pour relever les références : placements, `Entity.IsVisible`, valeurs de `StaticModelEffectDraw`, en `BitConverter.SingleToInt32Bits`. Les figer ensuite comme constantes dans les tests de la branche. On compare composante par composante sur les bits, sans tolérance. Les tests existants des effets, des cutscenes et de l'interpolation restent verts.
  - Nouveaux tests, à 15 pas/s, avec un corps rattaché, un directeur sans horloge et une ancre sur le corps :
    - ancre `follow: false` sur un os : un élément né au pas k n'est pas dessiné avant le commit k+1 ; à ce commit, il apparaît avec le corps à `Alpha = 0`, donc à sa pose k ;
    - ancre `follow: true` ou ancre sur la racine : la racine dessinée de l'élément est égale à l'interpolation du corps ;
    - un élément d'un seul pas est dessiné un intervalle entier, puis libéré ; de même après un commit précoce (`fromAlpha < 1`) ;
    - avec `Alpha >= 1` (logique en pause ou horloge désactivée), l'état L est dessiné ; avec `keepPrevious`, P est conservé ;
    - une lecture `Completed` qui finit au pas d'un effet d'un pas le dessine encore un intervalle ; `Stopped` et `StopEffects` le retirent aussitôt ;
    - libération au `CommitCount` attendu, ou dès que l'horloge a quitté le monde ; `EffectCount` et `IsEffectPlaying` ne voient pas la liste d'attente ;
    - résolution D2 : par l'horloge du directeur pour une position fixe ; horloge commune de plusieurs cibles, ou celle du directeur avec un seul avertissement ; `velocity_frame` sans effet ; une horloge rattachée après le départ n'est pas reprise ;
    - piste `visible` à 0 sur un élément `particles` suivi : rien n'est soumis ;
    - dessin hors du scope (horloge libérée par le monde, ou scope non ouvert) : un élément masqué par sa piste et un élément fini en attente ne sont pas soumis ; un élément visible est dessiné à sa pose de logique ;
    - les dates de logique, les événements et les compteurs sont identiques avec et sans horloge.
  - Test d'allocation nulle sur pas, commit et dessin.
- Commit : `feat(vfx): draw effect meshes at the render time of their clock`

### ⏳ T2 — Particules au temps de rendu

- Objectif : D3, D5 et D6 pour les éléments `particles`.
- Fichiers : `ParticleSystemComponent.cs`, `ParticleRenderPacketExtractor.cs` (extraction depuis un tampon donné, sans changer la signature publique existante), `VisualEffectRuntime.cs`, tests sous `CasaEngine.Tests/Particles/` et `CasaEngine.Tests/Effects/`, ADR-0351 et doc mis à jour.
- Étapes :
  1. Au commit, copier les particules vivantes de chaque émetteur (indices compris, pour le tri stable) dans L, après avoir fait passer L dans P. Utiliser les tampons alloués à la construction.
  2. Dans le scope, extraire depuis l'état choisi par D3, avec la matrice monde dessinée passée à l'extraction, sans l'écrire dans l'instance de logique. Hors scope et sans horloge, garder le chemin actuel.
  3. Bornes et culling sur la logique, comme pour les corps (ADR-0323). Documenter le décalage d'au plus un pas.
- Validation : les paquets d'un effet sans horloge sont identiques bit pour bit aux références relevées sur `d5288dd3c` puis figées, selon la méthode de T1 (`SingleToInt32Bits` des champs flottants, champs entiers et ordre des paquets). Avec horloge : les particules nées au pas k, enfants de contact et de mort compris, apparaissent au commit suivant ; un émetteur `Local` suit la racine interpolée ; les événements, `LastEmittedCount` et les contacts sont identiques avec et sans horloge ; aucune allocation par commit ni par dessin.
- Commit : `feat(particles): draw effect particles at the render time of their clock`

### ⏳ T3 — État des `bound_meshes` au temps de rendu

- Objectif : D9 et D12. Les valeurs que posent les éléments `bound_meshes` sur un corps rattaché, et la visibilité de la cible, sont dessinées avec la pose du corps, au lieu d'un pas avant.
- Fichiers : `SkinnedMeshComponent.cs` et l'état de rendu de sa pose (`SkinnedMeshRenderPose.cs`, capture au commit), le lecteur de ces valeurs dans le dessin à squelette (`RiggedModel.cs` ou le chemin qui lit `Opacity`, `BaseTint*`, `BlendOverride` et `BlendLayering`), `Entity.cs` (visibilité dessinée d'une entité rattachée et de sa hiérarchie) ; tests sous `CasaEngine.Tests/Effects/`, `CasaEngine.Tests/Animations/` ou leur voisin existant ; ADR-0351, [visual-effects.md](../engine/visual-effects.md) et [render-interpolation.md](../engine/render-interpolation.md).
- Étapes :
  1. À chaque commit de l'horloge de la pose de rendu, capturer les cinq valeurs dans L et passer l'ancien L dans P, selon D3 (P conservé avec `keepPrevious`, `fromAlpha` sans effet sur ces valeurs). Les tampons sont alloués quand la pose de rendu est rattachée ; aucune allocation par pas, par commit ni par dessin.
  2. Le dessin lit ces valeurs depuis l'état du modèle : l'état D3 dans le scope, la valeur de logique hors du scope. Faire de même pour la visibilité de l'entité dont la racine est rattachée : elle est capturée au commit de la racine, et les enfants et le proxy de jeu suivent l'état dessiné du parent.
  3. Une remise à zéro de la racine (`ResetInterpolation`, `Teleport`) remet aussi ces états à zéro (P = L = logique). Un détachement les libère.
  4. ADR-0351 : portée de D12, effet sur les apparitions, disparitions et fondus de cutscene d'un corps rattaché ; aucun changement pour un modèle sans horloge.
- Validation :
  - **Non-régression** : un modèle et une entité sans horloge donnent, pour un effet `bound_meshes` et pour une cutscene qui fond, cache et montre, les mêmes valeurs dessinées que les références relevées sur `d5288dd3c` puis figées, selon la méthode de T1. Les tests existants des modèles à squelette, des cutscenes (ADR-0319) et de l'interpolation restent verts.
  - **Nouveaux tests**, sur un corps rattaché à 15 pas/s :
    - une opacité, une teinte, un mélange ou une superposition posés au pas k sont dessinés au commit k+1, avec la pose k ;
    - la visibilité de la cible cachée au pas k reste dessinée jusqu'au commit k+1, et ses enfants suivent ;
    - avec `Alpha >= 1`, l'état L est dessiné ; avec `keepPrevious`, P est conservé ; un commit précoce ne saute aucun état ;
    - hors du scope (horloge libérée ou scope non ouvert), ce sont les valeurs de logique qui sont dessinées ;
    - la restauration des valeurs à la fin de l'élément est dessinée au commit suivant ;
    - un effet `bound_meshes` d'un directeur avancé par le monde, sur un corps rattaché, suit la même règle (D12) ;
    - aucune allocation par pas, par commit ni par dessin.
- Commit : `feat(rendering): draw skinned material values at the render time of their clock`

### ⏳ T4 — Démo de recette

- Objectif : faire voir à l'auteur un corps qui réagit au pas même où naît un effet ancré sur lui.
- Fichiers : `CasaEngine.Demos/Demos/EffectAssetDemo.cs` (ou une variante sélectionnée par variable d'environnement), un `.vfx` et son entité sous `Projects/SkinnedAnimationSample` avec `AssetInfos.json` et `README.md`, [notes de démo](../engine/demos-check-notes.md).
- Étapes :
  1. Un corps rattaché par l'hôte à une horloge de 15 pas/s, et un directeur sans horloge. Au pas k, un clip dont la clé 0 saute loin de la pose d'attente démarre, et un impact `follow: false` naît, ancré sur un os de ce clip. Ajouter des bouffées `particles` prises tour à tour sous deux os pendant une course.
  2. Le commit vient après les pas et les lancements. Commandes : **R** avance d'un pas, **S** met en pause ou reprend, **Espace** rejoue ; `CASAENGINE_EFFECT_DEMO_PAUSE_STEP` fige au pas k. Une ligne à l'écran donne le pas dessiné du corps et celui de l'effet.
  3. Ajouter au même pas k un éclair de teinte `bound_meshes` sur le corps touché (D9).
  4. **Comparaison avant/après (D10).** La démo n'utilise que des API déjà présentes à `d5288dd3c`. On applique son commit, sans le garder, dans une worktree jetable à `d5288dd3c` (`git worktree add`, `git cherry-pick --no-commit`). On fige les deux versions au même pas avec `CASAENGINE_EFFECT_DEMO_PAUSE_STEP`, puis on capture k et k+1 de chaque côté. La planche « avant / après » est présentée à l'auteur. La worktree jetable est supprimée ensuite.
- Validation : lancement de la démo ; capture au pas k et au suivant, où l'impact apparaît avec la clé 0 du corps ; le `.vfx` s'ouvre dans l'éditeur, et l'aperçu est inchangé.
- Commit : `feat(demos): demonstrate effects drawn with their interpolated body`

## Points ouverts

Les trois points ont été tranchés par l'auteur le 2026-12-20. Aucun point ne reste ouvert.

| Réf | Sujet | Réponse de l'auteur |
|---|---|---|
| O1 | Les éléments `bound_meshes` changent l'opacité, la teinte et le mélange du corps lui-même au pas de logique. Le changement se voit donc un pas avant la pose. Les retarder demanderait de garder par commit, dans `SkinnedMeshComponent`, l'opacité, la teinte, le mélange, la superposition et `Target.IsVisible`, sans mécanisme existant. Le vérificateur recommandait de le laisser hors du plan. | « Dans le plan » : tâche T3, D9 et D12. |
| O2 | Faut-il une option par directeur (par exemple `CutsceneDirector.DrawEffectsAtRenderTime`, `true` par défaut) pour revenir à l'ancien dessin, comme le mode par nœud de Godot ? Le vérificateur recommandait oui, `true` par défaut. | « Non, toujours actif » : pas d'option (D10), comparaison de la démo contre `d5288dd3c` (T4). |
| O3 | L'entité d'un élément fini vit un commit de plus (D4). Elle reste visible dans `World.Entities` pendant cet intervalle. Le vérificateur recommandait d'accepter, comme pour les corps (`_renderDetachPending`). | « Accepter » : écrit dans l'ADR-0351 (D11). |

## Hors périmètre

- Donner une horloge de rendu aux directeurs de l'hôte (option A2 du diagnostic), changer la date de logique d'un effet, couper le mélange au début d'un clip.
- Interpoler les particules une à une ou les pistes autres que la transformation.
- Les sons, les caméras, les pistes caméra et l'aperçu de l'éditeur.
