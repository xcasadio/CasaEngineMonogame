# Proposal

## Why

Le runtime doit charger les données du jeu ; seul l'éditeur doit les enregistrer. L'audit [runtime-save-load-separation-audit.md](../../../docs/audits/runtime-save-load-separation-audit.md) (`6f651b9ff`) montre que cette règle n'est plus tenue. Les fonctions d'écriture retirées par ADR-0233 sont revenues, et aucun test ne l'a signalé. L'auteur a approuvé l'audit et l'ordre des lots le 2026-12-25, puis ce plan et ses neuf conseils le 2026-12-26.

## What Changes

- **Règle écrite et gardée par un test.** Elle couvre l'écriture sur disque et les fonctions qui remplissent un `JObject`. Exceptions nommées : sauvegarde de partie, journal, réglages d'affichage du joueur, exports de débogage, `GameplayProxy.Save`, instantanés du contrôleur de personnage.
- **Code mort retiré** : `MaterialBase.SaveRenderStates`, `EditorAssetWriterService.SaveSkeletonAnimationFromRiggedModel` et l'écriture et la lecture des deux anciens matériaux.
- **BREAKING** : `StaticSpriteComponent.SpriteEffect`, sans effet à l'écran, est retiré.
- **BREAKING** : l'écriture du fichier de projet passe de `CasaEngine` à `CasaEngine.EditorServices`.
- **BREAKING** : les écritures de dialogues, matériaux, animations, environnement, morphs, flipbooks, particules, effets et cutscenes font le même chemin. Les fichiers produits ne changent pas.
- **Écriture sûre** : un arrêt de l'éditeur pendant un enregistrement laisse l'ancien fichier ou le nouveau, jamais un fichier coupé.
- **Un seul point d'écriture sur disque** pour les assets, dans `EditorServices` (E1 à E6 de l'audit).
- **`GameplayModeAsset`** peut être créé et enregistré dans l'éditeur.
- **Anciennes clés** : `lane_id` est enregistrée quand elle est utile, `updates_enabled` donne un avertissement, `view_distance` disparaît des nouveaux fichiers. Le test aller-retour manquant des cartes est ajouté.

Pas d'`[Obsolete]` (décision de l'auteur) : le runtime ne peut pas renvoyer vers `EditorServices`, qu'il ne référence pas.

### Hors périmètre

- **S1 et S2 de l'audit**, les réglages de composants perdus à l'enregistrement : faits à part et déjà dans `main` (`cee2308f7`). Leurs restes sont corrigés sur `fix/component-settings-leftovers`.
- E7 et E8 : lectures répétées et lecture des aperçus dans l'éditeur. À reprendre lors d'un changement dans ces fichiers.
- L'adaptation des outils externes. Leurs dépôts la font quand ils mettent à jour leur moteur.
- Les préférences, dispositions et états de vue de l'éditeur, qui ne sont pas des assets.

## Capabilities

### New Capabilities

- `runtime-asset-separation` : ce que le runtime peut écrire, et la stabilité des fichiers quand une écriture change de projet.
- `safe-asset-writing` : enregistrement d'un fichier du projet par l'éditeur, sans fichier coupé et par un seul chemin.
- `gameplay-mode-authoring` : création et enregistrement d'un mode de jeu dans l'éditeur.

### Modified Capabilities

Aucune : les specs actuelles ne décrivent pas ces comportements.

## Impact

- **Runtime** : environ 25 fichiers de `CasaEngine/Framework/` perdent leur écriture. Le chargement ne change pas.
- **Éditeur** : `CasaEngine.EditorServices` reçoit ces écritures ; quatre fichiers de `CasaEngine.Editor` cessent d'écrire eux-mêmes.
- **Démo** : `EffectAssetDemo` écrit ses effets avec le code du runtime ; elle lira des fichiers fournis.
- **Outils externes, rupture acceptée par l'auteur** : l'outil d'assets et les convertisseurs qui appellent l'écriture de l'environnement, des dialogues ou du fichier de projet. Ils référencent déjà `EditorServices`.
- **Scripts de jeu** : aucun impact, `GameplayProxy.Save` reste.
- **Chantiers en cours** : voir « Chantiers voisins » dans [design.md](design.md).

## Documentation Impact

- **Engine** : `docs/engine/assets.md` et les guides des formats déplacés, quand ils citent une écriture ; `docs/engine/world-and-entities.md` pour les anciennes clés.
- **Editor** : `docs/editor/assets-editor.md` (écriture sûre), guide du monde (mode de jeu).
- **Architecture** : `docs/architecture/assets.md`, `overview.md` et la page de chaque système déplacé.
- **Tutorials** : `docs/tutorials/sprites.md`, qui décrit la réécriture de `view_distance` ; recherche des autres en 10.1.
- **ADR** : 0527 (règle et exceptions), 0528 (écriture sûre), 0529 (anciennes clés). ADR-0233 est remplacé, ADR-0044 est complété.
- **Screenshots** : une, pour la création d'un mode de jeu.
- **Examples** : `EffectAssetDemo`.
- **Documentation validation** : `python Tools/check_docs.py --strict` et relecture indépendante.
