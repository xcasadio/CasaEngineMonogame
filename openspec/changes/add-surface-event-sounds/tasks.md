# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Branche dédiée `chantier/surface-event-sounds`, créée depuis `main` (`503aa99ef`). Builds : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`. Tests : ciblés par `dotnet test --filter`, suite complète par groupes sous le chien de garde (`Tools/test-resources/run-test-groups.sh`, règles d'`AGENTS.md`). Chaque tâche commence par un test qui échoue, écrit et constaté en échec avant le code.

Préalable rempli le 2026-12-23 : l'auteur a retenu les onze recommandations de `design.md` (Q1 à Q11) et a approuvé et lancé ce changement. Tests ciblés seulement, sous le verrou de tests partagé de la machine ; la suite complète est planifiée par le coordinateur. Dépendance : le changement `add-animation-event-sounds` (ADR-0408, ADR-0409) ; si son archivage crée `openspec/specs/skeletal-animation-events/` avant celui-ci, les exigences `ADDED` de ce changement s'y ajoutent sans conflit.

## 1. Données et lecture du sol

- [x] ✅ 1.1 Caractériser l'ordre « contrôleur avant entités » : test qui fait marcher une entité à contrôleur sur deux triangles de tags différents et lit, dans un `SkinnedMeshComponent` de la même entité, `LastContact.GroundSurfaceTag` pendant sa propre mise à jour ; il doit valoir le tag du triangle atteint dans cette mise à jour du monde (design, Context, ordre). Puis test en échec de la lecture « surface sous une entité » (contrôleur au sol, contrôleur en l'air, sans contrôleur avec champ, sans rien, balayage physique), puis code interne qui la rend (D4, Q7, Q10), sans nouvelle API publique sauf accord de l'auteur. Un écart d'ordre arrête la tâche en ⚠️ avec la question.

  Validation : tests dans `CasaEngine.Tests/Physics/` (sur le modèle de `CharacterControllerSolidTests`) verts ; mesure d'allocation nulle de la lecture (`AllocationWindow.Start()`) ; build `CasaEngine.MonoGame.sln`.

  Résultat : `EntityGroundSurfaceTests` (8 cas, `CasaEngine.Tests/Physics/`) écrits d'abord contre une lecture vide : le test d'ordre est vert d'emblée (le sol lu par un autre composant de l'entité pendant sa mise à jour est celui que le contrôleur a calculé dans la même mise à jour du monde, ordre confirmé), et les deux tests qui attendent un tag échouaient. Puis `EntityGroundSurface` (interne, `CasaEngine/Framework/Scene/Entities/Components/EntityGroundSurface.cs`) : contrôleur au sol → `LastContact.GroundSurfaceTag`, contrôleur pas au sol → aucun tag, sinon `TrySampleGround` du champ du monde à la racine relevée de `ProbeMargin` = 1e-3 le long de l'axe haut du champ de triangles (sinon de la politique d'espace du monde), chute `MaxDropDistance` = 0,5 (Q7) ; aucune API publique. 8 tests verts, allocation nulle mesurée ; build `CasaEngine.MonoGame.sln` sans erreur. Constat : en mode `HeadingDeflect`, un contrôleur posé au-dessus de son triangle est remis sur le plan, il est donc au sol ; le cas « pas au sol » est testé en mode `Footprint`.

