# Plan agent IA — Particules en maillage, sol et événements

Plan proposé le 2026-12-18, **à approuver puis à lancer explicitement**. Aucun code n'est lancé par sa rédaction. Proposition d'architecture : [ADR-0344](../decisions/0344-particle-meshes-and-contact-events.md). Les décisions D1 à D3 fixent le mandat ; les solutions détaillées dans les tâches sont les recommandations O1 à O7, pas des arbitrages acquis.

## Objectif

Créer et éditer un effet où des particules peuvent être des maillages statiques aux couleurs de sommet, avec un lacet tiré individuellement et une pose d'émission acquise sur un os animé. Un plan de sol peut provoquer un rebond perturbé, compter les contacts et éteindre la particule au N-ième contact. Un sous-émetteur peut faire naître des particules au point d'un contact, d'une naissance ou d'une mort, sur le même pas. Une ancre d'élément `.vfx` peut projeter chaque prise sur le sol. Les données restent en secondes, degrés et unités du monde.

**Équivalent moderne.** [Unreal Niagara : Mesh Renderer](https://dev.epicgames.com/documentation/en-us/unreal-engine/render-module-reference-for-niagara-effects-in-unreal-engine), [Particle Spawn (Initial Mesh Orientation, Inherit Velocity et Skeletal Mesh Location)](https://dev.epicgames.com/documentation/en-us/unreal-engine/particle-spawn-group-reference-for-niagara-effects-in-unreal-engine), [Particle Update (Collision)](https://dev.epicgames.com/documentation/en-us/unreal-engine/particle-update-group-reference-for-niagara-effects-in-unreal-engine) et [Event Handlers](https://dev.epicgames.com/documentation/en-us/unreal-engine/events-and-event-handlers-in-niagara-effects-for-unreal-engine) séparent l'initialisation, la simulation, le rendu et la réponse à un événement côté CPU. [Unity Shuriken : Renderer](https://docs.unity3d.com/6000.0/Documentation/Manual/PartSysRendererModule.html), [Collision/Planes](https://docs.unity3d.com/6000.0/Documentation/Manual/PartSysCollisionModule.html) et [Sub Emitters](https://docs.unity3d.com/6000.0/Documentation/Manual/PartSysSubEmitModule.html) offrent les analogues directs ; [VFX Graph : Events](https://docs.unity3d.com/Packages/com.unity.visualeffectgraph@17.0/manual/Events.html) distingue aussi événement, données associées et naissance. [Godot GPUParticles3D](https://docs.godotengine.org/en/stable/classes/class_gpuparticles3d.html) expose les passes de maillage, une graine fixe et un sous-émetteur ; [ParticleProcessMaterial](https://docs.godotengine.org/en/stable/classes/class_particleprocessmaterial.html#class-particleprocessmaterial-property-sub-emitter-mode) propose le déclenchement au contact. Ici, on reprend cette séparation par réglages typés, sans graphe exécutable ni simulation GPU. Projeter la position d'une prise sur un plan et reprendre l'orientation de son os sont des options CasaEngine, pas une API copiée de ces moteurs.

## État vérifié du dépôt (2026-12-18)

- `git log -1 --oneline chantier/vfx-editor` et `git status --short --branch` : la base autorisée est `a49b12fcc`, avec les deux System Overview de S3 ; la branche dédiée est propre après création et initialisation des sous-modules.
- `CasaEngine/Framework/Particles/Authoring/ParticleRandom.cs:16-65` : xorshift32 déterministe ; `NextInt` réduit par modulo. `ParticleBurst.cs:39-46` l'utilise déjà ; `Vector3Range.cs:27-32` tire des réels par axe. Étendre uniquement les nouveaux tirages : changer `NextInt` modifierait potentiellement les résultats historiques. `ParticleRuntimeModuleInterfaces.cs:25-92,111-180` : initialisation, gravité, amortissement et courbes, pas de contact ni de réponse d'émetteur.
- `CasaEngine/Framework/Particles/Runtime/ParticleEmitterRuntime.cs:213-270,633-646` : `Update` émet avant de simuler ; `Step` simule les particules déjà vivantes, puis émet celles du pas. `ParticleRuntimeInstance.cs:204-261` avance la liste d'émetteurs et recalcule les bornes. Ces ordres existants ne sont pas interchangeables. `CasaEngine/Framework/Scene/Entities/Components/ParticleSystemComponent.cs:220-269` distingue avance par le monde et par le propriétaire.
- `CasaEngine/Framework/Particles/ParticleEnums.cs:44-51` et `CasaEngine/Framework/Application/Components/ParticleRendererComponent.cs:87-163` : modes `Billboard` / `Sprite`, géométrie de quad face caméra. `ParticleRenderPacketExtractor.cs:21-64` convertit la position locale en position monde puis renseigne le paquet de tri. Le chemin de maillage statique coloré existe pour les éléments `.vfx` via `CasaEngine/Framework/Materials/Runtime/StaticEffectMaterial.cs:9-25,64-86` et `StaticModelEffectDraw`.
- `CasaEngine/Framework/Effects/VisualEffectElements.cs:225-342`, `VisualEffectRuntime.cs:722-823,1063-1101` : une ancre lit une position à l'activation ou en suivi, avec un offset monde et conservation de la dernière lecture disponible. Le maillage `.vfx` a une rotation constante. `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:1332-1364,1690-1713` résout le joint et lit la translation de sa pose logique dans la matrice monde du maillage ; ne pas substituer une pose de dessin.
- Versions courantes : `.particle` 2 (`ParticleEffectAsset.cs:12`, `ParticleEffectAssetJsonSerializer.cs:38-81`) ; `.vfx` 1 (`VisualEffectAsset.cs:14`, `VisualEffectAssetJsonSerializer.cs:55-108`). `simulation_space`, `gravity`, `gravity_scale` sont déjà écrits et lus (`ParticleEffectAssetJsonSerializer.cs:290-325`). Ils ne sont pas dans l'Inspector `.particle` (`CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.cs:645-715`).
- Les projections des panneaux `ParticleAssetInspectorPanel.cs:183-200,602-626` et `VisualEffectAssetInspectorPanel.cs:235-264,833-864` partagent les identifiants de sélection de S3 avec l'Inspector. Reprendre leurs transactions et la validation d'aperçu, pas un deuxième éditeur. Contrats de référence : [ADR-0324](../decisions/0324-visual-effect-assets.md), [ADR-0329](../decisions/0329-particle-arc-axis-velocity-damping-uniform-size.md) et [ADR-0337](../decisions/0337-visual-effect-editor-workspace.md).

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Branche `chantier/particle-events` depuis `chantier/vfx-editor` au commit autorisé `a49b12fcc` ; ADR-0344 réservée, `Proposed`. |
| D2 | Livrer les capacités de l'objectif dans le système générique, sans régression des anciens assets. Tous les nouveaux réglages sont éditables ; la gravité, son facteur et l'espace de simulation existants le deviennent aussi. |
| D3 | Contrôles automatisés, exemple catalogué, démo et documentation. Pas d'allocation par particule et par pas ; pas de graphe de scripts, de câblage ni de simulation GPU. |

## Règles d'exécution pour l'agent

- Ne commencer qu'après réponses groupées aux points ouverts, approbation du plan **et** lancement explicite de l'auteur. Exécuter dans l'ordre des dépendances ; une tâche à la fois sur `chantier/particle-events`, jamais sur `main`. Mettre la tâche en 🚧 avant de commencer, noter résultat et verdict indépendant, passer en ✅, 🧪 ou ⚠️ et committer avec ce plan. Jamais de 🚧 en fin de session.
- Un commit atomique et compilable par tâche, en anglais ; indexer fichier par fichier, relire le diff indexé et contrôler avec le sujet que rien de spécifique à un projet client n'entre dans le moteur. Aucun push ni fusion sans demande.
- L'exécutant Copilot et le vérificateur indépendant Claude Opus 5.5 sont distincts. Contrôler build, preuves et régressions ; un résultat bloquant ou un comportement inconnu devient ⚠️ avec une question, puis arrêt. Une recette visuelle non faite reste 🧪. Une tâche non retenue par l'auteur est retirée ou révisée avant lancement, jamais exécutée par défaut.
- Séparation runtime / éditeur : sérialisation des données et exécution dans le moteur, édition/sauvegarde dans les couches d'éditeur existantes. Aucune dépendance ni réorganisation générale. Pas de LINQ, closure, chargement, allocation ou diagnostic formaté par particule dans les boucles ; restaurer les états GPU touchés. Les tests et assets annoncés comme nouveaux ne sont créés que par leur tâche.
- Retour arrière : réversion des seuls commits de ce chantier, en ordre inverse et après accord, sans annuler S3. Un ancien exécutable ne lit pas un asset sauvegardé au nouveau numéro ; conserver les sources d'assets antérieures et documenter ce point, sans migration globale.
- Plan et notes de recette en français ; code, documentation produit, ADR et commits en anglais.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : validé et committé.
- ⚠️ Blocked : décision, preuve ou correction manquante.

## Validation globale

- À chaque tâche avec du code : `dotnet build CasaEngine.MonoGame.sln` et/ou `dotnet build CasaEngine.Editor.MonoGame.sln` selon le périmètre, plus `dotnet test CasaEngine.Tests\CasaEngine.Tests.csproj` avec les classes concernées. En fin de chantier : les deux solutions, le projet de tests entier, `bash Tools/check-docs.sh --strict` et le smoke des démos `ParticleSystemDemo` et `EffectAssetDemo` ([notes de démo](../engine/demos-check-notes.md)).
- Comparer les témoins de base. Avec une graine, les mêmes poses et les mêmes entrées de temps : même série de naissances, contacts et morts, mêmes attributs échantillonnés. Vérifier deux cadences fixes séparément et un train de deltas monde reproductible ; ne pas promettre une trajectoire égale entre horloges. Vérifier au minimum position, vitesse, orientation, compte et ordre des événements, âge du nouveau-né et état du parent à la sortie du pas.
- Mesurer à froid séparément, puis exiger **0 octet alloué** sur le thread mesuré pour les pas et dessins stabilisés, après préchauffage jusqu'à la capacité du scénario (dont saturation, contacts et sous-émission). Relever capacités et mémoire des buffers, coût CPU d'update/extraction/dessin et appels de dessin avec un effet mixte et un témoin historique à compte comparable ; signaler toute régression inexpliquée. Pas d'entité, de ressource GPU ou de matériau créé par particule.
- Recette auteur dans le runtime **et** l'éditeur : maillage coloré et orienté, mouvement de l'os, contacts et étincelles, prises au sol, Stop/Restart et reprise au même pas. Puis édition, annulation/rétablissement et sauvegarde/réouverture de la copie cataloguée ; la simple inspection du JSON ne tient pas lieu de recette.

---

## Phase 0 — Contrats et témoin avant modification

### ⏳ T0.1 — Figer les références et les budgets

- Rôles : Executor Copilot `gpt-6.1-terra` (Medium) ; vérificateur Claude Opus 5.5 (Medium).
- Objectif : isoler le comportement historique et établir les mesures qui serviront aux phases suivantes.
- Sources : tests `ParticleStepPlaybackTests`, `ParticleEffectAssetJsonSerializerTests`, `VisualEffectAssetSerializationTests`, `VisualEffectRuntimeTests`, `ParticleRenderPacketExtractorTests` ; démos et fixtures existantes du [chantier S3](vfx-editor-tasks.md).
- Étapes :
  1. Capturer sur la base les suites à graine fixée pour une rafale en fin de cycle, un mélange de sprites, une ancre à offset monde et deux placements `follow` distincts. Conserver un témoin de lecture des versions particulaires 1/2 et d'effet 1.
  2. Décrire le protocole de mesure (capacités, cadence, captures de pas et compteurs de rendu), repérer le budget du sample et arrêter si un résultat de base n'est pas reproductible. Retenir des tolérances float explicites pour les cas géométriques avant de mesurer le nouveau chemin.
- Validation : tests témoins verts sur la base, mêmes résultats sur deux exécutions, relevé avec le commit et les paramètres précis.
- Commit : `test(particles): capture legacy playback and rendering references`

## Phase 1 — Initialisation et rendu du maillage (après T0.1)

### ⏳ T1.1 — Tirages discrets et lacet initial

- Rôles : Advanced Executor Copilot `gpt-6.2-sol` (High) ; vérificateur Claude Opus 5.5 (Medium).
- Objectif : tirer sur une grille finie, en réutilisant la graine et sans déplacer les anciens tirages.
- Fichiers : `CasaEngine/Framework/Particles/Authoring/` (`ParticleRandom`, initialisation et plages), `Runtime/ParticleRuntimeModuleInterfaces.cs`, `Runtime/Particle.cs`, `Serialization/ParticleEffectAssetJsonSerializer.cs` dans le même système, tests de plages et de sérialisation de `CasaEngine.Tests/Particles/`.
- Étapes :
  1. O1/O2 : proposer un support `origine + pas × i`, `i` entier uniforme de `0` à `nombre−1`, pas positif et valeurs finies. L'entier simple est le pas de 1. Vérifier la cardinalité, les bornes et que les points ne se confondent pas par arrondi dans le type stocké. Le nouveau tirage rejette la zone qui ne se partage pas également dans le domaine **non nul** de `NextUInt` ; éviter débordement et biais de modulo. Un singleton ne consomme rien. Le `NextInt` historique et les plages continues restent inchangés.
  2. Appliquer le support discrétisé, sur option, au lacet de maillage et aux axes de l'ajout de vitesse initiale ; réutiliser le même contrat pour les perturbations de T3.1. Rester indépendant des tirages de taille, vie, flipbook et autres modules sur le chemin ancien. Initialiser/réinitialiser les nouveaux champs de chaque emplacement recyclé.
- Validation : bornes atteignables, supports à cardinalité non puissance de deux, singleton, pas fractionnaire en unités du monde, données invalides, preuve de réduction sans biais et test ciblant les valeurs rejetées, même trace à graine fixée et égalité avec T0.1 quand désactivé.
- Commit : `feat(particles): add seeded discrete spawn sampling`

### ⏳ T1.2 — Mode de rendu Mesh (après T1.1)

- Rôles : Advanced Executor Copilot `gpt-6.2-sol` (High) ; vérificateur Claude Opus 5.5 (Medium).
- Objectif : rendre une particule avec le modèle statique catalogué, sans la transformer en entité.
- Fichiers : `ParticleEnums.cs`, module de rendu, sérialiseur et paquets sous `CasaEngine/Framework/Particles/` ; `ParticleRendererComponent.cs`, chemin `StaticModelEffectDraw` / `StaticEffectMaterial`, ressources d'aperçu et tests de rendu/chargement concernés.
- Étapes :
  1. O3 : un modèle statique par émetteur ; charger et garder ses ressources par l'infrastructure d'assets, hors boucles. Conserver couleurs de sommet, texture éventuelle, modulation, taille uniforme (composante X de la taille existante), orientation et opacité par particule. Lacet autour du haut local de l'émission, distinct de la rotation de billboard. En `World`, la pose du nouveau-né est détachée ; en `Local`, le paquet compose la pose avec celle de l'instance.
  2. Réutiliser matériaux et géométrie statiques partagée ; garder le tri des paquets mixtes et couper un lot de quads quand l'ordre exige un maillage. Dimensionner les buffers hors mise à jour/dessin jusqu'aux capacités déclarées ; étendre les bornes de culling par l'enveloppe du modèle orienté et mis à l'échelle. Refuser les combinaisons non prises en charge (dont flipbook/miroir de quad en mode Mesh), signaler un asset introuvable/incompatible au chargement ou en Problems, sans le remplacer par un billboard.
- Validation : tests des paquets et bornes, ressources cataloguées et échec contextualisé, deux orientations distinctes en scène (local et monde), couleurs de sommet avec et sans texture, ordre mixte et profondeur, états GPU restaurés, témoin de quads intact.
- Commit : `feat(rendering): draw static meshes as particles`

## Phase 2 — Pose d'émission et prises au sol (après T1.2)

### ⏳ T2.1 — Ancre de pose et projection au sol pour les éléments VFX

- Rôles : Advanced Executor Copilot `gpt-6.2-sol` (High) ; vérificateur Claude Opus 5.5 (Medium).
- Objectif : placer un maillage `.vfx` ou l'émetteur d'un élément `particles` à la position et, sur option, dans l'orientation du joint ; projeter indépendamment la position de chaque prise.
- Fichiers : `VisualEffectElements.cs`, `VisualEffectRuntime.cs`, `VisualEffectValidator.cs`, `VisualEffectAssetJsonSerializer.cs`, résolution existante des sources d'ancre dans `CutsceneActionCoroutineFactory.cs`, tests d'effet et d'aperçu.
- Étapes :
  1. O4 : reprendre la même source et la même phase logique que l'ancre actuelle. Composer joint et monde pour obtenir une pose rigide (position et rotation, sans transmettre l'échelle à l'orientation), puis composer la rotation de l'élément ou le lacet du nouveau-né. Exposer l'offset en axes du joint sur option ; garder l'offset monde par défaut. Sans os unique ou si la pose ne donne pas une rotation rigide exploitable, diagnostiquer plutôt que prétendre hériter. Ne pas changer les lecteurs caméra/son ni le contrat de `.cutscene`.
  2. O5 : appliquer paramètres d'offset et offset, puis projeter le point final sur `Y = hauteur` monde. `follow: false` fige la pose finale à l'activation de **chaque** élément ; `follow: true` la relit une fois par avance active, avant d'émettre. Une émission `World` lit la pose courante mais n'est pas réorientée ensuite. Une ancre suivie devenue indisponible garde la dernière pose complète avec diagnostic unique ; il n'y a pas de pose de substitution silencieuse si aucune lecture valide n'a eu lieu. Une ancre d'action sans ces options reste inchangée.
- Validation : deux os animés ou un os à deux instants donnent deux positions projetées distinctes à hauteur non nulle ; décalage d'axes avec rotation non triviale, échelle sur la hiérarchie, première prise et perte en suivi, détachement `World`, suivi d'un maillage `.vfx`, `follow: false`/`true`, substitutions signalées et témoins caméra/son intacts.
- Commit : `feat(effects): inherit bone poses and project anchor samples`

## Phase 3 — Contact et sous-émission (après T2.1)

### ⏳ T3.1 — Collision d'une particule contre le plan de sol

- Rôles : Advanced Executor Copilot `gpt-6.2-sol` (High) ; vérificateur Claude Opus 5.5 (Medium).
- Objectif : rebond et fin de vie par compte de contacts, sans corps physique par particule.
- Fichiers : simulation/sérialisation sous `CasaEngine/Framework/Particles/`, `ParticleEmitterRuntime.cs`, `ParticleRuntimeModuleInterfaces.cs`, `Particle.cs` et tests de simulation.
- Étapes :
  1. O5/O6 : collision ponctuelle opt-in en `World` sur un plan défini par sa hauteur. Après accélération et amortissement linéaire de vitesse existants (`Drag`), tester le segment de déplacement (courbe de vitesse comprise, non négative pour ce mode) contre le plan. À l'intersection, compter une fois ; poser `v'Y = max(0, -restitution × vY + jitterY)` et `v'XZ = rétention × vXZ + jitterXZ`. Consommer le temps restant une fois avec la même valeur de courbe, sans recalcul des forces ; l'amortissement par axe existant reste après le déplacement. Le trajet sans contact garde son calcul antérieur.
  2. À `N > 0`, le contact `N` fournit sa position et son rang avant destruction ; ne pas tirer de rebond inutile. `N = 0` ne limite pas le compte. Une particule déjà sous le plan est replacée au sol ; un mouvement entrant peut compter un premier contact, mais une particule en appui n'en génère pas d'autres sans décollage. Une expiration naturelle prévue avant intégration garde la priorité existante. Réinitialiser le compteur et l'état d'appui lors d'un recyclage.
- Validation : sans forces ni perturbations, de `(0 ; 3 ; 0)` à vitesse `(2 ; −4 ; 0)`, sur `Y = 2`, une avance de 0,5 s avec restitution/rétention de 0,5 donne le contact `(0,5 ; 2 ; 0)` et finit à `(0,75 ; 2,5 ; 0)`. Tester aussi franchissement rapide, départ sur/sous le plan, mouvement sortant, repos sans contact répété, seuils premier/deuxième contact, supports par axe, long délai monde et pas fixe, refus de `Local` et aucun écart sans collision.
- Commit : `feat(particles): bounce and expire particles on ground contact`

### ⏳ T3.2 — Sous-émettre dans le pas de l'événement (après T3.1)

- Rôles : Advanced Executor Copilot `gpt-6.2-sol` (High) ; vérificateur Claude Opus 5.5 (Medium).
- Objectif : utiliser `Birth`, `Contact` et `Death` comme déclencheurs internes, sans imposer un callback ni une horloge au client.
- Fichiers : définition et sérialisation de l'asset particulaire, `ParticleRuntimeInstance.cs`, `ParticleEmitterRuntime.cs`, et tests de lecture et de playback.
- Étapes :
  1. O7 : lier dans le même asset une source à un émetteur dédié, par identifiant stable résolu une fois, avec type d'événement et nombre d'enfants. La cible reçoit seulement les événements, pas le taux/burst ordinaire ; elle ne peut pas être source dans cette version. Refuser références invalides, auto-liaisons et chaînes. À la naissance mémoriser la position initiale ; au contact, l'intersection avant recyclage avec rang ; à la mort, la dernière position valide et sa cause. `Stop`/clear ne simulent pas une mort. Si le contact termine le parent : `Contact` puis `Death`, chacun au plus une fois pour cette transition.
  2. Capturer les données par valeur dans des buffers bornés, dans l'ordre stable parcours des sources/particules puis règles déclarées. Vider les événements après l'avance normale de tous les émetteurs, avant bornes et extraction : enfant à l'âge zéro en sortie du **même** `Step` ou `Update`, pas de double avance ni de deuxième horloge. Les enfants déjà vivants continuent si la source cesse d'émettre, jusqu'à la fin de vie ou celle de l'élément `.vfx`. Les enfants partent du point monde de l'événement ; pas de vitesse du parent transmise implicitement. À saturation, refuser les nouvelles naissances en excès dans l'ordre prévu, compter les refus sans journal par pas et ne pas recycler un vivant.
- Validation : sur les deux horloges, une naissance et deux contacts produisent chacun exactement la sous-émission demandée, contact terminal inclus, avec disparition du parent au même pas et origine/âge exacts ; mort par durée puis par contact et absence d'événement sur nettoyage. Tester cible placée avant/après la source, concurrence pour la capacité, copie avant recyclage, ordre reproductible même graine, comptage indépendant des refus, absence d'allocation et série identique après Restart/seek.
- Commit : `feat(particles): spawn sub-emitters on particle events`

## Phase 4 — Édition, démo et recette (après T3.2)

### ⏳ T4.1 — Inspector et piles de S3

- Rôles : Advanced Executor Copilot `gpt-6.2-sol` (High) ; vérificateur Claude Opus 5.5 (Medium).
- Objectif : rendre chaque nouveau champ utilisable sans éditer le JSON et montrer chaque nouveau groupe dans System Overview.
- Fichiers : `ParticleAssetInspectorPanel.cs`, `VisualEffectAssetInspectorPanel.cs`, `VisualEffectAssetEditing.cs`, contrôles d'aperçu/validation et tests d'Inspector et de projection existants.
- Étapes :
  1. `.particle` : choix du maillage catalogué, lacet et grilles discrètes, gravité/facteur et espace, sol/restitution/rétention/compte/perturbations, émetteur cible et règles Birth/Contact/Death. `.vfx` : héritage de pose, axes d'offset et réglages de projection. Afficher unités, valeur désactivée, combinaisons refusées et erreurs de référence dans le chemin existant de Problems/Preview ; une substitution de preview reste explicitement dégradée.
  2. Ranger dans les groupes existants quand c'est clair ; tout nouveau groupe (par exemple Collision ou Sub Emitters) a une rangée S3 sélectionnable avec le même identifiant et la même cible Inspector. Pas d'arête d'événement. Choisir la cible dans l'Inspector ; renommage/réordre préservent l'identifiant, suppression invalide signalée. Utiliser transactions de document, annuler/rétablir, sauvegarder et rouvrir ; conserver les onglets, timeline et transport.
- Validation : `ParticleAssetInspectorPanelTests`, `VisualEffectAssetInspectorPanelTests`, `VisualEffectAssetEditingTests`, `VisualEffectPreviewPlaybackTests` et smoke. Chaque réglage est changé puis relu ; sélection de la pile, undo/redo, validation de la cible, aperçu au même pas et ancien témoin intact.
- Commit : `feat(editor): author particle meshes, collisions and sub-emitters`

### ⏳ T4.2 — Exemple catalogué, mesure et recette (après T4.1)

- Rôles : Executor Copilot `gpt-6.1-terra` (Medium) ; vérificateur Claude Opus 5.5 (Medium).
- Objectif : prouver le parcours complet avec des données d'exemple réutilisables.
- Fichiers : `CasaEngine.Demos/Demos/EffectAssetDemo.cs`, sample catalogué sous `Projects/SkinnedAnimationSample`, [Particle system features](../engine/particle-system-features.md), [Visual effects](../engine/visual-effects.md) et notes de démo.
- Étapes :
  1. Monter un exemple de douilles colorées éjectées depuis un os animé, avec un rebond, extinction au deuxième contact et étincelles à la naissance/aux deux contacts ; projeter des prises successives de poussière sur le plan. Inclure un témoin billboard. Partager des assets éditables entre recette runtime et éditeur ; proposer, dans l'aperçu de la démo, des repères simples du plan et des points de contact issus de la simulation, sans modifier la physique.
  2. Documenter les versions, valeurs par défaut, unités, ordre et limites des événements, saturation et symptômes de liaison invalide. Exécuter les builds, tests, mesures et les deux recettes de la validation globale ; joindre au verdict les comptes, traces en secondes, captures, version de l'asset et mesures. Un résultat visuel non regardé par l'auteur reste 🧪.
- Validation : deux contacts sur le cas de référence, disparition au second, étincelles au bon point et sans pas de retard sur les deux contacts, captures à graine et poses identiques, absence de fuite après Stop/Restart. Mesures avant/après publiées dans la note de tâche ; verdict de l'auteur séparé.
- Commit : `docs(particles): demonstrate mesh contacts and event bursts`

---

## Points ouverts

À soumettre ensemble à l'auteur. Si un choix différent est retenu, ajuster plan, ADR et critères avant de commencer la tâche concernée.

| Réf | Sujet | Recommandation et alternative | Tâches |
|---|---|---|---|
| O1 | Versions et migration | Passer `.particle` à 3 et `.vfx` à 2 à leur première extension ; lire les anciens fichiers avec valeurs neutres, omettre les réglages optionnels neutres et n'écrire les nouveaux en-têtes qu'à la sauvegarde. Sans changement de numéro, un ancien lecteur pourrait ignorer un contact ou un mode d'ancre et jouer autre chose. | T1.1–T3.2 |
| O2 | Support et graine | Grille finie inclusive par origine, pas et nombre ; réduction sans biais réservée aux nouveaux réglages et même graine existante. Un catalogue de valeurs arbitraires ou pondérées apporterait plus de souplesse mais une autre UI et davantage de validation. | T1.1, T3.1 |
| O3 | Profil de maillage | Un seul modèle par émetteur, taille uniforme, matériau d'effet statique texturé ou non, alpha ou additif, profondeur de lecture et tri des paquets préservés ; pas de nouveau chemin d'instancing imposé avant profilage. Multimaillages, éclairage, autres modes de mélange ou rotation angulaire 3D peuvent suivre si un cas est établi. | T1.2 |
| O4 | Pose et repère | Héritage explicite sur une ancre d'élément à os unique, pose logique rigide et offset local optionnel ; la vitesse de départ locale est orientée par la pose, sans ajouter la vitesse linéaire de l'os. Garder position seule et axes monde par défaut ; pas de nouvel échantillonneur de pose. | T2.1 |
| O5 | Sol | Plan horizontal à hauteur monde éditable par module/ancre, même convention pour les deux, sans nouvelle donnée `.world` ni dépendance à la physique ; collision `World` seulement dans cette tranche. Un plan orienté, un sol géométrique ou `Local` avec ancre mobile impliquent d'autres conventions. | T2.1, T3.1 |
| O6 | Loi et bord du contact | Intersection du déplacement, restitution normale et rétention tangentielle dans `[0,1]`, perturbations signées en unités monde/s, un contact au plus par pas et maintien au sol sans répétition. Notifier le N-ième même s'il tue. L'alternative multi-contacts/sous-pas complexifie le budget et la date logique. | T3.1, T3.2 |
| O7 | Routage et capacité | Un niveau dans le même `.particle`, identifiants stables pour les participants seulement, cibles dédiées, ordre déterministe et refus comptés à saturation. Étendre aux chaînes ou à d'autres assets demanderait un budget de propagation et un contrat de vie distinct. | T3.2, T4.1 |

## Hors périmètre

- Graphe de scripts ou de calcul, ports, câblage des modules ou événements, expressions utilisateur, compilateur, HLSL d'auteur ou backend de simulation GPU. Le System Overview ne projette que les groupes et la composition, conformément à S3.
- Collision avec les décors ou des corps dynamiques, friction de corps rigide, rayon/collision du volume des maillages, collisions entre particules, glissement de surface, sol par raycast ou modification du monde physique. Pas de réécriture du cycle de vie particulaire.
- Maillages skinnés comme particules, morphing, nouveaux modèles de shader utilisateur ou de transparence ; pas d'animation 3D angulaire généralisée, de transmission de vitesse d'os ou de changement des systèmes caméra/son. Pas de signal de gameplay, de callbacks publics ou de nouveau format de séquence.
