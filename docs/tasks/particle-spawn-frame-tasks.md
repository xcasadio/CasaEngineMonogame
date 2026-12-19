# Plan agent IA — Position de naissance et repère de vitesse des particules

Plan proposé, ni approuvé ni lancé. Les décisions D1–D3 reprennent le mandat ; O1–O4 sont à trancher par l'auteur avant exécution. ADR-0346 réservée : la rédiger à l'exécution, après arbitrage.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Éditer indépendamment la source de la position de naissance et le repère de la vitesse initiale. Prélever les deux sur le même pas logique, puis simuler en espace monde. Exemple : une douille naît à la main animée, part selon les axes du corps et ne suit ensuite ni la main ni le corps.

**Modern equivalent** : Unity VFX Graph écrit séparément les attributs de naissance avec des blocs [Set Attribute](https://docs.unity3d.com/Packages/com.unity.visualeffectgraph@17.0/manual/Block-SetAttribute.html) dans [Initialize Particle](https://docs.unity3d.com/Packages/com.unity.visualeffectgraph@17.0/manual/Context-Initialize.html) ; Shuriken permet de fournir `position` et `velocity` séparément via [EmitParams](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/ParticleSystem.EmitParams.html), avec `Simulation Space = World` dans le [module Main](https://docs.unity3d.com/6000.0/Documentation/Manual/PartSysMainModule.html). Niagara compose `Skeletal Mesh Location` et `Add Velocity` avec un vecteur résolu via une entrée dynamique dans [Particle Spawn](https://dev.epicgames.com/documentation/en-us/unreal-engine/particle-spawn-group-reference-for-niagara-effects-in-unreal-engine), puis simule globalement avec [Local Space désactivé](https://dev.epicgames.com/documentation/en-us/unreal-engine/emitter-settings-reference-for-niagara-effects-in-unreal-engine). Godot `GPUParticles3D` avec [`local_coords = false`](https://docs.godotengine.org/en/stable/classes/class_gpuparticles3d.html#class-gpuparticles3d-property-local-coords) peut initialiser la translation de `TRANSFORM` et `VELOCITY` séparément dans [`start()`](https://docs.godotengine.org/en/stable/tutorials/shaders/shader_reference/particle_shader.html), avec un repère de vitesse fourni au shader. CasaEngine sépare les deux entrées à la naissance, sans ajouter de graphe exécutable ni de simulation GPU.

## État vérifié du dépôt (2026-12-19)

- Base `7eb2df62b` (`main` à l'ouverture du chantier), MGUI épinglé à `6958902586b9391ffd527a740744bd5bca23ac10`. Arbre de travail propre avant le plan.
- `CasaEngine/Framework/Effects/VisualEffectRuntime.cs:401-441,633-736,851-885,1150-1257` : un élément `particles` charge un `.particle`, résout une seule ancre (ou celle de `PlayEffect`) et applique sa pose avant l'avance des particules. L'ancre sait lire une racine ou un os et peut appliquer un offset et une projection. `inherit_bone_rotation` alimente la racine de l'élément et `WorldEmissionRotation` des émetteurs avec la rotation du même os.
- `CasaEngine/Framework/Particles/Runtime/ParticleEmitterRuntime.cs:104-106,207-215,748-758` et `ParticleRuntimeModuleInterfaces.cs:25-114` : `WorldMatrix` donne la position de la forme ; `WorldEmissionRotation` (ou le chemin matriciel par défaut) oriente le vecteur de forme, le supplément `VelocityAdd` et le maillage à la naissance en espace monde. Aucun chemin ne résout un deuxième repère de vitesse ; détourner `WorldEmissionRotation` changerait aussi le maillage. Les naissances sur événement remplacent la position par celle de l'événement.
- `CasaEngine/Framework/Effects/Serialization/VisualEffectAssetJsonSerializer.cs:16-119` écrit `.vfx` v1 par défaut et v2 pour la pose étendue. `CasaEngine/Framework/Particles/Authoring/ParticleEffectAsset.cs:12` : `.particle` v3. Voir [ADR-0344](../decisions/0344-particle-meshes-and-contact-events.md) et le [plan des maillages et contacts](particle-events-tasks.md).
- `CasaEngine.Editor/Controls/VisualEffectAssetInspectorPanel.cs:1276-1280,1366-1474` édite l'ancre ; `ParticleAssetInspectorPanel.cs:684-720` édite l'initialisation et l'espace de simulation. `CasaEngine.EditorServices/Effects/VisualEffectAssetEditing.cs:465-489` recense les rôles ; `VisualEffectPreviewPlayback.cs:129-168` les lie à un seul stand-in. `VisualEffectPreviewAssessment.cs:92-123` peut proposer une position neutre pour certaines ancres ordinaires ; elle ne prouverait pas le fonctionnement de deux sources.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Deux sources éditables dans l'asset et l'éditeur : l'une fournit la position de naissance, l'autre les axes de la vitesse initiale. La racine et un os nommé doivent pouvoir servir de source. |
| D2 | Lire les deux sur le même pas ; après la naissance la particule vit en espace monde. La rotation du repère n'ajoute ni translation ni vitesse de déplacement de sa source. |
| D3 | Le commit courant contient seulement le plan et son index. Relecture puis approbation et lancement explicites ; ADR-0346 à l'exécution. |

## Proposition de format et de comportement

Sous réserve des points ouverts, garder `anchor` comme source de la position et de la pose d'émission. Proposer sur le même élément `particles` un objet facultatif `velocity_frame` :

```json
{
  "anchor": {
    "target": "$actor",
    "child_path": "Rig/Soldier",
    "bone": "mixamorig:LeftHand",
    "inherit_bone_rotation": true
  },
  "velocity_frame": {
    "target": "$actor",
    "child_path": "Rig/Soldier"
  }
}
```

`target` désigne une entité ou un `$role`, `child_path` un descendant facultatif, `bone` un os facultatif de l'entité résolue (sinon sa racine). Le repère ne porte ni position fixe, ni liste de cibles, ni offset, ni projection. L'absence de `anchor` garde le repli actuel sur l'ancre de l'action ; l'absence de `velocity_frame` garde tout le comportement actuel. La variante retenue dans cette proposition s'applique aux émetteurs ordinaires de l'élément et laisse les sous-émetteurs sur événement inchangés. Refuser un élément qui configure ce repère mais référence un émetteur ordinaire `Local`, plutôt que modifier sa simulation sans le dire.

Proposer `.vfx` v3 seulement lorsqu'au moins un élément utilise le nouveau champ ; écrire `version` et `schema_version` ensemble. Relire v1, v2 et v3, conserver l'écriture minimale v1 ou v2 sans le champ et diagnostiquer un champ v3 sous une version inférieure ou sur un autre type d'élément. Les exécutables v2 rejettent la v3 ; aucune réécriture en masse ni changement de format ou de comportement des `.particle` autonomes. Un même `.particle` reste réutilisable par des `.vfx` avec des liaisons différentes.

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/particle-spawn-frame`**, partie de `main` à `7eb2df62b`. Ne jamais committer sur `main`, fusionner ou pousser sans demande.
- **Une tâche à la fois, un commit atomique par tâche.** Passer en 🚧 au début ; noter la validation puis passer en ✅ ou 🧪 avant le commit, avec la mise à jour du plan incluse. Ne jamais laisser une tâche en 🚧. En cas de blocage, passer en ⚠️, ajouter la question et s'arrêter. Indexer fichier par fichier, jamais les changements d'autrui.
- **Build obligatoire** avant ✅ pour le code ; lancer les tests concernés. Exécuter les builds seulement après contrôle d'absence du verrou de conversion demandé pour le chantier. Un build indisponible ou une recette visuelle manquante laisse la tâche en 🧪, avec la raison.
- Garder le runtime indépendant de l'éditeur ; pas d'allocation, de LINQ, de closure ni de résolution par nom dans le pas de simulation. Pas de changement du générateur, des tirages historiques ni du rendu hors périmètre.
- Plan et réponses en français ; code, commits, documentation moteur et ADR en anglais.

## Légende des statuts

- ⏳ Todo : pas commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : tâche validée et committée.
- ⚠️ Blocked : décision ou correction requise avant de poursuivre.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` sans erreur ; `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` avec les nouvelles assertions et les couvertures historiques.
- Même asset, graine, poses logiques et pas : naissance et trajectoire reproductibles dans le runtime et l'aperçu pour les mêmes entrées. Pas d'exigence d'égalité entre cadences différentes. Vérifier les chemins horloge du propriétaire et delta du monde.
- Ouvrir le sample dans l'éditeur et dans la démo, observer les naissances à des poses distinctes, vérifier que les particules déjà nées ne se remettent pas à suivre. Vérifier édition, rechargement, pas-à-pas et arrêt de l'aperçu. `bash Tools/check-docs.sh --strict` pour les documents touchés.

---

## Phase 1 — Contrat, sérialisation et simulation

### ⏳ T1.1 — Appliquer un repère distinct au seul vecteur initial

- Objectif : lire deux sources sur le même pas et rendre le format utilisable sans changer le chemin historique.
- Fichiers : `VisualEffectAsset.cs`, `VisualEffectElements.cs`, `VisualEffectValidator.cs`, `VisualEffectAssetJsonSerializer.cs`, `VisualEffectRuntime.cs`, `ParticleEmitterRuntime.cs`, `ParticleRuntimeModuleInterfaces.cs`, tests `VisualEffectAssetSerializationTests`, `VisualEffectRuntimeTests` et `ParticleStartVelocityTests` ; ADR-0346 et index des ADR.
- Étapes :
  1. Enregistrer les décisions approuvées dans ADR-0346. Ajouter le format et sa validation additive. Au montage, résoudre les deux références une fois, avec contexte d'asset, d'élément et de source en cas d'erreur. Réutiliser la résolution des cibles et la lecture logique des joints ; extraire pour la racine ou l'os une rotation rigide normalisée, sans échelle, en appliquant la même politique que la pose d'os existante aux bases non finies, effondrées ou réfléchies. Ne pas lire la pose interpolée de dessin.
  2. Prélever les deux lectures avant toute émission du pas, y compris au pas zéro et à un départ différé. Publier une paire complète seulement ; une lecture partielle ne peut jamais remplacer la précédente. Respecter le suivi et les diagnostics arbitrés en O2/O3. Traiter le premier échec selon le cycle existant : erreur de démarrage à zéro, pas d'émission tant que la paire n'a jamais été valide à un départ différé. Ne pas modifier l'ordre d'avance des particules.
  3. Conserver la transformation existante du point de forme (matrice de l'émetteur), des offsets, de la projection et de l'orientation du maillage. Pour les seules naissances concernées, tourner la direction échantillonnée et le `VelocityAdd` (plage ou grille) par le repère de vitesse, sans changer leur norme ni le nombre ou l'ordre des tirages. Vérifier `InitialVelocity` et `Velocity`. Ne changer ni `WorldEmissionRotation` pour obtenir cet effet, ni la simulation après naissance, ni la position ou la vitesse propre des sous-émetteurs sur événement.
- Validation : aller-retour v1/v2/v3, version minimale après retrait du champ, erreurs de structure/version et de références, rejet du mode `Local` si O1 est retenu. Tester racine et autre os ; deux pas avec points différents et axes non alignés. Par exemple direction `+X` à vitesse 2 et ajout `+Z` de 3 : avec `+X → +Z`, `+Z → −X`, la vitesse initiale attendue est `(-3, 0, 2)` ; au pas suivant, avec `+X → +Y`, `+Z → +Z`, elle est `(0, 2, 3)`. Les positions sont celles de la forme dans la pose de l'ancre, y compris avec un échantillon non nul ; l'échelle et la translation de la source de vitesse ne changent pas ces résultats. Contrôler identité de l'orientation du maillage et du chemin événement, trajectoire déjà en cours inchangée quand les sources bougent, perte/récupération sans paire mixte, et séquence historique à graine fixe.
- Commit : `feat(particles): separate spawn position and initial velocity frame`

## Phase 2 — Édition et aperçu

### ⏳ T2.1 — Éditer les deux sources et vérifier l'aperçu

- Objectif : éditer et prévisualiser la même liaison que le runtime.
- Fichiers : `VisualEffectAssetInspectorPanel.cs`, `VisualEffectAssetEditing.cs`, `VisualEffectPreviewAssessment.cs`, `VisualEffectPreviewPlayback.cs` ou `VisualEffectPreviewViewport.cs` selon le point d'intégration ; tests existants de l'inspecteur et de l'aperçu `.vfx`.
- Étapes :
  1. Dans l'inspecteur d'un élément `particles`, distinguer la source **Anchor** de **Initial Velocity Frame**. Offrir le défaut hérité et l'édition de la cible, du descendant et de l'os, avec les conventions existantes. Mettre à jour l'aperçu par le chemin d'édition habituel ; vérifier annuler/rétablir, sauvegarder et recharger. Avec O1 proposé, l'inspecteur `.particle` ne gagne pas de référence à une entité : il continue à éditer les valeurs initiales et `Simulation Space`.
  2. Faire entrer la seconde source dans la collecte des rôles et dans les diagnostics du stand-in. Le cas main/racine ou main/autre os du même stand-in passe par le runtime commun et doit être visible en lecture, pas-à-pas et reprise. Une ancre ou un repère non résolu ne doit pas produire un aperçu « prêt » via substitution neutre ; utiliser les diagnostics existants et expliciter la limite du stand-in unique, selon O4.
- Validation : test de l'inspecteur (le groupe n'apparaît que pour `particles`), aller-retour avec annuler/rétablir et changement de repère sans changement de l'ancre ; test de l'aperçu avec les deux sources et avec un rôle ou un os introuvable, puis recette Play/Step/Restart/Stop.
- Commit : `feat(editor): edit and preview particle velocity frames`

## Phase 3 — Démo, recette et documentation

### ⏳ T3.1 — Montrer des naissances indépendantes de la trajectoire

- Objectif : démontrer le réglage sur une entité animée avec le même asset dans le runtime et l'éditeur.
- Fichiers : `CasaEngine.Demos/Demos/EffectAssetDemo.cs`, `Projects/SkinnedAnimationSample` (nouveau `.vfx` catalogué et `.particle` seulement si nécessaire), tests de sample, documentation [Visual effects](../engine/visual-effects.md).
- Étapes :
  1. Ajouter un cas autonome à côté de `ParticleContacts.vfx`, sans modifier ce témoin historique. Réutiliser le stand-in du sample : une naissance de référence, une après une rotation de la main seule (même direction), une après une rotation du corps (nouvelle direction). Garder une particule précédente visible pendant ce dernier changement.
  2. Ouvrir le même `.vfx` dans l'éditeur, avec la même entité et des poses comparables, et dans la démo. Documenter la sémantique, le plus ancien schéma écrit, les diagnostics et la limite d'aperçu.
- Validation : contrôle chiffré des points et vecteurs au départ, comparaison au témoin historique et recette visuelle à la cadence documentée du sample ; rejouer deux fois avec les mêmes entrées, vérifier la disparition des systèmes après Stop.
- Commit : `feat(samples): demonstrate independent particle spawn frames`

---

## Risques

- Une rotation réutilisée pour les trois sorties (point de forme, vitesse, maillage) ferait réussir un test de vitesse tout en modifiant la naissance ou le rendu. Comparer les trois séparément et garder un témoin sans le nouveau champ.
- Une paire lue avant/après deux mises à jour d'animation peut décaler la direction d'un pas. Distinguer la pose logique disponible au moment de l'avance de toute interpolation de rendu ; contrôler le pas zéro, le départ différé et les deux horloges.
- L'aperçu lie les rôles au même stand-in et peut masquer une différence entre entités. Le cas à deux entités se vérifie au runtime ; ne pas présenter une substitution de contexte comme une preuve.

## Points ouverts

| Réf | Options et recommandation | Tâche concernée |
|---|---|---|
| O1 | **Portée de la liaison.** (a) Un repère par élément `particles` du `.vfx`, pour ses émetteurs ordinaires `World` ; utiliser plusieurs éléments si nécessaire. (b) Des liaisons individuelles à des émetteurs d'un même élément. (c) Des liaisons portées aussi par un `.particle` autonome. **Recommandé : (a)**, comme l'ancre existante, sans mettre les références de scène dans le `.particle` réutilisable. Confirmer aussi le rejet d'un émetteur `Local` dans un élément opt-in, plutôt qu'une application partielle implicite. | T1.1, T2.1 |
| O2 | **Suivi.** (a) Un seul `anchor.follow` pour la paire : relire les deux au même pas en suivi, figer les deux à l'activation sinon. (b) Un suivi indépendant pour chaque source, permettant une pose fixe et un repère vivant (ou l'inverse). **Recommandé : (a)**, cohérent avec le montage actuel et sans état de suivi supplémentaire. | T1.1, T2.1 |
| O3 | **Perte après la première paire valide.** (a) Garder la dernière paire cohérente et avertir une fois, puis reprendre les prises ensemble dès que possible en suivi. (b) Suspendre les nouvelles naissances jusqu'au retour des sources, sans geler les particules vivantes ; il faudrait alors définir le traitement des rafales manquées. **Recommandé : (a)**, conforme au maintien de la dernière pose de l'ancre actuelle et sans nouvelle règle d'émission. | T1.1 |
| O4 | **Aperçu.** (a) Stand-in unique pour main/racine ou deux os, ou pour des descendants d'une même hiérarchie ; afficher la limite pour des entités distinctes, et les vérifier dans la démo ou les tests runtime. (b) Étendre la configuration de l'aperçu avec plusieurs liaisons de rôles indépendantes. **Recommandé : (a)**, suffisant pour le cas central sans étendre l'éditeur de contexte. | T2.1, T3.1 |

## Hors périmètre

- Simulation locale avec un repère indépendant, prise de vitesse du mouvement de la source, orientation du maillage d'après la vitesse, nouveau comportement des sous-émetteurs, changements de collisions, GPU ou graphe programmable.
- Nouveaux champs dans `PlayEffect`, les ancres des autres éléments, les cutscenes ou les `.particle` autonomes dans l'option recommandée.