- [x] ✅ 1.2 Format `surfaces` : tests en échec d'aller-retour (avec, sans, ordre conservé, fichier d'ADR-0408 réécrit à l'octet près, `.model` d'ADR-0409 idem, `.anim2d` conservé) et de chaque erreur de format et de clip (D3) ; puis `AnimationEventSurfaceSoundAsset`, `AnimationEventSoundAsset.Surfaces`, lecture et écriture dans `AnimationEventAssetJsonSerializer`, `AnimationEventSurfaceSound` et `AnimationEventSound.Surfaces`, conversion et validation dans `AnimationAssetDataConverter`, recopie par `RetargetProcessor` (les entrées n'ont pas d'os : recopie telle quelle).

  Validation : tests dans `CasaEngine.Tests/Animation/AnimationEventSoundDataTests.cs` verts, tests existants de `CasaEngine.Tests/Animation/` verts ; build `CasaEngine.MonoGame.sln`.

  Résultat : nouveau fichier `CasaEngine.Tests/Animation/AnimationEventSurfaceSoundDataTests.cs` (16 cas : aller-retour dans l'ordre, liste vide non écrite, `.skeletonAnim` d'ADR-0408 réécrit à l'identique, `.model` et `.anim2d` conservés, quatre erreurs de format, trois erreurs de clip, double sans casse, conversion aller et retour, reciblage) ; 12 en échec contre les seuls types, puis verts. Types : `AnimationEventSurfaceSoundAsset(Surface, SoundAssetId)` et `AnimationEventSoundAsset.Surfaces` (égalité entrée par entrée, pour que l'égalité d'un événement reste celle de ses clés) ; `AnimationEventSurfaceSound(Surface, SoundAssetId)` avec `SoundAsset` en `init`, et `AnimationEventSound.Surfaces`. Clé `surfaces` lue et écrite par `AnimationEventAssetJsonSerializer` ; validation et résolution des `.sound` d'entrées dans `AnimationAssetDataConverter.CreateEventSound`. Le reciblage garde la liste par `with`, sans changement de code. 596 tests de `CasaEngine.Tests/Animation/` verts ; build `CasaEngine.MonoGame.sln` sans erreur.

- [x] ✅ 1.3 Détention : tests en échec (le `.sound` d'une entrée est acquis avec le `.skeletonAnim` et rendu avec lui ; idem par `SkinnedMesh` pour `animation_events` ; `.sound` d'entrée introuvable journalisé une fois, clip chargé) ; puis acquisition et libération dans `AnimationClipLoader` et `SkinnedMesh` (D6). Rédiger l'ADR-0418 (format, choix, repli, Q2, Q3, Q5, Q6, Q8) et l'inscrire dans `docs/decisions/README.md`.

  Validation : `AnimationEventSoundLoaderTests` verts ; `bash Tools/check-docs.sh --strict` ; build `CasaEngine.MonoGame.sln`.

  Résultat : `CasaEngine.Tests/Animation/AnimationEventSurfaceSoundLoaderTests.cs` (4 cas) : les deux tests du `.skeletonAnim` échouaient (le chargeur n'acquérait que le son par défaut), le test du `.model` passait déjà (le `SkinnedMesh` acquiert par le résolveur, appelé pour chaque entrée), comme le test d'entrée introuvable. `AnimationClipLoader` acquiert maintenant aussi les `.sound` des entrées, une fois par identifiant distinct (et non une fois par citation, comme écrit en D6 : c'est la règle existante du chargeur, gardée) ; le message d'un son introuvable ne dit plus « the event plays no sound » mais qu'il ne joue rien à la place de ce son. ADR-0418 écrit (Accepted) et inscrit dans `docs/decisions/README.md`. 600 tests de `CasaEngine.Tests/Animation/` verts ; build `CasaEngine.MonoGame.sln` sans erreur ; `check-docs` remplacé par un contrôle des liens par script (voir la tâche 3.3).

## 2. Lecture du son par surface

- [ ] ⏳ 2.1 Lecteur : tests en échec dans `AnimationEventSoundPlaybackTests` (service audio de test) : entrée `wood` jouée sur un sol `wood` ; défaut sur un tag inconnu, sans tag, sans sol, contrôleur en l'air ; entrée non chargée : rien ; casse ignorée ; groupe `feet` qui arrête le pas précédent d'une autre surface ; un seul son par événement et par mise à jour sur une boucle franchie plusieurs fois ; `IsEditorPreview` : rien et aucun échantillon ; préchargement des `.sound` d'entrées par `Preload` ; aucune allocation au `Flush` avec surfaces (D7). Puis code dans `AnimationEventSoundPlayer` (constructeur, `Preload`, `Play`), lecture du sol une fois par `Flush` (D4, D5).

  Validation : tests verts ; tests de `CasaEngine.Tests/Animation/` et `CasaEngine.Tests/Audio/` verts ; build des deux solutions. Rédiger l'ADR-0419 (identité de surface = `SurfaceTag`, lecture sous l'entité, Q1, Q4, Q7, Q9, Q10, suites : tag sur colliders physiques) et l'inscrire dans l'index.

## 3. Éditeur, sample, documentation

- [ ] ⏳ 3.1 Éditeur : test en échec de `AnimationClipPreviewPanel.DescribeEventSound` (défaut puis `surface → nom` dans l'ordre du fichier, id si l'asset est absent du catalogue) ; puis code, en lecture seule (D8).

  Validation : test vert ; build `CasaEngine.Editor.MonoGame.sln` ; ouverture du `Soldier_Walk.skeletonAnim` du sample dans l'éditeur, vérification de la ligne (capture envoyée à l'auteur, non versionnée) ; sinon 🧪.

- [ ] ⏳ 3.2 Sample `Projects/SkinnedAnimationSample` (Q11) : un `.collisionMesh` de sol à deux zones de tags différents (OBJ `usemtl`, importé par l'éditeur), installé par `CollisionMeshComponent` ; un second `.sound` de pas (fichier audio créé pour le sample, libre de droits) ; des `surfaces` sur les événements de `Soldier_Walk` ; deux soldats posés chacun sur une zone. Test de chargement du sample en échec d'abord (le `.skeletonAnim` lu porte les `surfaces`, le sol porte les deux tags) ; mise à jour du `README.md` du sample.

  Validation : test vert ; lancement du sample par le lanceur, écoute des deux pas par l'auteur (validation manuelle : 🧪 tant qu'elle manque) ; build `CasaEngine.MonoGame.sln`.

- [ ] ⏳ 3.3 Documentation : `docs/engine/skinned-mesh-animation.md` (clé `surfaces`, choix, défaut, cas sans surface, limites : racine, balayage sans tag), `docs/engine/walk-mesh.md` (le tag de surface choisit les sons d'événement), `docs/engine/audio-system.md` (renvoi), en-têtes `Verified against` et `Verification` ; ligne des systèmes dans `docs/documentation-coverage.md`. Revue `doc-verifier` des pages touchées.

  Validation : `bash Tools/check-docs.sh --strict` sans violation ; `openspec validate add-surface-event-sounds --strict` ; verdict `doc-verifier` rapporté tel quel.

## 4. Validation finale

- [ ] ⏳ 4.1 Build des deux solutions ; suite complète par groupes sous le chien de garde (aucun autre `testhost` en marche) ; sample lancé une fois ; revue indépendante du code (agent `general-purpose`, modèle opus) avec verdict rapporté.

  Validation : résultats exacts recopiés ici ; tout échec repasse la tâche concernée en ⚠️ ou 🧪.
