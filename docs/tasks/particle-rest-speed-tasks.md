# Plan agent IA — Seuil d'appui des particules au sol

Plan à relire et à approuver ; l'exécution attend un lancement explicite. La recette de l'auteur précède toute fusion.

## Objectif

Régler par émetteur la vitesse normale sous laquelle un rebond se termine en appui. Une douille doit pouvoir faire un petit rebond, déclencher un sous-émetteur `Contact` à chaque impact et disparaître au deuxième, sans changer le comportement des assets existants.

**Modern equivalent** : le [module Collision d'Unity](https://docs.unity3d.com/6000.0/Documentation/Manual/PartSysCollisionModule.html) expose `Bounce` et `Min Kill Speed` (ce dernier supprime la particule, il ne la pose pas). [Niagara](https://dev.epicgames.com/documentation/en-us/unreal-engine/particle-update-group-reference-for-niagara-effects-in-unreal-engine) sépare `Collision` et `Generate Collision Event` ; un seuil d'appui intégré équivalent n'est pas établi par cette référence.

## État vérifié du dépôt (2026-12-19)

- `main` à `bd9c7e853`, MGUI à `eef1f783`, arbre du chantier propre à sa création.
- [ADR-0344](../decisions/0344-particle-meshes-and-contact-events.md) et `ParticleRuntimeModuleInterfaces.cs:226–286` : la vitesse sortante après restitution et jitter est comparée à `abs(accélération verticale) × dt` ; l'appui bloque les nouveaux contacts. Même sans cette comparaison, `end.Y <= height` peut marquer en appui un vol trop bref pour le pas. `ParticleEmitterRuntime.cs:793–802` distingue le contact terminal de l'expiration.
- `ParticleEmitterDefinition.cs:125–165,209–223`, `ParticleEffectAssetJsonSerializer.cs:12–39,580–651` et `ParticleAssetInspectorPanel.cs:801–822` : pas de réglage d'appui dans le modèle, le JSON ou l'inspecteur. Le format courant est v3 et la sortie sans fonctions v3 reste v2. [ADR-0346](../decisions/0346-independent-particle-spawn-velocity-frames.md) ne change que le repère de naissance dans le `.vfx`.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Choix de l'auteur du 2026-12-19 : rendre le seuil réglable dans le `.particle` et garder le comportement actuel par défaut. |

## Contrat proposé

- `collision.rest_speed` (`RestSpeed`, `float?`) : valeur facultative, finie, supérieure ou égale à zéro, en m/s monde. À l'impact non terminal, poser la particule si sa vitesse normale sortante, après restitution et jitter mais avant la gravité du temps restant, est **inférieure ou égale** au seuil. `0` ne pose donc qu'un rebond de vitesse normale nulle. Champ absent : chemin historique complet, calculs, événements et tirages inchangés bit pour bit.
- Écrire `version` et `schema_version` à 4 seulement si un émetteur porte la valeur, y compris `0`. Sans le champ, conserver les conditions d'écriture v2/v3 de la base, y compris la sauvegarde d'identifiants éditeur. Lire v1 à v4 ; refuser le champ en v1–v3 et les valeurs invalides avec le chemin `emitters[i].collision.rest_speed`. Un lecteur v3 refuse un asset qui utilise le nouveau réglage au lieu de jouer avec le seuil historique. Pas de migration en masse ni de changement du `.vfx`.

## Règles d'exécution pour l'agent

- Branche `chantier/particle-rest-speed`, depuis `main` `bd9c7e853`. Une tâche à la fois ; passer en 🚧 avant de commencer, puis noter la validation et le statut dans le même commit atomique. Indexer fichier par fichier, jamais les changements d'autrui. Ne pas pousser ni fusionner ; appliquer le contrôle de confidentialité à chaque commit.
- Build obligatoire pour le code ; garder 🧪 tant qu'il manque une validation, et motiver le statut. Sur blocage, passer en ⚠️, ajouter la question et s'arrêter. Ne jamais finir en 🚧. Plan en français ; code, commits, docs moteur et ADR en anglais.

## Légende des statuts

⏳ Todo : à faire · 🚧 In progress : en cours · 🧪 Needs testing : validation incomplète · ✅ Done : validé et committé · ⚠️ Blocked : arrêt sur blocage.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln`, `dotnet build CasaEngine.Editor.MonoGame.sln`, `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` et `bash Tools/check-docs.sh --strict`.
- Dans l'éditeur et la démo, jouer puis rejouer le cas témoin et le cas réglé : un contact puis appui contre deux contacts avec une salve à chacun et disparition de la douille au second. Compter les salves et vérifier leurs points au pas-à-pas ; ne pas déduire les contacts du seul rendu.

## Phase 1 — Contrat, édition et recette

### ⏳ T1.1 — Appliquer et enregistrer le seuil

- Objectif : conserver les rebonds faibles sur demande, sans régression du défaut.
- Fichiers : `ParticleEmitterDefinition.cs`, `ParticleEffectAsset.cs`, `ParticleEffectAssetJsonSerializer.cs`, `ParticleRuntimeModuleInterfaces.cs`, tests `ParticleSimulationTests`, `ParticleSubEmitterTests`, `ParticleEffectAssetJsonSerializerTests` ; ADR-0347 et index des ADR.
- Étapes :
  1. Ajouter le champ, sa validation modèle et JSON, la sélection de version minimale et l'ADR-0347 qui amende ADR-0344 pour le seul cas opt-in.
  2. Garder la branche historique intacte. En opt-in, ne pas assimiler à un appui un vol réel au-dessus du seuil : traiter aussi les vols dont le retour au plan tombe dans le reste du pas, sans inventer de contact si la courbe de vitesse empêche tout déplacement. Garder au plus un contact émis par particule et par pas : retenir le point d'un tel retour pour le prochain pas de simulation, sans pénétration ni nouveau tirage au repos. Conserver la limite de contacts, l'ordre `Contact` puis `Death` et le traitement de l'expiration naturelle. Toute donnée nécessaire est à taille fixe, sans allocation par pas ni nouvelle file.
- Validation : à 4 Hz et `gY = -4 m/s²`, partir de `Y = 0,4375 m`, `vY = -1 m/s`, restitution `0,25` et sans jitter : au premier impact, `0,46875 m/s < 1 m/s`. Sans champ, comparer à `bd9c7e853` à entrées et graine identiques : trajectoire, appui, tirages et événements bit pour bit, sortie JSON v2/v3 octet pour octet. Avec `0,25 m/s`, constater la séparation, les contacts 1 et 2, un enfant `Contact` d'âge zéro au point de chaque contact et la mort du parent sur le second avec `contact_limit: 2`, en `Step` et `Update`. Couvrir aussi le seuil exactement égal, zéro, le retour dans le reste du pas (même essai depuis `Y = 0,0625 m`), la vitesse de déplacement nulle, l'absence de répétition en appui, les versions et valeurs invalides et l'absence d'allocation sur le chemin chaud après initialisation.
- Commit : `feat(particles): make ground rest speed configurable`

### ⏳ T1.2 — Éditer le seuil et montrer les deux issues

- Objectif : régler et recetter le comportement depuis le même asset que le runtime.
- Fichiers : `ParticleAssetInspectorPanel.cs`, `ParticleAssetInspectorPanelTests.cs`, `Projects/SkinnedAnimationSample` (assets, catalogue et README), `EffectAssetDemo.cs`, `ParticleContactSampleTests.cs` et [documentation des particules](../engine/particle-system-features.md).
- Étapes :
  1. Dans **Collision**, proposer le mode automatique par défaut et la valeur explicite **Rest Speed (m/s)** en mode réglé ; distinguer `0` du défaut. Utiliser l'historique existant et la validation de l'inspecteur.
  2. Ajouter une variante faible à côté de `ParticleContacts.vfx`, sans modifier le témoin historique. Comparer deux émetteurs identiques sauf le réglage, avec deux cibles `Contact` distinctes et un seul parent émis par cas ; documenter la cadence, les pas de contact et la manipulation éditeur/démo.
- Validation : éditer, annuler/rétablir, sauvegarder, recharger et revenir à l'automatique ; vérifier la disparition du champ et le retour à la version minimale. Lancer le sample dans l'éditeur et la démo, vérifier les deux issues, puis soumettre la recette avant fusion.
- Commit : `feat(editor): expose and demonstrate particle rest speed`

## Points ouverts

Aucun point bloquant identifié. Le contrat proposé et les critères de recette sont soumis à l'approbation du plan.

## Hors périmètre

Collision sur géométrie générale, simulation GPU, changement du repère de naissance ou de la sémantique des sous-émetteurs.
