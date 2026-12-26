# Plan agent IA — Seuil d'appui des particules au sol

Plan approuvé et lancé le 2026-12-19. Décision : [ADR-0374](../decisions/0374-configurable-particle-ground-rest-speed.md). La recette de l'auteur précède toute fusion.

## Objectif

Régler par émetteur la vitesse normale sous laquelle un rebond se termine en appui. Une douille doit pouvoir faire un petit rebond, déclencher un sous-émetteur `Contact` à chaque impact et disparaître au deuxième, sans changer le comportement des assets existants.

**Modern equivalent** : le [module Collision d'Unity](https://docs.unity3d.com/6000.0/Documentation/Manual/PartSysCollisionModule.html) expose `Bounce` et `Min Kill Speed` (ce dernier supprime la particule, il ne la pose pas). [Niagara](https://dev.epicgames.com/documentation/en-us/unreal-engine/particle-update-group-reference-for-niagara-effects-in-unreal-engine) sépare `Collision` et `Generate Collision Event` ; un seuil d'appui intégré équivalent n'est pas établi par cette référence.

## État vérifié du dépôt (2026-12-19)

- `main` à `bd9c7e853`, MGUI à `eef1f783`, arbre du chantier propre à sa création.
- [ADR-0371](../decisions/0371-particle-meshes-and-contact-events.md) et `ParticleRuntimeModuleInterfaces.cs:226–286` : la vitesse sortante après restitution et jitter est comparée à `abs(accélération verticale) × dt` ; l'appui bloque les nouveaux contacts. Même sans cette comparaison, `end.Y <= height` peut marquer en appui un vol trop bref pour le pas. `ParticleEmitterRuntime.cs:793–802` distingue le contact terminal de l'expiration.
- `ParticleEmitterDefinition.cs:125–165,209–223`, `ParticleEffectAssetJsonSerializer.cs:12–39,580–651` et `ParticleAssetInspectorPanel.cs:801–822` : pas de réglage d'appui dans le modèle, le JSON ou l'inspecteur. Le format courant est v3 et la sortie sans fonctions v3 reste v2. [ADR-0373](../decisions/0373-independent-particle-spawn-velocity-frames.md) ne change que le repère de naissance dans le `.vfx`.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Choix de l'auteur du 2026-12-19 : rendre le seuil réglable dans le `.particle` et garder le comportement actuel par défaut. |

## Contrat proposé

- `collision.rest_speed` (`RestSpeed`, `float?`) : valeur facultative, finie, supérieure ou égale à zéro, en m/s monde. À l'impact non terminal, comparer au seuil la vitesse normale sortante stockée (`v_out`, composante Y de `Particle.Velocity` calculée après restitution et jitter, bornée à zéro), **avant** la gravité du temps restant et la multiplication par `VelocityOverLifetime`. C'est la vitesse de simulation, pas la vitesse de déplacement. Poser si `v_out <= rest_speed` ; `0` ne pose qu'un rebond de vitesse normale nulle. Champ absent : chemin historique complet, calculs, événements et tirages inchangés bit pour bit.
- Passer `ParticleEffectAsset.CurrentVersion` à 4. Dans le sérialiseur, une constante `RestSpeedVersion = 4` commande le refus du champ en v1–v3 et l'écriture des deux en-têtes en v4 lorsqu'un émetteur porte une valeur, y compris `0`. Une constante `ExtendedModulesVersion = 3` conserve les conditions actuelles d'écriture v3 sans le champ (grilles, Mesh, collision, sous-émission ou `preserveEditorIds`) ; sinon `LegacyWriteVersion = 2`. Lire v1 à v4 et signaler les versions futures avec le maximum courant, 4 ; diagnostiquer un champ hors version ou invalide avec `emitters[i].collision.rest_speed`. L'objet chargé expose `Version = CurrentVersion` comme aujourd'hui. `MigrateToCurrent` réécrit uniquement les deux en-têtes en mémoire, désormais à 4 ; `Save` choisit toujours la version minimale indépendamment de ces en-têtes. Un lecteur v3 refuse les assets qui utilisent le réglage. Pas de migration en masse ni de changement du `.vfx`.

### Retour bref en mode explicite

- Au-dessus du seuil, si la projection discrète reste strictement au-dessus du plan, garder ce déplacement discret. N'utiliser le calcul analytique de repli que quand cette projection ne suffit pas à représenter la séparation.
- Si `v_out > rest_speed` mais que la projection discrète du temps restant donne `end.Y <= height`, vérifier le vol au lieu de marquer l'appui. Avec le facteur de déplacement `s = VelocityOverLifetime > 0`, la hauteur au-dessus du plan à l'instant `t` vaut `s × (v_out × t + a_y × t² / 2)`, où `a_y` est l'accélération verticale effective. Pour `a_y < 0`, le retour est à `t_retour = 2 × v_out / |a_y|`. Si `0 < t_retour <= temps restant`, retenir le point `(impact.X + vX × s × t_retour, height, impact.Z + vZ × s × t_retour)` et la vitesse `(vX, -v_out, vZ)` ; `vX` et `vZ` sont les vitesses après rétention et jitter. La particule reste à ce point, `Grounded = false`, avec un drapeau de retour en attente. Pas de contact ajouté ni de tirage à ce stade.
- Si le retour est plus tardif ou si `a_y >= 0` (aucun retour balistique), avancer Y avec cette formule, garder `vY = v_out + a_y × temps restant`, déplacer X/Z avec la vitesse tangentielle du rebond et garder `Grounded = false`, sans retour en attente. Si le temps restant est nul, la particule part du plan au pas suivant : avec une vitesse Y initiale positive et `s > 0`, évaluer le même vol sur ce pas avec la vitesse stockée avant les forces, et n'émettre un contact que si le retour tombe dans le pas, à `fraction = t_retour / dt`. Avec `s = 0`, pas de séparation ni de retour dans le segment considéré ; ne pas inventer d'impact ni d'appui dû au seuil si `v_out` lui est supérieur.
- Au prochain pas **encore vivant**, consommer une seule fois le retour retenu comme un impact à `fraction = 0`, au point et à la vitesse retenus. L'instant de signalement peut donc être retardé d'au plus un pas. La traînée déjà appliquée avant le premier impact entre dans son calcul ; ni l'amortissement de fin du premier pas ni la gravité ou la traînée du suivant ne modifient la vitesse d'impact retenue. Pour un contact reporté non terminal, ces forces s'appliquent au mouvement qui suit le contact (amortissement après déplacement), pas au contact lui-même. Si le prochain pas expire la particule avant l'intégration, abandonner le retour : `Death` de cause `Lifetime` seul, comme pour tout pas d'expiration. Réinitialiser le drapeau au recyclage. Garder au plus un contact émis par particule et par pas, l'arrêt sur `contact_limit`, l'ordre `Contact` puis `Death` et l'absence de tirage à l'impact terminal ou au repos.

## Règles d'exécution pour l'agent

- Branche `chantier/particle-rest-speed`, depuis `main` `bd9c7e853`. Une tâche à la fois ; passer en 🚧 avant de commencer, puis noter la validation et le statut dans le même commit atomique. Indexer fichier par fichier, jamais les changements d'autrui. Ne pas pousser ni fusionner ; appliquer le contrôle de confidentialité à chaque commit.
- Build obligatoire pour le code ; garder 🧪 tant qu'il manque une validation, et motiver le statut. Sur blocage, passer en ⚠️, ajouter la question et s'arrêter. Ne jamais finir en 🚧. Plan en français ; code, commits, docs moteur et ADR en anglais.

## Légende des statuts

⏳ Todo : à faire · 🚧 In progress : en cours · 🧪 Needs testing : validation incomplète · ✅ Done : validé et committé · ⚠️ Blocked : arrêt sur blocage.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln`, `dotnet build CasaEngine.Editor.MonoGame.sln`, `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` et `python -I Tools/check_docs.py --strict`.
- Dans l'éditeur et la démo, jouer puis rejouer le cas témoin et le cas réglé : un contact puis appui contre deux contacts avec une salve à chacun et disparition de la douille au second. Compter les salves et vérifier leurs points au pas-à-pas ; ne pas déduire les contacts du seul rendu.

## Phase 1 — Contrat, édition et recette

### ✅ T1.1 — Appliquer et enregistrer le seuil

- Objectif : conserver les rebonds faibles sur demande, sans régression du défaut.
- Fichiers : `ParticleEmitterDefinition.cs`, `ParticleEffectAsset.cs`, `ParticleEffectAssetJsonSerializer.cs`, `Particle.cs`, `ParticleRuntimeModuleInterfaces.cs`, tests `ParticleSimulationTests`, `ParticleSubEmitterTests`, `ParticleEffectAssetJsonSerializerTests` ; ADR-0374, index des ADR et [documentation du format](../engine/particle-system-features.md#serialization).
- Étapes :
  1. Avant tout changement de code, relever sur `bd9c7e853` une trace à entrées et graine fixées, avec jitter : bits des positions et vitesses à chaque pas (`BitConverter.SingleToInt32Bits`), `Grounded`, `ParticleRandom.State`, positions, ordinaux et ordre des événements. Figer ces valeurs dans les tests et y comparer la nouvelle exécution sans champ. Pour `CasingContacts.particle` et les autres `.particle` existants du sample, capturer les octets produits par `Load` puis `Save` sur la base, avec le même encodage et formatage ; comparer les sorties octet pour octet, pas les sources JSON que le sérialiseur normalise déjà. Garder les tests de comportement existants, dont `ParticleLegacyBaselineTests`, sans recalibrer leurs attentes.
  2. Ajouter le champ, sa validation modèle et JSON et la sélection de version minimale. Mettre à jour la documentation du format dans ce commit (clé, unités, défaut et v4). Dans l'ADR-0374, amender ADR-0371 pour le seul cas explicite ; noter la grandeur comparée avant `VelocityOverLifetime` et le report assumé du retour bref.
  3. Garder la branche historique intacte. Implémenter le retour bref par un état fixe dans la particule, sans allocation par pas ni nouvelle file.
- Validation : à 4 Hz, `gY = -4 m/s²`, `Y = 0,4375 m`, `vY = -1 m/s`, restitution `0,25`, sans jitter : `v_out = 0,46875 m/s < 1 m/s`. Sans champ, appui ; avec un seuil de `0,25 m/s`, séparation puis contacts 1 et 2, chacun avec un enfant `Contact` d'âge zéro à son point, et mort du parent au second avec `contact_limit: 2`, en `Step` et `Update`.
- Retour bref : mêmes paramètres, position initiale `(0 ; 0,0625 ; 0) m`, vitesse `(1 ; -1 ; 0) m/s`, rétention 1, facteur de déplacement 1, sans traînée ni amortissement. Au pas 1 : impact à `X = 0,03125 m`, reste `0,21875 s`, `v_out = 0,28125 m/s`, retour après `0,140625 s`. Émettre seulement le contact 1 ; retenir `(0,171875 ; 0 ; 0) m` et `(1 ; -0,28125 ; 0) m/s`, sans appui. Au pas 2 : contact 2 à ce point, fraction 0, vitesse normale d'impact `-0,28125 m/s` avant toute force du pas, enfant au point puis mort du parent, sans tirage de rebond. Depuis `Y = 0,1875 m`, le retour prend `0,171875 s` pour `0,15625 s` restants : finir le pas en vol à `Y = 0,0048828125 m`, sans retour en attente. Couvrir aussi l'expiration avant émission du retour, la fin de pas exactement à l'impact, la traînée et l'amortissement, l'accélération non négative, le facteur de déplacement nul et différent de 1, le seuil égal et zéro, et l'absence de contacts répétés en appui. Mesurer zéro octet alloué après initialisation avec le patron `AllocationWindow`.
- Sérialisation : exercer `CanMigrate` pour v1 à v4 et le refus de v5 ; compléter `SaveLoad_RoundTripsEmitterModules` pour vérifier `loaded.Version = 4` même si la sortie reste v2/v3. Vérifier `MigrateToCurrent`, les écritures minimales (dont `preserveEditorIds` sans champ), la valeur explicite zéro, le retrait du champ et les erreurs de champ/version.
- Résultat : build Debug moteur réussi et 395 tests ciblés réussis. Trace historique identique sur les deux horloges, sorties des sept assets de référence identiques, et 0 octet alloué pendant l'avance mesurée du retour bref.
- Commit : `feat(particles): make ground rest speed configurable`

### ✅ T1.2 — Éditer le seuil et montrer les deux issues

- Objectif : régler et recetter le comportement depuis le même asset que le runtime.
- Fichiers : `ParticleAssetInspectorPanel.cs`, `ParticleAssetInspectorPanelTests.cs`, `Projects/SkinnedAnimationSample` (assets, catalogue et README), `EffectAssetDemo.cs`, `ParticleContactSampleTests.cs` et [documentation de l'inspecteur](../engine/particle-system-features.md#editor).
- Étapes :
  1. Dans **Collision**, proposer le mode automatique par défaut et la valeur explicite **Rest Speed (m/s)** en mode réglé ; distinguer `0` du défaut. Utiliser l'historique existant et la validation de l'inspecteur.
  2. Ajouter une variante faible à côté de `ParticleContacts.vfx`, sans modifier le témoin historique. Comparer deux émetteurs identiques sauf le réglage, avec deux cibles `Contact` distinctes et un seul parent émis par cas ; documenter la cadence, les pas de contact et la manipulation éditeur/démo.
- Validation : éditer, annuler/rétablir, sauvegarder, recharger et revenir à l'automatique ; vérifier la disparition du champ et le retour à la version minimale. Lancer le sample dans l'éditeur et la démo, vérifier les deux issues, puis soumettre la recette avant fusion.
- Résultat : 422 tests ciblés réussis, dont l'aller-retour de l'inspecteur et les contacts du sample à 15 et 60 pas/s ; suite complète : 13 400 réussis, 0 échec. Les deux solutions sont construites en Debug et le contrôle documentaire strict ne relève aucune violation. L'éditeur ouvre les deux documents et la démo confirme les salves au pas 8 des deux côtés, puis au pas 9 seulement à droite, où la douille disparaît. La manipulation interactive par l'auteur reste à faire.
- Commit : `feat(editor): expose and demonstrate particle rest speed`

- Recette de l'auteur (démo puis éditeur) : acceptée le 2026-12-19 (« ok pour la demo », « éditeur OK aussi »). Vérification indépendante : CONFIRMED.
## Points ouverts

Le plan est approuvé. La recette de l'auteur reste à faire avant fusion et acceptation de l'ADR.

## Hors périmètre

Collision sur géométrie générale, simulation GPU, changement du repère de naissance ou de la sémantique des sous-émetteurs.
